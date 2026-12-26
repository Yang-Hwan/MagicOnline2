using System.Net;
using System.Text.Json;
using Npgsql;
using Assets.Scripts.Prack.BackSys.GameData;

internal static class UserSeriesChecks
{
    static byte[] Four(int cue,bool foul,float offset=0)
    {
        using var stream=new MemoryStream();
        using var w=new BinaryWriter(stream);
        w.Write(0x4D525031);w.Write(1);w.Write(4);w.Write(cue);w.Write(.02f);w.Write(4);
        for(int f=0;f<4;f++){
            w.Write(.02f*f);
            for(int j=0;j<4;j++){
                w.Write(offset+(j==2?.055f:j==3?-.055f:0f));w.Write(0f);w.Write(j==1-cue?.055f:0f);
                w.Write(0f);w.Write(0f);w.Write(0f);w.Write(1f);
                bool struck=j==2?f>=1:j==3?f>=2:foul&&f==3;
                w.Write(j==cue?1f-f*.25f:struck?.1f:0f);
                for(int k=0;k<5;k++)w.Write(0f);
            }
        }
        return stream.ToArray();
    }
    public static async Task Run(string at,string bt,Func<string,object?,string?,string,Task<(HttpStatusCode Status,JsonElement Body)>> call,Action<bool,string> check,Guid? fixtureUser)
    {
        foreach(int cue in new[]{0,1}){
            var clean=UserMissionReplay.Analyze(Four(cue,false));
            check(clean.Score==2&&clean.Order=="OO","valid four-ball route "+cue);
            bool caught=false;
            try{UserMissionReplay.Analyze(Four(cue,true));}catch(InvalidDataException ex) when(ex.Message=="상대 수구 접촉"){caught=true;}
            check(caught,"late cue foul "+cue);
        }
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../Server/GameApi.Tests/Fixtures"));
        var samples=new List<SeriesEntry>();
        void Add(UserMissionReplay shot) => samples.Add(new SeriesEntry{
            Title="테스트",Id=Guid.NewGuid().ToString("N"),Data=Convert.ToBase64String(shot.Bytes)});
        foreach(var (balls,expectedOrder,frame) in new[]{(3,"OTRBO",423),(4,"OO",61)}) {
            var shot=UserMissionReplay.Analyze(File.ReadAllBytes(Path.Combine(root,$"shot{balls}.bytes")),true);
            check(shot.Balls==balls&&shot.Order==expectedOrder&&shot.Score==frame,"recorded mission analysis "+balls);
            Add(shot);
        }
        // Distinct layouts exercise publication limits without bundling a course catalog.
        for(int i=0;i<32;i++) Add(UserMissionReplay.Analyze(Four(i%2,false,i*.01f)));
        const string path="/api/user-series";
        var item=new MissionSeries{Title="쓰리뱅크",Id=Guid.NewGuid().ToString("N"),Missions=samples.Take(2).ToList()};
        var url=path+"/"+item.Id;
        check((await call(path,item,at,"POST")).Status==HttpStatusCode.OK,"save private series");
        check((await call(url,null,bt,"GET")).Status==HttpStatusCode.NotFound,"private series hidden");
        item.Public=true;item.Revision=1;item.Missions.Reverse();
        check((await call(path,item,bt,"POST")).Status==HttpStatusCode.Conflict,"prevent foreign overwrite");
        check((await call(path,item,at,"POST")).Status==HttpStatusCode.BadRequest,"reject two-shot publication");
        item.Public=false;
        item.Id=Guid.NewGuid().ToString("N");item.Revision=0;
        item.OrderIds=new[]{item.Id,Guid.NewGuid().ToString("N")};
        check((await call(path,item,at,"POST")).Status==HttpStatusCode.Conflict,"invalid order rolls back new series");
        item.OrderIds=new[]{url.Split('/').Last(),item.Id};
        check((await call(path,item,at,"POST")).Status==HttpStatusCode.OK,"second series");
        var order=new {Ids=new[]{item.Id,url.Split('/').Last()}};
        check((await call(path+"/order",order,bt,"POST")).Status==HttpStatusCode.Conflict,"foreign sort denied");
        check((await call(path+"/order",order,at,"POST")).Status==HttpStatusCode.OK,"sort own series");
        check((await call(path,null,at,"GET")).Body.GetProperty("Items")[0].GetProperty("Id").GetString()==item.Id,"read custom order");
        item.Missions[0].Data="AAAA";item.Revision=1;
        check((await call(path,item,at,"POST")).Status==HttpStatusCode.BadRequest,"reject broken replay");
        item.Missions[0].Data=Convert.ToBase64String(Four(1,true));
        check((await call(path,item,at,"POST")).Body.GetProperty("Code").GetString()=="SeriesFoul","late foul rejected by API");
        if(fixtureUser==null)return;
        await Publish(fixtureUser.Value,samples.Skip(2).DistinctBy(m=>m.Data).ToArray(),at,bt,call,check);
    }

