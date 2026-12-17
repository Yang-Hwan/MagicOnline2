using System.Security.Cryptography;
using System.Text.Json;
using Npgsql;

namespace MagicOnline.GameApi;

public sealed class MessageBatches(Database db)
{
    public record Draft(Guid Key,string Audience,Guid[] Members,Guid? Guild,string Subject,string Body,
        bool Important,string Currency,int Amount,string Reason,DateTime? SendAt,DateTime ExpiresAt);
    public record Batch(long Id,string Audience,string Subject,string Body,bool Important,string Currency,int Amount,
        int Count,string Reason,string Author,string? Approver,DateTime SendAt,DateTime Until,string State,
        string? Failure,long? MessageId,string? Guild)
    {
        public long Total => checked((long)Count*Amount);
        public string AudienceText => Audience=="Guild"?"길드 · "+Guild:Audience=="All"?"전체 회원":"선택 회원";
        public string Status => State switch { "Pending"=>"승인 대기","Approved"=>"예약 발송","Sent"=>"발송 완료",
            "Cancelled"=>"취소",_=>"발송 보류" };
    }

    static async Task Audit(NpgsqlConnection c,Guid admin,long id,string action,string trace)
    {
        await using var cmd=Database.Command(c,"""
            INSERT INTO admin_audit_logs(admin_id,action,target,request_id,reason,after_value)
            SELECT $1,$2,id::text,$3,reason,jsonb_build_object('state',state,'count',recipient_count,
                'currency',currency,'amount',amount,'total',amount::bigint*recipient_count,'message',message_id)
            FROM message_batches WHERE id=$4
            """,admin,"Batch."+action,trace,id);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<long> Submit(Guid admin,Draft d,string trace)
    {
        if(d.Key==Guid.Empty || d.Audience is not ("Members" or "All" or "Guild") ||
            d.Audience=="Members" && (d.Members.Length==0 || d.Members.Contains(Guid.Empty)) ||
            d.Audience=="Guild" && !d.Guild.HasValue || string.IsNullOrWhiteSpace(d.Subject) || d.Subject.Length>100 ||
            string.IsNullOrWhiteSpace(d.Body)||d.Body.Length>4000||string.IsNullOrWhiteSpace(d.Reason)||d.Reason.Length>300||
            d.Currency is not ("" or "Coin" or "Jem") || d.Amount<0 || (d.Currency=="")!=(d.Amount==0))
            throw new ApiFault(400,"대상, 본문과 보상 수량을 확인해 주세요.");
        var members=d.Audience=="Members"?d.Members.Distinct().Order().ToArray():Array.Empty<Guid>();
        d=d with {Members=members,Guild=d.Audience=="Guild"?d.Guild:null};
        string hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(d)));
        await using var c=await db.Source.OpenConnectionAsync();
        await using var tx=await c.BeginTransactionAsync();
        await using(var gate=Database.Command(c,"SELECT pg_advisory_xact_lock(hashtextextended($1,43))",d.Key.ToString()))
            await gate.ExecuteNonQueryAsync();
        await using(var old=Database.Command(c,"SELECT id,author=$2 AND fingerprint=$3 FROM message_batches WHERE request_key=$1",d.Key,admin,hash))
        await using(var r=await old.ExecuteReaderAsync())
            if(await r.ReadAsync())return r.GetBoolean(1)?r.GetInt64(0):throw new ApiFault(409,"이미 사용한 요청 번호입니다.");
        var now=DateTime.UtcNow;
        if(d.ExpiresAt<=(d.SendAt??now)||d.ExpiresAt.Year>2100||d.SendAt<=now)
            throw new ApiFault(400,"예약은 미래 시각으로, 표시 기한은 발송 이후로 설정하세요.");
        // One statement freezes both the count and the actual IDs. No recipient expansion on approval.
        await using var q=Database.Command(c,"""
            WITH targets AS MATERIALIZED (
                SELECT u.id FROM users u WHERE NOT u.disabled AND u.deleted_at IS NULL AND
                  ($1='All' OR ($1='Members' AND u.id=ANY($2)) OR ($1='Guild' AND EXISTS (
                    SELECT FROM guild_members gm JOIN guilds g ON g.id=gm.guild_id
                    WHERE gm.user_id=u.id AND g.id=$3::uuid AND g.deleted_at IS NULL)))
            ), draft AS (
                INSERT INTO message_batches(request_key,fingerprint,author,audience,guild_id,subject,body,
                    important,reason,currency,amount,recipient_count,send_at,expires_at)
                SELECT $4,$5,$6,$1,$3,$7,$8,$9,$10,$11,$12,count(*)::int,$13,$14
                FROM targets HAVING count(*)>0 AND ($1<>'Members' OR count(*)=cardinality($2))
                RETURNING id
            ), saved AS (
                INSERT INTO message_batch_users(batch_id,user_id) SELECT draft.id,targets.id FROM draft,targets
            )
            SELECT id FROM draft
            """,d.Audience,members,(object?)d.Guild??DBNull.Value,d.Key,hash,admin,d.Subject,d.Body,d.Important,
                d.Reason,d.Currency,d.Amount,d.SendAt??now,d.ExpiresAt);
        if(await q.ExecuteScalarAsync() is not long id)throw new ApiFault(400,"수신자가 없거나 사용할 수 없는 회원이 포함되어 있습니다.");
        await Audit(c,admin,id,"Submit",trace);
        await tx.CommitAsync();
        return id;
    }

    public async Task Decide(long id,Guid admin,bool approve,int count,long total,string trace)
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var tx=await c.BeginTransactionAsync();
        await using var change=Database.Command(c,"""
            UPDATE message_batches SET state=CASE WHEN $3 THEN 'Approved' ELSE 'Cancelled' END,
                approved_at=CASE WHEN $3 THEN now() ELSE approved_at END,
                approved_by=CASE WHEN $3 THEN $2 ELSE approved_by END
            WHERE id=$1 AND EXISTS(SELECT FROM admin_users WHERE id=$2 AND role='Owner' AND NOT disabled)
              AND ((NOT $3 AND state IN ('Pending','Approved','Blocked')) OR
                    ($3 AND state='Pending' AND expires_at>now() AND recipient_count=$4 AND amount::bigint*recipient_count=$5))
            """,id,admin,approve,count,total);
        if(await change.ExecuteNonQueryAsync()!=1)throw new ApiFault(409,"상태, 기한, 수신 인원 및 총 지급액을 다시 확인하세요.");
        await Audit(c,admin,id,approve?"Approve":"Cancel",trace);
        await tx.CommitAsync();
    }

    public async Task<bool> Dispatch()
    {
        await using var c=await db.Source.OpenConnectionAsync();
        await using var tx=await c.BeginTransactionAsync();
        long id; Guid owner; int count; string currency;
        await using(var pending=Database.Command(c,"""
            SELECT id,approved_by,recipient_count,currency FROM message_batches
            WHERE state='Approved' AND send_at<=now() ORDER BY send_at,id LIMIT 1 FOR UPDATE SKIP LOCKED
            """))
        await using(var r=await pending.ExecuteReaderAsync()){
            if(!await r.ReadAsync())return false;
            id=r.GetInt64(0);owner=r.GetGuid(1);count=r.GetInt32(2);currency=r.GetString(3);
        }
        string trace="batch-"+id;
        await tx.SaveAsync("delivery");
        try{
            // Match the single-recipient lock order before allocating the message sequence.
            await using var check=Database.Command(c,"""
                SELECT count(*) FROM (
                    SELECT u.id FROM message_batch_users a JOIN users u ON a.user_id=u.id
                    WHERE a.batch_id=$1 AND NOT u.disabled AND u.deleted_at IS NULL
                    ORDER BY u.id FOR UPDATE OF u
                ) locked
                """,id);
            if((long)(await check.ExecuteScalarAsync())! !=count)throw new ApiFault(409,"수신 대상의 계정 상태가 변경됐습니다.");
            await using var send=Database.Command(c,"""
                INSERT INTO operation_messages(kind,subject,body,popup,reason,expires_at,sender,request_key)
                SELECT CASE WHEN important THEN 'Important' ELSE 'General' END,subject,body,important,reason,expires_at,
                    author,gen_random_uuid() FROM message_batches WHERE id=$1 AND expires_at>clock_timestamp()
                  AND EXISTS(SELECT FROM admin_users WHERE id=approved_by AND role='Owner' AND NOT disabled)
                RETURNING id
                """,id);
            if(await send.ExecuteScalarAsync() is not long message)throw new ApiFault(409,"표시 기한 또는 승인자 권한을 확인하세요.");
            await using var add=Database.Command(c,"""
                INSERT INTO operation_message_recipients(message_id,user_id)
                SELECT $1,user_id FROM message_batch_users WHERE batch_id=$2
                """,message,id);
            if(await add.ExecuteNonQueryAsync()!=count)throw new ApiFault(409,"수신 인원이 변경됐습니다.");
            if(currency!="")await MemberRewards.Load(c).AttachBatch(c,id,message,count,currency);
            await using var done=Database.Command(c,"UPDATE message_batches SET state='Sent',message_id=$2 WHERE id=$1",id,message);
            await done.ExecuteNonQueryAsync();
            await Audit(c,owner,id,"Send",trace);
        }catch(ApiFault e){
            await tx.RollbackAsync("delivery");
            await using var failed=Database.Command(c,"UPDATE message_batches SET state='Blocked',failure=$2 WHERE id=$1",id,e.Message);
            await failed.ExecuteNonQueryAsync();
            await Audit(c,owner,id,"Block",trace);
        }
        await tx.CommitAsync();
        return true;
    }
}

public sealed class BatchWorker(MessageBatches batches,ILogger<BatchWorker> logger):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken token)
    {
        while(!token.IsCancellationRequested){
            try {if(await batches.Dispatch())continue;}
            catch(Exception e){logger.LogWarning("Batch delivery deferred ({Type})",e.GetType().Name);}
            await Task.Delay(TimeSpan.FromSeconds(5),token);
        }
    }
}
