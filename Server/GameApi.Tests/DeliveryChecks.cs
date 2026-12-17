using System.Text.Json;
using MagicOnline.GameApi;
using Npgsql;

internal static class DeliveryChecks
{
    sealed class Fake : IPushGateway
    {
        public string Project=>"local-checks";
        public int Sent;
        public PushResult Result=PushResult.Delivered;
        public Task<PushResult> Send(string token,Guid binding,long message,long delivery,CancellationToken ct)
        {
            Sent++;
            var json=JsonSerializer.Serialize(FirebaseGateway.Payload(token,binding,message,delivery));
            if(json.Contains("secret-body")||json.Contains("private-title")||json.Contains("notification"))
                throw new Exception("Private text in notification");
            return Task.FromResult(Result);
        }
    }
    public static async Task Run(string connection,Guid user,Guid other,Action<bool,string> check)
    {
        var cs=new NpgsqlConnectionStringBuilder(connection);
        if(cs.Host is not ("localhost" or "127.0.0.1")||cs.SearchPath!="mc_ops_verify_1217")throw new Exception("Test DB only");
        await using var source=NpgsqlDataSource.Create(connection);
        var db=new Database(source);
        await using var c=await source.OpenConnectionAsync();
        async Task<object?> Sql(string text,params object[] values)
        {
            await using var cmd=Database.Command(c,text,values);
            return await cmd.ExecuteScalarAsync();
        }
        var owner=Guid.NewGuid();var op=Guid.NewGuid();
        foreach(var admin in new[]{owner,op})
            await Sql("INSERT INTO admin_users(id,login_id,normalized_login,password_hash,role) VALUES($1,$2,upper($2),'!', $3)",
                admin,"qa_"+admin.ToString("N"),admin==owner?"Owner":"Operator");
        async Task<Guid> Session(Guid u)=>(Guid)(await Sql("SELECT id FROM auth_sessions WHERE user_id=$1 AND NOT revoked LIMIT 1",u))!;
        var first=await Session(user);var second=await Session(other);
        var fake=new Fake();
        var pushes=new PushDelivery(db,fake);
        var device=new PushDelivery.Device(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid().ToString("N"),fake.Project);
        async Task<long> Send(Guid u)
        {
            await using var tx=await c.BeginTransactionAsync();
            long message=await OperationMessages.Send(c,owner,u,"General","private-title","secret-body",false,"QA",
                DateTime.UtcNow.AddDays(1),Guid.NewGuid(),"test");
            await tx.CommitAsync();
            return message;
        }
        async Task<long> Count(string table)=>(long)(await Sql($"SELECT count(*) FROM {table}"))!;
        await Send(user);
        check(await Count("push_outbox")==0,"no push before explicit opt-in");
        await pushes.Register(user,first,device);
        await pushes.Register(user,first,device);
        var id=await Send(user);
        check(await Count("push_outbox")==1,"one device delivery after repeated registration");
        await Task.WhenAll(pushes.Dispatch(default),pushes.Dispatch(default));
        check(fake.Sent==1 && await Sql("SELECT result FROM push_outbox WHERE message_id=$1",id) is "Delivered",
            "concurrent push workers and generic payload");
        var read=await Send(user);
        await Sql("UPDATE operation_message_recipients SET read_at=now() WHERE message_id=$1",read);
        await pushes.Dispatch(default);
        check(fake.Sent==1,"skip read messages");
        await Send(user);
        var next=device with {Binding=Guid.NewGuid()};
        await pushes.Register(other,second,next);
        check(await Count("push_outbox")==0,"account change discards pending deliveries");
        await Send(user);
        check(await Count("push_outbox")==0,"previous account cannot reach new account");
        await Send(other);
        fake.Result=PushResult.Unregistered;
        await pushes.Dispatch(default);
        check(await Count("push_devices")==0,"invalid token revoked");
        await pushes.Register(user,first,device);
        await pushes.Remove(first);
        check(await Count("push_devices")==0,"consent withdrawal removes device");
        await pushes.Register(user,first,device);
        await Sql("UPDATE auth_sessions SET revoked=true WHERE id=$1",first);
        check(await Count("push_devices")==0,"logout removes push binding");

        var batches=new MessageBatches(db);
        var draft=new MessageBatches.Draft(Guid.NewGuid(),"Members",[user,other,user],null,"QA","Test message",
            false,"Coin",10,"QA",DateTime.UtcNow.AddDays(1),DateTime.UtcNow.AddDays(2));
        var batch=await batches.Submit(owner,draft,"test");
        check(await batches.Submit(owner,draft,"retry")==batch,"retry preserves immutable batch");
        async Task<bool> Rejected(Func<Task> call)
        {
            try{await call();return false;}catch(ApiFault e){return e.Status==409;}
        }
        check(await Rejected(()=>batches.Submit(owner,draft with{Amount=11},"test")),"same key cannot change amount");
        check(await Rejected(()=>batches.Decide(batch,op,true,2,20,"test")),"operator cannot approve");
        check(await Rejected(()=>batches.Decide(batch,owner,true,2,10,"test")),"total must match");
        await batches.Decide(batch,owner,true,2,20,"test");
        check(await Rejected(()=>batches.Decide(batch,owner,true,2,20,"test")),"single approval");
        await batches.Decide(batch,owner,false,0,0,"test");
        check(await Sql("SELECT state FROM message_batches WHERE id=$1",batch) is "Cancelled","cancel before scheduled time");
        var guild=Guid.NewGuid();
        await Sql("INSERT INTO guilds(id,name,tag,join_mode) VALUES ($1,$2,$3,'Open')",
            guild,"qa"+guild.ToString("N")[..15],guild.ToString("N")[..6].ToUpperInvariant());
        await Sql("INSERT INTO guild_members(user_id,guild_id,role) VALUES ($1,$2,'Leader')",user,guild);
        var group=draft with {Key=Guid.NewGuid(),Audience="Guild",Guild=guild,SendAt=null,Amount=8,Currency="Jem"};
        var groupId=await batches.Submit(op,group,"test");
        await Sql("INSERT INTO guild_members(user_id,guild_id,role) VALUES ($1,$2,'Member')",other,guild);
        await batches.Decide(groupId,owner,true,1,8,"test");
        await Task.WhenAll(batches.Dispatch(),batches.Dispatch());
        check(await Sql("""
            SELECT count(*)=1 AND bool_and(user_id=$2 AND reward_val=8 AND currency_name='Jem')
            FROM user_post_reward WHERE event_key=$1
            ""","Campaign:"+groupId,user) is true,"guild snapshot excludes late join and sends once");
        var blocked=await batches.Submit(owner,draft with{Key=Guid.NewGuid(),SendAt=null},"test");
        await Sql("UPDATE users SET disabled=true WHERE id=$1",user);
        await batches.Decide(blocked,owner,true,2,20,"test");
        await batches.Dispatch();
        check(await Sql("SELECT state='Blocked' AND message_id IS NULL FROM message_batches WHERE id=$1",blocked) is true
            && (long)(await Sql("SELECT count(*) FROM user_post_reward WHERE event_key=$1","Campaign:"+blocked))! ==0,
            "disabled recipient blocks whole batch before reward");
        await Sql("UPDATE users SET disabled=false WHERE id=$1",user);
    }
}
