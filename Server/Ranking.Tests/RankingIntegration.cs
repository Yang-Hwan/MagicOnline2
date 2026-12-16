using System.Security.Claims;
using Assets.Scripts.Prack.BackSys.GameData;
using MagicOnline.GameApi;
using MagicOnline.MatchSettlement;
using Npgsql;

static class RankingIntegration
{
    sealed class Clock : IServerClock { public long UtcMilliseconds { get; set; } }

    public static async Task Run(Action<bool,string> check)
    {
        var cs = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__GameDb"));
        if (cs.Host is not ("localhost" or "127.0.0.1")) throw new Exception("Explicit local test database required");
        await using var root = NpgsqlDataSource.Create(cs.ConnectionString);
        string schema = "rank_test_" + Guid.NewGuid().ToString("N");
        await using (var command = root.CreateCommand($"CREATE SCHEMA {schema}")) await command.ExecuteNonQueryAsync();
        try {
            cs.SearchPath = schema;
            await using var source = NpgsqlDataSource.Create(cs.ConnectionString);
            var db = new Database(source);
            await db.Migrate();
            await db.Migrate();
            await using var c = await source.OpenConnectionAsync();
            void Sql(string sql,params object[] args) {using var q = Database.Command(c,sql,args);q.ExecuteNonQuery();}
            object? Value(string sql,params object[] args) {using var q = Database.Command(c,sql,args);return q.ExecuteScalar();}
            var clock = new Clock();
            // A future KST Sunday immediately before a Monday/month boundary.
            var day = new DateTimeOffset(DateTimeOffset.UtcNow.Year+2,1,1,0,0,0,TimeSpan.FromHours(9));
            while(day.DayOfWeek!=DayOfWeek.Monday)day=day.AddMonths(1);
            clock.UtcMilliseconds=day.AddMinutes(-3).ToUnixTimeMilliseconds();
            DateTimeOffset Now()=>DateTimeOffset.FromUnixTimeMilliseconds(clock.UtcMilliseconds);
            var service = new SettlementService(new PostgresSettlementStore(db),clock);
            var rankings = new PlayerRanking(db);
            var people = new Accounts(db);
            var secret=Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N");
            var a = Guid.Parse((await people.Guest(new(secret,true))).UserId);
            var b = Guid.Parse((await people.Register(new("rank_b",Guid.NewGuid().ToString()))).UserId);
            string Start(int ball, bool reverse=false, int runtime=MatchRulesContract.Pavilion, bool play=true,
                string snapshot="{\"ArenaTier\":2}")
            {
                var id=Guid.NewGuid().ToString("N");
                var rules=new MatchRulesContract { Ball=ball,TargetScore=10,FinishMission=ball==4?1:0,Runtime=runtime };
                service.Register(new(id,(reverse?b:a).ToString(),(reverse?a:b).ToString(),"A","B",
                    ball,1,1,CoinPolicy.EntryPool,snapshot,rules));
                if(play){ service.Ready(id,a.ToString(),rules);service.Ready(id,b.ToString(),rules); }
                return id;
            }
            void Confirm(string id,ResultReport result) {
                service.ConfirmResult(id,a.ToString(),result);
                service.ConfirmResult(id,b.ToString(),result);
            }
            async Task<RankingRow?> Me(string period="weekly",string ball="all") =>
                (await rankings.Board(period,ball,100,a,Now())).Me;
            check((await rankings.Board("weekly","all",100,a,Now())) is { Me:null,Top.Count:0 },"empty and unranked");
            var friendly=Guid.NewGuid().ToString("N");
            await new MatchEquipment(db).Freeze(friendly,a,b,true);
            check(Value("SELECT 1 FROM matches WHERE id=$1",friendly)==null && await Me()==null,"friendly equipment has no settlement or ranking");
            var victory=new ResultReport(1,0,0);
            var playingTime=clock.UtcMilliseconds;
            clock.UtcMilliseconds=(await rankings.Policies()).Single().StartsAt.AddSeconds(-1).ToUnixTimeMilliseconds();
            var old=Start(4);
            clock.UtcMilliseconds=playingTime;
            Confirm(old,victory);
            check((string?)Value("SELECT exclusion FROM ranking_match_events WHERE match_id=$1",old)=="BeforeLaunch" &&
                await Me("alltime")==null,"pre-launch registration retains ordinary stats only");
            var first=Start(3);
            service.ConfirmResult(first,a.ToString(),victory);
            check(await Me()==null,"unconfirmed excluded");
            // Inject failure after the wallet changes. No partial receipt, RP or history may survive.
            Sql("ALTER TABLE ranking_changes ADD CONSTRAINT injected CHECK (false)");
            try {service.ConfirmResult(first,b.ToString(),victory);throw new Exception("Missing failure");}
            catch(PostgresException ex) when(ex.ConstraintName=="injected") { }
            check(Value("SELECT 1 FROM ranking_match_events WHERE match_id=$1",first)==null &&
                Value("SELECT 1 FROM settlement_receipts WHERE match_id=$1",first)==null &&
                (int)Value("SELECT ball_3_win FROM user_stats WHERE user_id=$1",a)! == 0 && await Me()==null,"ranking failure rolls back settlement");
            Sql("ALTER TABLE ranking_changes DROP CONSTRAINT injected");
            await Task.WhenAll(Enumerable.Range(0,6).Select(_=>Task.Run(()=>service.ConfirmResult(first,b.ToString(),victory))));
            check((long)Value("SELECT count(*) FROM ranking_changes")! == 12 && (await Me())?.Rp==20,"one settlement, two players, six buckets each");
            var finish=Start(4,true);
            Confirm(finish,new(10,10,1));
            check(await Me() is { Rp:42, Wins:2, Streak:2 } && (await Me("weekly","3"))?.Rp==20 &&
                (await Me("weekly","4"))?.Rp==20,"tied four-ball finish, independent streaks");
            var third=Start(3);
            service.Surrender(third,b.ToString());
            check(await Me() is { Rp:67, Streak:3 },"surrender");
            var fourth=Start(4,true);
            Confirm(fourth,new(0,0,-1));
            check((string?)Value("SELECT exclusion FROM ranking_match_events WHERE match_id=$1",fourth)=="DailyLimit" &&
                await Me() is { Rp:67, Streak:3, Draws:0 } && (int)Value("SELECT ball_4_draw FROM user_stats WHERE user_id=$1",a)! == 1,"pair cap across seats and sports keeps ordinary stats");
            clock.UtcMilliseconds=day.ToUnixTimeMilliseconds();
            Confirm(Start(4),new(0,0,-1));
            check(await Me() is {Rp:4, Wins:0} && await Me("monthly") is {Rp:4} &&
                await Me("alltime") is {Rp:71,Streak:0,BestStreak:3,WinRate:75},"KST reset, previous totals retained, draw");
            check((long)Value("SELECT count(*) FROM ranking_totals WHERE period='weekly' AND ball=0 AND user_id=$1",a)! == 2,"two weekly buckets");
            var practice=Start(3,runtime:MatchRulesContract.Practice);
            Confirm(practice,victory);
            var cancel=Start(3,play:false);
            service.Surrender(cancel,a.ToString());
            var both=Start(3);
            clock.UtcMilliseconds+=46000;
            service.EvaluateDisconnect(both,a.ToString());
            check(await Me() is { Rp:4 } && (long)Value("SELECT count(*) FROM ranking_match_events WHERE exclusion IN ('NonCompetitive','Void')")! == 3,"practice, cancellation, both disconnected");
            var forfeit=Start(3);
            clock.UtcMilliseconds+=46000;
            service.Heartbeat(forfeit,a.ToString());
            service.EvaluateDisconnect(forfeit,a.ToString());
            check(await Me() is {Rp:24,Wins:1,Streak:1},"disconnect win");
            var session=(Guid)Value("SELECT id FROM auth_sessions WHERE user_id=$1",a)!;
            await people.LinkGuest(a,session,new(secret,"rank_a",Guid.NewGuid().ToString()));
            check((await Me())?.PlayerId==a && (await Me())?.Rp==24,"linked guest retains RP");

            var current=(await rankings.Policies()).Single();
            var admin=Guid.NewGuid();
            Sql("INSERT INTO admin_users(id,login_id,normalized_login,password_hash,role) VALUES($1,'test','TEST','test','Operator')",admin);
            ClaimsPrincipal Actor(string role)=>new(new ClaimsIdentity(new[]{
                new Claim(ClaimTypes.NameIdentifier,admin.ToString()),new Claim(ClaimTypes.Role,role)},"test"));
            var next=current.Rules with {DailyLimit=5,ExcludedUsers=[b]};
            next.Tiers[2]=new(99,10,-8);
            var frozen=Start(3);
            try {
                await rankings.SavePolicy(Actor("Viewer"),current.Version,next,"view","test");
                throw new Exception("viewer changed policy");
            } catch(ApiFault ex) {check(ex.Status==403,"viewer cannot save");}
            async Task<int> Save() {
                try {return await rankings.SavePolicy(Actor("Operator"),current.Version,next,"test edit","test");}
                catch(ApiFault ex) when(ex.Status==409){return -1;}
            }
            var saved=await Task.WhenAll(Save(),Save());
            check(saved.Count(x=>x==-1)==1 && (long)Value("""
                SELECT count(*) FROM admin_audit_logs WHERE action='ranking.policy' AND reason='test edit'
                AND before_value->'Rules'->>'DailyLimit'='3' AND after_value->'Rules'->>'DailyLimit'='5'
                AND after_value ? 'StartsAt' AND admin_id=$1
                """,admin)! == 1,"policy race and audit transaction");
            Confirm(frozen,victory);
            var history=await rankings.Entries("weekly","all",Now(),a,frozen,1);
            check(history.Count==2 && history[0] is {Tier:2,Points:20,Bonus:2,Before:24,Delta:22,After:46}
                && history[0].Version==current.Version,"mid-game policy freeze and audit figures");
            var excluded=Start(4);
            Confirm(excluded,victory);
            check((await rankings.Entries("weekly","4",Now(),b,excluded,1)).First() is {Exclusion:"TestAccount",After:null}
                && (await Me())?.Rp==46,"new policy excludes both players");
            var revision=(await rankings.Policies()).First();
            await rankings.SavePolicy(Actor("Operator"),revision.Version,next with {ExcludedUsers=[]},"enable scoring","test");
            clock.UtcMilliseconds+=86400000;
            Confirm(Start(3),victory);
            check((await Me("weekly","3"))?.Rp==146,"next registration uses new score and independent bonus");
            var missing=Start(4,snapshot:"{}");
            Confirm(missing,victory);
            check((await rankings.Entries("alltime","4",Now(),null,missing,1))[0]
                is {Tier:0,Points:10,Note:"DefaultTier"},"missing grade is audited");
            var pending=Start(4);
            service.ConfirmResult(pending,a.ToString(),victory);
            service.ConfirmResult(pending,b.ToString(),new(0,1,1));
            check(Value("SELECT 1 FROM ranking_match_events WHERE match_id=$1",pending)==null,"dispute not counted");
            Sql("UPDATE users SET nickname='새이름' WHERE id=$1",a);
            check((await Me())?.NickName=="새이름","current public nickname");
            var start=RankingWindow.At("weekly",Now()).Start;
            Sql("""
                WITH players AS (
                    INSERT INTO users(id,login_id,normalized_login,password_hash,nickname)
                    SELECT gen_random_uuid(),'tie'||n,'TIE'||n,'test','선수'||n FROM generate_series(1,100) n RETURNING id
                ) INSERT INTO ranking_totals(period,starts_at,ball,user_id,rp,wins,draws,losses,streak,best_streak,reached_at)
                SELECT 'weekly',$1,0,id,1000,5,0,0,5,5,$1 FROM players
                """,start);
            var page=await rankings.Board("weekly","all",100,a,Now());
            check(page.Me?.Rank==101 && page.Top.Count==100 && page.Top.Select(x=>x.PlayerId).SequenceEqual(page.Top.Select(x=>x.PlayerId).Order()),
                "stable tied top 100 and caller 101");
            Sql("UPDATE ranking_totals SET wins=6,best_streak=6 WHERE period='weekly' AND ball=0 AND user_id=$1",page.Top[99].PlayerId);
            Sql("UPDATE ranking_totals SET losses=1 WHERE period='weekly' AND ball=0 AND user_id=$1",page.Top[0].PlayerId);
            Sql("UPDATE ranking_totals SET reached_at=reached_at+interval '1 second' WHERE period='weekly' AND ball=0 AND user_id=$1",page.Top[1].PlayerId);
            var ordered=(await rankings.Board("weekly","all",100,a,Now())).Top;
            check(ordered[0].PlayerId==page.Top[99].PlayerId && ordered[98].PlayerId==page.Top[1].PlayerId &&
                ordered[99].PlayerId==page.Top[0].PlayerId,"tie order uses wins, rate and time");
        }
        finally {
            await using var cleanup = root.CreateCommand($"DROP SCHEMA {schema} CASCADE");
            await cleanup.ExecuteNonQueryAsync();
        }
    }
}
