using System.Text.Json;
using System.Text.RegularExpressions;
using Assets.Scripts.Prack.BackSys.GameData;
using Npgsql;

namespace MagicOnline.GameApi;

public static partial class UserSeriesStore
{
    const string Columns = """
        s.id,s.owner_id,u.nickname,s.title,s.published,s.mission_count,s.revision,
        s.first_public_at,s.hidden,coalesce(t.players,0),coalesce(t.votes,0),
        coalesce(t.completes,0),coalesce(t.weekly,0),coalesce(cardinality(a.played),0),
        coalesce(a.recommended,false),coalesce(cr.rank,0),s.cover,(s.published AND NOT s.hidden AND u.game_admin) AS official
        """;
    const string Visible = """
         FROM user_series s JOIN users u ON u.id=s.owner_id
         LEFT JOIN series_totals t ON t.series_id=s.id
         LEFT JOIN series_activity a ON a.series_id=s.id AND a.player=$1
         LEFT JOIN series_creators cr ON cr.owner_id=s.owner_id
         WHERE (s.owner_id=$1 OR (s.published AND NOT s.hidden AND NOT u.disabled AND u.deleted_at IS NULL
            AND NOT EXISTS(SELECT FROM series_blocks WHERE user_id=$1 AND author=s.owner_id)))
        """;
    static MissionSeries Header(NpgsqlDataReader r) => new() {
        Id=r.GetGuid(0).ToString("N"),Owner=r.GetGuid(1).ToString(),Author=r.GetString(2),
        Title=r.GetString(3),Public=r.GetBoolean(4),Count=r.GetInt32(5),Revision=r.GetInt32(6),
        PublishedBefore=!r.IsDBNull(7),PublishedAt=r.IsDBNull(7)?0:r.GetFieldValue<DateTimeOffset>(7).ToUnixTimeSeconds(),
        Hidden=r.GetBoolean(8),Players=r.GetInt32(9),Votes=r.GetInt32(10),Completes=r.GetInt32(11),
        Weekly=r.GetInt32(12),Played=r.GetInt32(13),Recommended=r.GetBoolean(14),CreatorRank=r.GetInt32(15),
        Cover=r.IsDBNull(16)?new SeriesCover():JsonSerializer.Deserialize<SeriesCover>(r.GetString(16),Database.Json)!,
        Official=r.GetBoolean(17),
        Rank=SeriesRules.Grade(r.GetInt32(9),r.GetInt32(10))
    };

    static async Task<SeriesPage> Policy(NpgsqlConnection c,Guid user)
    {
        await using var cmd=Database.Command(c,"""
            SELECT EXISTS(SELECT FROM account_identities WHERE user_id=$1 AND provider IN ('google','naver')),
                ball_3_win+ball_3_lose+ball_3_draw+ball_4_win+ball_4_lose+ball_4_draw,
                coalesce(a.restricted,false),coalesce(cr.rank,0),w.coin,
                EXISTS(SELECT FROM user_series WHERE owner_id=$1 AND
                    first_public_at >= (date_trunc('day',now() AT TIME ZONE 'Asia/Seoul') AT TIME ZONE 'Asia/Seoul')),
                u.game_admin
            FROM user_stats st JOIN wallets w USING(user_id) LEFT JOIN series_accounts a USING(user_id)
            JOIN users u ON u.id=st.user_id
            LEFT JOIN series_creators cr ON cr.owner_id=st.user_id WHERE st.user_id=$1
            """,user);
        await using var r=await cmd.ExecuteReaderAsync();
        if(!await r.ReadAsync())throw new ApiFault(404,"AccountNotFound");
        return new SeriesPage{Linked=r.GetBoolean(0),Games=r.GetInt32(1),Restricted=r.GetBoolean(2),
            CreatorRank=r.GetInt32(3),Slots=SeriesRules.Slots[r.GetInt32(3)],Coins=r.GetInt64(4),
            PublishedToday=r.GetBoolean(5),DailyLimitExempt=r.GetBoolean(6),SlotLimitExempt=r.GetBoolean(6)};
    }