    static async Task Publish(Guid user,SeriesEntry[] shots,string at,string bt,
        Func<string,object?,string?,string,Task<(HttpStatusCode Status,JsonElement Body)>> call,Action<bool,string> check)
    {
        var cs=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__GameDb"));
        if(cs.Host!="127.0.0.1"||Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")!="Development")
            throw new InvalidOperationException("Use a disposable local development database.");
        await using var db=new NpgsqlConnection(cs.ConnectionString);
        await db.OpenAsync();
        async Task<object?> Sql(string sql,params object[] values)
        {
            await using var cmd=new NpgsqlCommand(sql,db);
            foreach(var value in values)cmd.Parameters.AddWithValue(value);
            return await cmd.ExecuteScalarAsync();
        }
        const string path="/api/user-series";
        var item=new MissionSeries{Title="밀어치기",Official=true,Id=Guid.NewGuid().ToString("N"),Public=true,Missions=shots.Take(5).ToList()};
        Guid id=Guid.Parse(item.Id);
        string url=path+"/"+item.Id;
        async Task Save(string expected="")
        {
            var res=await call(path,item,at,"POST");
            if(expected!="")check(res.Status!=HttpStatusCode.OK&&res.Body.GetProperty("Code").GetString()==expected,"reject "+expected);
            else{
                check(res.Status==HttpStatusCode.OK,"commit series v"+(item.Revision+1));
                item.Revision=res.Body.GetProperty("Revision").GetInt32();
            }
        }
        async Task<JsonElement> Action(string route,SeriesAction body,HttpStatusCode expected=HttpStatusCode.OK,bool own=false)
        {
            body.Revision=item.Revision;
            var res=await call(route.StartsWith('/')?route:url+"/"+route,body,own?at:bt,"POST");
            check(res.Status==expected,route+" "+(int)res.Status);
            return res.Body;
        }
        async Task<JsonElement> Read()=>(await call(url,null,bt,"GET")).Body;
        await Save("SeriesLink");
        await Sql("INSERT INTO account_identities(provider,subject,user_id) VALUES('google',$1,$2)","fixture_"+user,user);
        await Save("SeriesGames");
        await Sql("UPDATE user_stats SET ball_3_win=20 WHERE user_id=$1",user);
        await Save("SeriesFee");
        item.ConfirmFee=SeriesRules.Fee;
        var title=item.Title;item.Title="www.bad.com";await Save("SeriesTitle");item.Title=title;
        var last=item.Missions[4].Data;item.Missions[4].Data=shots[0].Data;await Save("SeriesDuplicate");item.Missions[4].Data=last;
        await Sql("UPDATE wallets SET coin=9999 WHERE user_id=$1",user);
        await Save("SeriesCoins");
        await Sql("UPDATE wallets SET coin=100000 WHERE user_id=$1",user);
        item.OrderIds=new[]{item.Id,Guid.NewGuid().ToString("N")};await Save("SeriesConflict");
        check((long)(await Sql("SELECT coin FROM wallets WHERE user_id=$1",user))! ==100000,"rollback publication debit");
        item.OrderIds=Array.Empty<string>();
        item.Cover=new SeriesCover{Layout=new float[]{99,99}};
        await Save();item.ConfirmFee=0;
        async Task CheckCover(){
            var expectedCover=UserMissionReplay.Analyze(Convert.FromBase64String(item.Missions[0].Data)).Cover();
            var rows=(await call(path,null,bt,"GET")).Body.GetProperty("Items");
            var row=rows.EnumerateArray().Single(r=>r.GetProperty("Id").GetString()==item.Id);
            var cover=row.GetProperty("Cover");
            check(row.GetProperty("Missions").GetArrayLength()==0
                &&cover.GetProperty("Layout").EnumerateArray().Select(p=>p.GetSingle()).SequenceEqual(expectedCover.Layout)
                &&cover.GetProperty("Route").EnumerateArray().Select(p=>p.GetSingle()).SequenceEqual(expectedCover.Route),
                "catalog contains server-computed first shot only");
        }
        await CheckCover();
        await Sql("UPDATE user_series SET cover=NULL WHERE id=$1",id);
        await CheckCover();
        check((bool)(await Sql("SELECT cover IS NOT NULL FROM user_series WHERE id=$1",id))!,"legacy cover cached");
        var copy=new MissionSeries{Title=title,Id=Guid.NewGuid().ToString("N"),Public=true,Missions=item.Missions,ConfirmFee=10000};
        check((await call(path,copy,at,"POST")).Body.GetProperty("Code").GetString()=="SeriesDuplicate","cross-series duplicates");
        copy.Missions=shots.Skip(5).Take(5).ToList();
        check((await call(path,copy,at,"POST")).Body.GetProperty("Code").GetString()=="SeriesDaily","one publication per day");
        var read=await Read();
        check(read.GetProperty("Missions")[0].GetProperty("Data").GetString()==shots[0].Data,"exact shot order");
        async Task OwnerAttempt(int n,bool passed){
            var ticket=(await Action("begin",new(){Entry=shots[n].Id},own:true)).GetProperty("Ticket").GetString()!;
            await Action("finish",new(){Ticket=ticket,Value=passed},own:true);
        }
        await OwnerAttempt(0,false);
        var personal=(await call(url,null,at,"GET")).Body;
        check(personal.GetProperty("Played").GetInt32()==1,"owner missed shot counts for personal progress");
        foreach(int n in new[]{0,1,2,3,4})await OwnerAttempt(n,true);
        var mine=(await call(path,null,at,"GET")).Body.GetProperty("Items").EnumerateArray().Single(s=>s.GetProperty("Id").GetString()==item.Id);
        check(mine.GetProperty("Played").GetInt32()==5,"owner progress counts distinct missions in catalog");
        var visible=await Read();
        check(new[]{"Played","Players","Weekly","Completes","Votes","Rank"}.All(k=>visible.GetProperty(k).GetInt32()==0),
            "owner completion does not affect public stats or another player's progress");
        await Action("vote",new(){Value=true},HttpStatusCode.Forbidden,true);
        await Action("report",new(){Reason=SeriesRules.Reasons[0]},HttpStatusCode.Forbidden,true);
        await Action("vote",new(){Value=true},HttpStatusCode.Forbidden);
        foreach(int n in new[]{0,0,1,2,3,4}){
            var ticket=(await Action("begin",new(){Entry=shots[n].Id})).GetProperty("Ticket").GetString()!;
            var finish=new SeriesAction{Ticket=ticket,Value=true};
            await Action("finish",finish);
            if(n==1){
                await Action("finish",finish,HttpStatusCode.Conflict);
                await Action("vote",new(){Value=true},HttpStatusCode.Forbidden);
            }
            if(n==2)await Action("vote",new(){Value=true});
        }
        var current=await Read();
        check(current.GetProperty("Players").GetInt32()==1&&current.GetProperty("Votes").GetInt32()==1&&
            current.GetProperty("Completes").GetInt32()==1&&current.GetProperty("Played").GetInt32()==5,"unique plays, completion and vote");
        await Action("report",new(){Reason=SeriesRules.Reasons[0]});
        await Action("report",new(){Reason=SeriesRules.Reasons[0]},HttpStatusCode.Conflict);
        var blocks=path+"/blocks/"+user;
        await Action(blocks,new(){Value=true});
        check((await call(url,null,bt,"GET")).Status==HttpStatusCode.NotFound,"blocked creator invisible");
        check(!(await call(path,null,bt,"GET")).Body.GetProperty("Items").EnumerateArray()
            .Any(r=>r.GetProperty("Id").GetString()==item.Id),"blocked cover absent from catalog");
        await Action(blocks,new());
        await Action("withdraw",new(),HttpStatusCode.OK,true);item.Revision++;
        await OwnerAttempt(0,true);
        await Action("begin",new(){Entry=shots[0].Id},HttpStatusCode.Conflict);
        item.Missions.Reverse();await Save();
        await CheckCover();
        check((await Read()).GetProperty("Votes").GetInt32()==1&&
            (long)(await Sql("SELECT coin FROM wallets WHERE user_id=$1",user))! ==90000,"free republish retains rating");
        await Action("vote",new());
        check((await Read()).GetProperty("Votes").GetInt32()==0,"cancel vote");
        await Sql("""
            WITH cohort AS (SELECT gen_random_uuid() id,n FROM generate_series(1,1000) n),
            members AS (
                INSERT INTO users(id,login_id,normalized_login,password_hash,nickname)
                SELECT id,'fixture_'||id,'fixture_'||id,'!','테스트' FROM cohort RETURNING id
            ), links AS (
                INSERT INTO account_identities(user_id,provider,subject)
                SELECT id,'naver','fixture_'||id FROM members
            )
            INSERT INTO series_activity(series_id,player,played,cleared,recommended)
            SELECT $1,c.id,$2,'{}',c.n<=300 FROM cohort c JOIN members m ON c.id=m.id
            """,id,shots.Take(3).Select(m=>m.Id).ToArray());
        // Keep all 300 votes eligible but only 999 linked non-owner players.
        var excluded=(Guid)(await Sql("SELECT player FROM series_activity WHERE series_id=$1 AND NOT recommended AND cardinality(played)=3 LIMIT 1",id))!;
        await Sql("INSERT INTO series_accounts(user_id,excluded) VALUES($1,true)",excluded);
        await Action("vote",new(){Value=true});
        check((await Read()).GetProperty("Rank").GetInt32()==5&&
            (long)(await Sql("SELECT count(*) FROM series_awards WHERE series_id=$1",id))! ==4,
            "linked owner and guest cannot supply the thousandth eligible player for rewards");
        await Sql("UPDATE series_accounts SET excluded=false WHERE user_id=$1",excluded);
        await Action("vote",new(){Value=true});await Action("vote",new(){Value=true});
        check((await Read()).GetProperty("Rank").GetInt32()==5,"hall of fame");
        check((long)(await Sql("SELECT count(*) FROM series_awards WHERE series_id=$1",id))! ==5&&
            (long)(await Sql("SELECT count(*) FROM user_post_reward WHERE user_id=$1 AND event_key=$2",user,"Series:"+item.Id))! ==4&&
            (long)(await Sql("SELECT count(*) FROM shop_user_inventory JOIN series_prize USING(product_id) WHERE user_id=$1",user))! ==1,
            "one award per tier, four mails and one exclusive cue");
        var gems=(int)(await Sql("SELECT jem FROM wallets WHERE user_id=$1",user))!;
        var inbox=(await call("/api/me/mail",null,at,"GET")).Body.GetProperty("Rows");
        foreach(var letter in inbox.EnumerateArray().Where(m=>m.GetProperty("Message").GetString()!.Contains("제작자 보상"))){
            var claim="/api/me/mail/"+letter.GetProperty("PostId").GetInt64()+"/claim";
            check((await call(claim,null,at,"POST")).Body.GetProperty("Claimed").GetInt32()==1&&
                  (await call(claim,null,at,"POST")).Body.GetProperty("Claimed").GetInt32()==0,"mail claimed once");
        }
        check((bool)(await Sql("SELECT coin=230000 AND jem=$2 FROM wallets WHERE user_id=$1",user,gems+100))!,"total prize credit");
        var cue=(long)(await Sql("SELECT product_id FROM series_prize"))!;
        check((await call("/api/me/equipment",new {Slot="Cue",ProductId=cue,Equipped=true},at,"POST")).Status==HttpStatusCode.OK,"equip exclusive cue");
        item.Missions[0]=shots[5];await Save("SeriesReset");
        check((await Read()).GetProperty("Rank").GetInt32()==5,"declined reset retains history");
        item.ConfirmReset=true;await Save();
        check((await Read()).GetProperty("Players").GetInt32()==0,"content replacement clears history");
        var other=Guid.NewGuid();
        await Sql("""
            INSERT INTO user_series(id,owner_id,title,published,sort_order,mission_count,missions,first_public_at)
            SELECT $1,owner_id,'fixture',false,999,mission_count,missions,now()-interval '2 days' FROM user_series WHERE id=$2
            """,other,id);
        await Sql("INSERT INTO series_awards(series_id,grade) VALUES($1,1)",other);
        var policy=(await call(path,null,at,"GET")).Body;
        check(policy.GetProperty("CreatorRank").GetInt32()==1&&policy.GetProperty("Slots").GetInt32()==5,"creator rank and public slots");
        var info=(await call("/api/me/player-information",null,at,"GET")).Body;
        check(info.GetProperty("CreatorRank").GetInt32()==1&&info.GetProperty("CueName").GetString()=="명예의 전당 큐","player profile rank and cue");
        // The edited first series now uses shot 5 instead of shot 4.
        copy.Missions[0]=shots[4];
        async Task CheckOfficial(bool expected)
        {
            var page=(await call(path,null,at,"GET")).Body.GetProperty("Items");
            var card=page.EnumerateArray().Single(x=>x.GetProperty("Id").GetString()==item.Id);
            var detail=(await call(url,null,at,"GET")).Body;
            check(card.GetProperty("Official").GetBoolean()==expected &&
                detail.GetProperty("Official").GetBoolean()==expected,"official status from creator role "+expected);
        }
        await CheckOfficial(false);
        await Sql("UPDATE users SET game_admin=true WHERE id=$1",user);
        await CheckOfficial(true);
        var adminPolicy=(await call(path,null,at,"GET")).Body;
        check(adminPolicy.GetProperty("PublishedToday").GetBoolean()&&adminPolicy.GetProperty("DailyLimitExempt").GetBoolean(),
            "admin exemption preserves publication history");
        copy.ConfirmFee=0;
        check((await call(path,copy,at,"POST")).Body.GetProperty("Code").GetString()=="SeriesFee","admin still confirms fee");
        copy.ConfirmFee=SeriesRules.Fee;
        check((await call(path,copy,at,"POST")).Status==HttpStatusCode.OK,"admin second publication on same day");
        check(adminPolicy.GetProperty("SlotLimitExempt").GetBoolean(),"admin has unlimited public slots");
        for(int n=3;n<=6;n++){
            copy.Id=Guid.NewGuid().ToString("N");
            copy.Missions=shots.Skip((n-1)*5).Take(5).ToList();
            if(n==6){
                await Sql("UPDATE users SET game_admin=false WHERE id=$1",user);
                check((await call(path,copy,at,"POST")).Body.GetProperty("Code").GetString()=="SeriesSlots","ordinary creator limited to five slots");
                await Sql("UPDATE users SET game_admin=true WHERE id=$1",user);
            }
            check((await call(path,copy,at,"POST")).Status==HttpStatusCode.OK,"admin publication "+n);
        }
        await Sql("UPDATE users SET game_admin=false WHERE id=$1",user);
        await CheckOfficial(false);
        var revoked=(await call(path,null,at,"GET")).Body;
        check(!revoked.GetProperty("DailyLimitExempt").GetBoolean()&&!revoked.GetProperty("SlotLimitExempt").GetBoolean(),"admin exemptions revoked");
        check((long)(await Sql("SELECT count(*) FROM user_series WHERE owner_id=$1 AND published",user))! ==6,"existing series remain public");
    }
}
