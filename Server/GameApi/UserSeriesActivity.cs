using Assets.Scripts.Prack.BackSys.GameData;
using Npgsql;

namespace MagicOnline.GameApi;

public static partial class UserSeriesStore
{
    public static async Task<SeriesAction> Block(Database db,Guid user,Guid author,bool block)
    {
        if(user==author)throw new ApiFault(400,"SeriesSelf");
        await using var c=await db.Source.OpenConnectionAsync();
        await using var cmd=Database.Command(c,block?
            "INSERT INTO series_blocks SELECT $1,$2 WHERE EXISTS(SELECT FROM user_series WHERE owner_id=$2 AND published) ON CONFLICT DO NOTHING":
            "DELETE FROM series_blocks WHERE user_id=$1 AND author=$2",user,author);
        await cmd.ExecuteNonQueryAsync();
        return new SeriesAction{Value=block};
    }

    // Client-local stars never authorize rewards. Only distinct, ticketed attempts and votes count.
    public static async Task<SeriesAction> Act(Database db,Guid user,Guid id,string action,SeriesAction input)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var tx=await c.BeginTransactionAsync();
        if(action=="withdraw")
        {
            await using var close=Database.Command(c,"""
                UPDATE user_series SET published=false,revision=revision+1
                WHERE id=$1 AND owner_id=$2 AND revision=$3 AND published
                """,id,user,input.Revision);
            if(await close.ExecuteNonQueryAsync()!=1)throw new ApiFault(409,"SeriesConflict");
            await tx.CommitAsync();
            return new SeriesAction();
        }
        Guid owner;
        string title;
        await using(var read=Database.Command(c,"""
            SELECT s.owner_id,s.title FROM user_series s JOIN users u ON u.id=s.owner_id
            WHERE s.id=$1 AND s.revision=$2 AND (s.published OR s.owner_id=$3)
            AND NOT s.hidden AND NOT u.disabled AND u.deleted_at IS NULL
            AND NOT EXISTS(SELECT FROM series_blocks WHERE user_id=$3 AND author=s.owner_id)
            FOR UPDATE OF s
            """,id,input.Revision,user))
        await using(var r=await read.ExecuteReaderAsync())
        {
            if(!await r.ReadAsync())throw new ApiFault(409,"SeriesConflict");
            owner=r.GetGuid(0); title=r.GetString(1);
        }
        // Owner attempts feed personal progress only. The series_totals view excludes the owner.
        if(owner==user && action is not ("begin" or "finish"))throw new ApiFault(403,"SeriesSelf");
        var reply=new SeriesAction();
        switch(action)
        {
            case "begin":
            {
                if(!Guid.TryParseExact(input.Entry,"N",out _))throw new ApiFault(400,"InvalidMission");
                var token=Guid.NewGuid();
                await using var cmd=Database.Command(c,"""
                    INSERT INTO series_tickets(user_id,series_id,revision,entry_id,token)
                    SELECT $1,s.id,s.revision,$3,$4 FROM user_series s WHERE s.id=$2
                        AND EXISTS(SELECT FROM jsonb_array_elements(s.missions) m WHERE m->>'Id'=$3)
                    ON CONFLICT(user_id) DO UPDATE SET series_id=excluded.series_id,revision=excluded.revision,
                        entry_id=excluded.entry_id,token=excluded.token,started_at=clock_timestamp()
                    """,user,id,input.Entry,token);
                if(await cmd.ExecuteNonQueryAsync()!=1)throw new ApiFault(400,"InvalidMission");
                reply.Ticket=token.ToString("N");
                break;
            }
            case "finish":
            {
                if(!Guid.TryParseExact(input.Ticket,"N",out var token))throw new ApiFault(400,"SeriesTicket");
                await using var cmd=Database.Command(c,"""
                    WITH ticket AS (
                        DELETE FROM series_tickets WHERE user_id=$1 AND series_id=$2 AND token=$3 AND revision=$4
                          AND started_at>now()-interval '15 minutes' RETURNING entry_id
                    )
                    INSERT INTO series_activity AS a(series_id,player,played,cleared)
                    SELECT $2,$1,ARRAY[entry_id],CASE WHEN $5 THEN ARRAY[entry_id] ELSE '{}'::text[] END FROM ticket
                    ON CONFLICT(series_id,player) DO UPDATE SET
                        played=CASE WHEN excluded.played <@ a.played THEN a.played ELSE a.played||excluded.played END,
                        cleared=CASE WHEN excluded.cleared <@ a.cleared THEN a.cleared ELSE a.cleared||excluded.cleared END
                    RETURNING cardinality(played)
                    """,user,id,token,input.Revision,input.Value);
                if(await cmd.ExecuteScalarAsync() is not int played)throw new ApiFault(409,"SeriesTicket");
                if(user!=owner && played==1)await Award(c,id,owner,title);
                break;
            }
            case "vote":
            {
                await using var cmd=Database.Command(c,"""
                    UPDATE series_activity SET recommended=$3
                    WHERE series_id=$1 AND player=$2 AND (NOT $3 OR cardinality(played)>=$4)
                    """,id,user,input.Value,SeriesRules.VoteAfter);
                if(await cmd.ExecuteNonQueryAsync()!=1)throw new ApiFault(403,"SeriesVote");
                if(input.Value)await Award(c,id,owner,title);
                break;
            }
            case "report":
            {
                if(!SeriesRules.Reasons.Contains(input.Reason))throw new ApiFault(400,"SeriesReason");
                await using var cmd=Database.Command(c,"""
                    INSERT INTO series_reports(series_id,reporter,revision,reason,title) VALUES($1,$2,$3,$4,$5)
                    ON CONFLICT DO NOTHING
                    """,id,user,input.Revision,input.Reason,title);
                if(await cmd.ExecuteNonQueryAsync()!=1)throw new ApiFault(409,"SeriesReported");
                break;
            }
            default:throw new ApiFault(404,"SeriesAction");
        }
        await tx.CommitAsync();
        return reply;
    }

    static async Task Award(NpgsqlConnection c,Guid id,Guid owner,string title)
    {
        // Only linked players qualify for prizes. Guest plays are still visible in the public statistics.
        int level;
        await using(var totals=Database.Command(c,"""
            SELECT count(*)::int,count(*) FILTER(WHERE a.recommended)::int
            FROM series_activity a JOIN users u ON a.player=u.id
            LEFT JOIN series_accounts x ON x.user_id=a.player
            WHERE a.series_id=$1 AND a.player<>$2 AND NOT u.disabled AND u.deleted_at IS NULL AND NOT coalesce(x.excluded,false)
              AND NOT EXISTS(SELECT FROM series_accounts WHERE user_id=$2 AND restricted)
              AND EXISTS(SELECT FROM account_identities i WHERE i.user_id=a.player AND i.provider IN ('google','naver'))
            """,id,owner))
        await using(var r=await totals.ExecuteReaderAsync())
        {
            await r.ReadAsync();
            level=SeriesRules.Grade(r.GetInt32(0),r.GetInt32(1));
        }
        for(int grade=1;grade<=level;grade++)
        {
            await using var mark=Database.Command(c,"INSERT INTO series_awards(series_id,grade) VALUES($1,$2) ON CONFLICT DO NOTHING",id,grade);
            if(await mark.ExecuteNonQueryAsync()!=1)continue;
            if(grade==5)
            {
                await using var cue=Database.Command(c,"""
                    INSERT INTO shop_user_inventory(user_id,product_id)
                    SELECT $1,product_id FROM series_prize
                    ON CONFLICT(user_id,product_id) DO UPDATE SET review_only=false
                    """,owner);
                if(await cue.ExecuteNonQueryAsync()!=1)throw new ApiFault(409,"SeriesPrize");
                continue;
            }
            var amount=grade switch{1=>10000,2=>30000,3=>100000,4=>100,_=>throw new InvalidOperationException()};
            await using var mail=Database.Command(c,"""
                INSERT INTO user_post_reward(user_id,event_key,reward_id,type_code,type_name,message,sent_at,expires_at,
                                             currency_code,currency_name,reward_val)
                VALUES($1,$2,$3,54,'Series',$4,now(),now()+interval '30 days',$5,$6,$7)
                """,owner,"Series:"+id.ToString("N"),grade,$"{title} · {SeriesRules.Grades[grade]} 제작자 보상",
                grade==4?2:1,grade==4?"Jem":"Coin",amount);
            await mail.ExecuteNonQueryAsync();
        }
    }
}