    public static async Task<SeriesPage> List(Database db,Guid user)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        var result=await Policy(c,user);
        var blocked=new List<SeriesBlock>();
        await using(var cmd=Database.Command(c,"SELECT author,nickname FROM series_blocks JOIN users ON id=author WHERE user_id=$1",user))
        await using(var r=await cmd.ExecuteReaderAsync())
            while(await r.ReadAsync())blocked.Add(new SeriesBlock{Id=r.GetGuid(0).ToString(),Author=r.GetString(1)});
        result.Blocked=blocked.ToArray();
        var items=new List<MissionSeries>();
        var legacy=new List<MissionSeries>();
        await using(var cmd=Database.Command(c,"SELECT "+Columns+",CASE WHEN s.cover IS NULL THEN s.missions->0->>'Data' END "+Visible+" ORDER BY (s.owner_id=$1) DESC,s.owner_id,s.sort_order,s.id",user))
        await using(var r=await cmd.ExecuteReaderAsync())
            while(await r.ReadAsync()){
                var item=Header(r);
                items.Add(item);
                // Pre-cover rows need only their first replay, never the entire series on the client.
                if(!r.IsDBNull(18)){
                    try{item.Cover=UserMissionReplay.Preview(Convert.FromBase64String(r.GetString(18)));}
                    catch(Exception e) when(e is InvalidDataException or EndOfStreamException or FormatException){continue;}
                    legacy.Add(item);
                }
            }
        foreach(var item in legacy){
            await using var fill=Database.Command(c,"UPDATE user_series SET cover=$3::jsonb WHERE id=$1 AND revision=$2 AND cover IS NULL",
                Guid.Parse(item.Id),item.Revision,JsonSerializer.Serialize(item.Cover,Database.Json));
            await fill.ExecuteNonQueryAsync();
        }
        result.Items=items.ToArray();
        return result;
    }

    public static async Task<MissionSeries> Read(Database db,Guid user,Guid id)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var cmd=Database.Command(c,"SELECT "+Columns+",s.missions "+Visible+" AND s.id=$2",user,id);
        await using var r=await cmd.ExecuteReaderAsync();
        if(!await r.ReadAsync())throw new ApiFault(404,"SeriesNotFound");
        var result=Header(r);
        result.Missions=JsonSerializer.Deserialize<List<SeriesEntry>>(r.GetString(18),Database.Json)!;
        return result;
    }

    static bool Valid(string title)=>!string.IsNullOrWhiteSpace(title)&&title.Length<=40&&!title.Any(char.IsControl);
    static bool BadTitle(string title)
    {
        string normalized=title.Normalize(System.Text.NormalizationForm.FormKC).ToLowerInvariant();
        string plain=Regex.Replace(normalized,@"[^\p{L}\p{N}]","");
        return normalized.IndexOfAny(new[]{'<','>','@'})>=0 ||
            Regex.IsMatch(normalized,@"(?:https?\s*:|www\.|\.(com|net|kr|org)\b|\p{Cf})") ||
            Regex.IsMatch(plain,@"(시발놈|씨발|시발|ㅅㅂ|병신|개새끼|좆|성인사이트|불법토토|바카라|카톡문의|오픈채팅|텔레그램|010\d{8})");
    }

    static string[] Validate(MissionSeries input)
    {
        if(!Valid(input.Title)||input.Revision<0||input.Missions is not {Count:>0 and <=100}||
           input.Missions.Any(m=>m==null||!Valid(m.Title)||!Guid.TryParseExact(m.Id,"N",out _)||string.IsNullOrEmpty(m.Data))||
           input.Missions.Select(m=>m.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=input.Missions.Count)
            throw new ApiFault(400,"InvalidSeries");
        if(input.Missions.Sum(m=>(long)m.Data.Length)>20000000)throw new ApiFault(413,"SeriesSize");
        if(input.Public && (BadTitle(input.Title)||input.Missions.Any(m=>BadTitle(m.Title))))
            throw new ApiFault(400,"SeriesTitle");
        var hashes=new List<string>();
        foreach(var m in input.Missions)
        {
            try
            {
                var bytes=Convert.FromBase64String(m.Data);
                var replay=UserMissionReplay.Analyze(bytes);
                if(hashes.Count==0)input.Cover=replay.Cover();
                m.Data=Convert.ToBase64String(bytes);
                m.Id=m.Id.ToLowerInvariant();
                m.Title=m.Title.Trim();
                hashes.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)));
            }
            catch(InvalidDataException e) when(e.Message=="상대 수구 접촉"){throw new ApiFault(400,"SeriesFoul");}
            catch(Exception e) when(e is FormatException or InvalidDataException or EndOfStreamException){
                throw new ApiFault(400,"InvalidMission");
            }
        }
        if(input.Public && hashes.Distinct().Count()!=hashes.Count)throw new ApiFault(400,"SeriesDuplicate");
        return hashes.ToArray();
    }

    static async Task CheckPublish(NpgsqlConnection c,Guid user,Guid id,MissionSeries input,
        bool wasPublic,bool first,string[] hashes)
    {
        var policy=await Policy(c,user);
        if(policy.Restricted)throw new ApiFault(403,"SeriesRestricted");
        if(hashes.Length<SeriesRules.MinMissions)throw new ApiFault(400,"SeriesMinimum");
        if(!wasPublic)
        {
            if(!policy.Linked)throw new ApiFault(403,"SeriesLink");
            if(policy.Games<SeriesRules.MinGames)throw new ApiFault(403,"SeriesGames");
            if(!policy.SlotLimitExempt)
            {
                await using var slots=Database.Command(c,"SELECT count(*) FROM user_series WHERE owner_id=$1 AND published",user);
                if((long)(await slots.ExecuteScalarAsync())!>=policy.Slots)throw new ApiFault(409,"SeriesSlots");
            }
        }
        await using(var duplicate=Database.Command(c,"""
            SELECT 1 FROM user_series WHERE owner_id=$1 AND id<>$2 AND published AND
                (shot_hashes && $3 OR (cardinality(shot_hashes)=0 AND EXISTS(
                    SELECT FROM jsonb_array_elements(missions) m
                    WHERE upper(encode(sha256(decode(m->>'Data','base64')),'hex'))=ANY($3)))) LIMIT 1
            """,user,id,hashes))
            if(await duplicate.ExecuteScalarAsync()!=null)throw new ApiFault(409,"SeriesDuplicate");
        if(!first)return;
        if(policy.PublishedToday && !policy.DailyLimitExempt)throw new ApiFault(409,"SeriesDaily");
        if(input.ConfirmFee!=SeriesRules.Fee)throw new ApiFault(409,"SeriesFee");
        await using(var debit=Database.Command(c,"UPDATE wallets SET coin=coin-$2 WHERE user_id=$1 AND coin>=$2",user,SeriesRules.Fee))
            if(await debit.ExecuteNonQueryAsync()!=1)throw new ApiFault(409,"SeriesCoins");
        await using var log=Database.Command(c,"INSERT INTO wallet_ledger(user_id,request_key,coin_delta) VALUES($1,$2,$3)",
            user,"SeriesPublish:"+id.ToString("N"),-SeriesRules.Fee);
        await log.ExecuteNonQueryAsync();
    }

    public static async Task<MissionSeries> Save(Database db,Guid user,MissionSeries input)
    {
        if(!Guid.TryParseExact(input.Id,"N",out var id))throw new ApiFault(400,"InvalidSeries");
        var hashes=Validate(input);
        await using var c=await db.Source.OpenConnectionAsync();
        await using var tx=await c.BeginTransactionAsync();
        await using(var gate=Database.Command(c,"SELECT id FROM users WHERE id=$1 AND NOT disabled FOR UPDATE",user))
            if(await gate.ExecuteScalarAsync()==null)throw new ApiFault(403,"AccountDisabled");
        bool wasPublic=false,first=true;
        if(input.Revision>0)
        {
            await using var old=Database.Command(c,"""
                SELECT published,first_public_at IS NULL,hidden FROM user_series
                WHERE id=$1 AND owner_id=$2 AND revision=$3 FOR UPDATE
                """,id,user,input.Revision);
            await using var r=await old.ExecuteReaderAsync();
            if(!await r.ReadAsync())throw new ApiFault(409,"SeriesConflict");
            wasPublic=r.GetBoolean(0);first=r.GetBoolean(1);
            if(input.Public&&r.GetBoolean(2))throw new ApiFault(403,"SeriesHidden");
        }
        if(input.Public)await CheckPublish(c,user,id,input,wasPublic,first,hashes);
        var payload=JsonSerializer.Serialize(input.Missions,Database.Json);
        string sql=input.Revision==0 ? """
            INSERT INTO user_series(id,owner_id,title,published,mission_count,missions,sort_order,shot_hashes,cover,first_public_at)
            SELECT $1,$2,$3,$4,$5,$6::jsonb,COALESCE(MAX(sort_order),0)+1,$7,$8::jsonb,CASE WHEN $4 THEN now() END
            FROM user_series WHERE owner_id=$2 ON CONFLICT DO NOTHING RETURNING revision
            """ : """
            UPDATE user_series SET title=$3,published=$4,mission_count=$5,missions=$6::jsonb,revision=revision+1,
                shot_hashes=$7,cover=$8::jsonb,first_public_at=COALESCE(first_public_at,CASE WHEN $4 THEN now() END)
            WHERE id=$1 AND owner_id=$2 AND revision=$9 RETURNING revision
            """;
        if(input.Revision>0)
        {
            // Keep reviews for title changes and reordering only. Tiers already granted remain permanent.
            await using var reset=Database.Command(c,"""
                DELETE FROM series_activity WHERE series_id=$1 AND EXISTS(
                   SELECT 1 FROM user_series s WHERE id=$1 AND
                     (SELECT jsonb_object_agg(m->>'Id',m->>'Data') FROM jsonb_array_elements(s.missions) m)
                     IS DISTINCT FROM (SELECT jsonb_object_agg(m->>'Id',m->>'Data') FROM jsonb_array_elements($2::jsonb) m))
                """,id,payload);
            if(await reset.ExecuteNonQueryAsync()>0 && !input.ConfirmReset)
                throw new ApiFault(409,"SeriesReset");
        }
        await using var cmd=Database.Command(c,sql,id,user,input.Title.Trim(),input.Public,input.Missions.Count,payload,hashes,JsonSerializer.Serialize(input.Cover,Database.Json));
        if(input.Revision>0)cmd.Parameters.AddWithValue(input.Revision);
        if(await cmd.ExecuteScalarAsync() is not int revision)throw new ApiFault(409,"SeriesConflict");
        if(input.OrderIds is {Length:>0})await ApplyOrder(c,user,input.OrderIds);
        await tx.CommitAsync();
        return new MissionSeries{Id=input.Id,Revision=revision,Count=input.Missions.Count,Public=input.Public,PublishedBefore=!first||input.Public};
    }

    public static async Task<SeriesOrder> Sort(Database db,Guid user,SeriesOrder input)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var tx=await c.BeginTransactionAsync();
        await using(var gate=Database.Command(c,"SELECT id FROM users WHERE id=$1 FOR UPDATE",user))await gate.ExecuteScalarAsync();
        await ApplyOrder(c,user,input.Ids);
        await tx.CommitAsync();
        return input;
    }
    static async Task ApplyOrder(Npgsql.NpgsqlConnection c,Guid user,string[] keys)
    {
        if(keys==null||keys.Any(s=>!Guid.TryParseExact(s,"N",out _)))throw new ApiFault(400,"InvalidOrder");
        var ids=keys.Select(Guid.Parse).ToArray();
        await using var cmd=Database.Command(c,"""
            UPDATE user_series s SET sort_order=o.pos::int FROM unnest($2::uuid[]) WITH ORDINALITY AS o(id,pos)
            WHERE s.owner_id=$1 AND s.id=o.id
            """,user,ids);
        if(await cmd.ExecuteNonQueryAsync()!=ids.Length)throw new ApiFault(409,"SeriesConflict");
    }
}
