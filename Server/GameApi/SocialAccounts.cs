using Npgsql;

namespace MagicOnline.GameApi;

public sealed partial class Accounts
{
    public async Task<string[]> Providers(Guid user)
    {
        await using var cmd = db.Source.CreateCommand(
            "SELECT provider FROM account_identities WHERE user_id=$1 AND provider<>'guest'");
        cmd.Parameters.AddWithValue(user);
        await using var rows = await cmd.ExecuteReaderAsync();
        var providers = new List<string>();
        while (await rows.ReadAsync()) providers.Add(rows.GetString(0));
        return providers.ToArray();
    }

    // Called only with an identity obtained by the server from the provider.
    internal async Task<object> Social(string provider, string subject, Guid? owner, Guid? session, string? guestKey)
    {
        if (provider is not ("google" or "naver") || string.IsNullOrWhiteSpace(subject) || subject.Length>512)
            throw new ApiFault(400,"InvalidIdentity");
        await using var c = await db.Source.OpenConnectionAsync();
        await using var tx = await c.BeginTransactionAsync();
        await using (var gate = Database.Command(c, "SELECT pg_advisory_xact_lock(hashtextextended($1,0))",provider+":"+subject))
            await gate.ExecuteNonQueryAsync();
        await using var find = Database.Command(c,
            "SELECT user_id FROM account_identities WHERE provider=$1 AND subject=$2",provider,subject);
        var linked = await find.ExecuteScalarAsync() as Guid?;
        if (owner.HasValue && linked.HasValue && owner!=linked) throw new ApiFault(409,"SocialAlreadyTaken");
        var id = owner ?? linked ?? Guid.NewGuid();
        var login = provider+":"+id.ToString("N");
        bool create = owner==null && linked==null;
        if (create)
        {
            await using var insert = Database.Command(c, """
                INSERT INTO users(id,login_id,normalized_login,password_hash,nickname,signup_method)
                VALUES($1,$2,$3,'',$4,$5)
                """,id,login,Normalize(login),"당구초보"+id.ToString("N")[..6],provider);
            await insert.ExecuteNonQueryAsync();
            await InitializePlayer(c,id);
        }
        else
        {
            await using var check = Database.Command(c,"SELECT login_id FROM users WHERE id=$1 AND NOT disabled FOR UPDATE",id);
            login = await check.ExecuteScalarAsync() as string ?? throw new ApiFault(403,"AccountUnavailable");
        }
        if (owner.HasValue)
        {
            await using var active = Database.Command(c,
                "SELECT 1 FROM auth_sessions WHERE id=$1 AND user_id=$2 AND NOT revoked AND access_expires>now() FOR UPDATE",
                session ?? throw new ApiFault(401,"InvalidToken"),id);
            if (await active.ExecuteScalarAsync()==null) throw new ApiFault(401,"InvalidToken");
            if (login.StartsWith("guest:",StringComparison.Ordinal))
            {
                await using var guest = Database.Command(c,
                    "SELECT 1 FROM account_identities WHERE user_id=$1 AND provider='guest' AND subject=$2",
                    id,Hash("guest:"+(guestKey??"").ToUpperInvariant()));
                if (await guest.ExecuteScalarAsync()==null) throw new ApiFault(403,"GuestLinkUnavailable");
                login=provider+":"+id.ToString("N");
                await using var convert=Database.Command(c,"UPDATE users SET login_id=$2,normalized_login=$3 WHERE id=$1",id,login,Normalize(login));
                await convert.ExecuteNonQueryAsync();
                await using var revoke = Database.Command(c,"UPDATE auth_sessions SET revoked=true WHERE user_id=$1 AND id<>$2",id,session.Value);
                await revoke.ExecuteNonQueryAsync();
            }
        }
        if (!linked.HasValue)
        {
            await using var bind = Database.Command(c,
                "INSERT INTO account_identities(provider,subject,user_id) VALUES($1,$2,$3) ON CONFLICT DO NOTHING",
                provider,subject,id);
            if (await bind.ExecuteNonQueryAsync()!=1) throw new ApiFault(409,"SocialAlreadyTaken");
        }
        var tokens = owner.HasValue ? null : await Issue(c,id,provider);
        await tx.CommitAsync();
        return new {UserId=id.ToString(),LoginId=login,Tokens=tokens};
    }

}
