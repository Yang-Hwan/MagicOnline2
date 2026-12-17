using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Npgsql;

namespace MagicOnline.GameApi;

public sealed record Credentials(string LoginId, string Password);
public sealed record GuestInput(string Secret, bool Create);
public sealed record GuestLink(string Secret, string LoginId, string Password);
public sealed record TokenInput(string RefreshToken);
public sealed record AuthReply(string UserId, string AccessToken, string RefreshToken, DateTimeOffset AccessExpiresAt);
public sealed class ApiFault(int status, string code) : Exception(code)
{
    public int Status { get; } = status;
}

public sealed partial class Accounts(Database db)
{
    readonly PasswordHasher<string> hasher = new();
    readonly string dummyHash = new PasswordHasher<string>().HashPassword("dummy", "not-a-real-password");
    static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    static string NewToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    static string Normalize(string value) => value.Trim().ToUpperInvariant();
    static void Validate(Credentials input)
    {
        if (input.LoginId == null || !Regex.IsMatch(input.LoginId.Trim(), "^[A-Za-z0-9_]{3,32}$") ||
            input.Password == null || input.Password.Length is < 8 or > 128)
            throw new ApiFault(400, "InvalidCredentialsFormat");
    }

    public async Task<AuthReply> Register(Credentials input)
    {
        Validate(input);
        var id = Guid.NewGuid(); string login = input.LoginId.Trim();
        string hash = hasher.HashPassword(id.ToString(), input.Password);
        await using var c = await db.Source.OpenConnectionAsync();
        await using var tx = await c.BeginTransactionAsync();
        try
        {
            await using (var cmd = Database.Command(c, "INSERT INTO users(id,login_id,normalized_login,password_hash,nickname) VALUES($1,$2,$3,$4,$2)", id, login, Normalize(login), hash))
                await cmd.ExecuteNonQueryAsync();
            await InitializePlayer(c, id);
            var reply = await Issue(c, id);
            await tx.CommitAsync(); return reply;
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation)
        { throw new ApiFault(409, "LoginIdTaken"); }
    }

    static async Task InitializePlayer(NpgsqlConnection c, Guid id)
    {
        await RegistrationReward.CreateWallet(c, id);
        await GrantSignupEquipment(c, id);
        await using var stats = Database.Command(c, "INSERT INTO user_stats(user_id) VALUES($1)", id);
        await stats.ExecuteNonQueryAsync();
        MemberRewards.Load(c).Send(c,id,"가입","Signup");
    }

    public async Task<AuthReply> Guest(GuestInput input, bool automatic=false)
    {
        if (input.Secret is not { Length: 64 } || !input.Secret.All(Uri.IsHexDigit))
            throw new ApiFault(400, "InvalidGuestKey");
        var subject = Hash("guest:" + input.Secret.ToUpperInvariant());
        await using var c = await db.Source.OpenConnectionAsync();
        await using var tx = await c.BeginTransactionAsync();
        // A retried first request (lost response or concurrent taps) must reuse the same player.
        await using (var gate = Database.Command(c, "SELECT pg_advisory_xact_lock(hashtextextended($1, 0))", subject))
            await gate.ExecuteNonQueryAsync();
        Guid id;
        await using (var lookup = Database.Command(c, """
            SELECT u.id,u.disabled,u.login_id NOT LIKE 'guest:%'
            FROM account_identities a JOIN users u ON u.id=a.user_id
            WHERE a.provider='guest' AND a.subject=$1 FOR UPDATE OF u
            """, subject))
        await using (var row = await lookup.ExecuteReaderAsync())
        {
            if (!await row.ReadAsync()) id = Guid.Empty;
            else if (row.GetBoolean(1)) throw new ApiFault(403, "GuestUnavailable");
            else if (row.GetBoolean(2)) throw new ApiFault(409, "GuestLinked");
            else id = row.GetGuid(0);
        }
        if (id == Guid.Empty)
        {
            if (!input.Create) throw new ApiFault(401, "GuestUnavailable");
            id = Guid.NewGuid();
            // ':' is outside the password login alphabet. No usable password for a guest.
            var login = "guest:" + id.ToString("N");
            await using var create = Database.Command(c, """
                INSERT INTO users(id,login_id,normalized_login,password_hash,nickname,signup_method)
                VALUES($1,$2,$3,'',$4,'guest')
                """, id, login, Normalize(login), "당구초보" + id.ToString("N")[..6]);
            await create.ExecuteNonQueryAsync();
            await using var link = Database.Command(c,
                "INSERT INTO account_identities(provider,subject,user_id) VALUES('guest',$1,$2)", subject, id);
            await link.ExecuteNonQueryAsync();
            await InitializePlayer(c, id);
        }
        var reply = await Issue(c, id, "guest", automatic);
        await tx.CommitAsync();
        return reply;
    }

    public async Task<object> LinkGuest(Guid user, Guid session, GuestLink input)
    {
        Validate(new Credentials(input.LoginId, input.Password));
        if (input.Secret is not { Length: 64 } || !input.Secret.All(Uri.IsHexDigit))
            throw new ApiFault(400, "InvalidGuestKey");
        var subject = Hash("guest:" + input.Secret.ToUpperInvariant());
        await using var c = await db.Source.OpenConnectionAsync();
        await using var tx = await c.BeginTransactionAsync();
        // Keep the original identity reserved so a delayed Create cannot grant another starter kit.
        await using var update = Database.Command(c, """
            UPDATE users u SET login_id=$2, normalized_login=$3, password_hash=$4, password_linked_at=now()
            WHERE u.id=$1 AND NOT u.disabled AND u.signup_method='guest' AND u.password_hash=''
              AND EXISTS (SELECT 1 FROM account_identities WHERE user_id=u.id AND provider='guest' AND subject=$5)
              AND u.login_id LIKE 'guest:%'
            """, user, input.LoginId.Trim(), Normalize(input.LoginId),
            hasher.HashPassword(user.ToString(), input.Password), subject);
        try
        {
            if (await update.ExecuteNonQueryAsync() != 1) throw new ApiFault(403, "GuestLinkUnavailable");
            await using var revoke = Database.Command(c,
                "UPDATE auth_sessions SET revoked=true WHERE user_id=$1 AND id<>$2 AND NOT revoked", user, session);
            await revoke.ExecuteNonQueryAsync();
            await tx.CommitAsync();
            return new { UserId = user.ToString() };
        }
        catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.UniqueViolation)
        { throw new ApiFault(409, "LoginIdTaken"); }
    }

    static async Task GrantSignupEquipment(NpgsqlConnection c, Guid user)
    {
        // Inventory insertion also snapshots the cue's starting abilities.
        await using var grant = Database.Command(c, """
            WITH owned AS (
                INSERT INTO shop_user_inventory(user_id,product_id)
                SELECT $1,product_id FROM shop_signup_equipment
                RETURNING user_id,product_id
            ), equipped AS (
                INSERT INTO shop_user_equipment(user_id,slot,product_id)
                SELECT user_id,slot,product_id FROM owned JOIN shop_signup_equipment USING(product_id)
                WHERE slot IN ('Character','Cue')
                RETURNING product_id
            ), selected AS (
                INSERT INTO shop_user_selected_message_packs(user_id,product_id)
                SELECT user_id,product_id FROM owned JOIN shop_signup_equipment USING(product_id)
                WHERE slot='MessagePack'
                RETURNING product_id
            )
            SELECT (SELECT count(*) FROM equipped) + (SELECT count(*) FROM selected)
            """, user);
        if ((long)(await grant.ExecuteScalarAsync())! != 3)
            throw new ApiFault(500, "SignupEquipmentMissing");
    }

    public async Task<AuthReply> Login(Credentials input)
    {
        Validate(input);
        await using var c = await db.Source.OpenConnectionAsync();
        await using var tx = await c.BeginTransactionAsync();
        Guid id; string hash; bool disabled, locked;
        await using (var cmd = Database.Command(c, "SELECT id,password_hash,disabled,locked_until > now() FROM users WHERE normalized_login=$1 FOR UPDATE", Normalize(input.LoginId)))
        await using (var r = await cmd.ExecuteReaderAsync())
        {
            if (!await r.ReadAsync())
            {
                hasher.VerifyHashedPassword("dummy", dummyHash, input.Password);
                throw new ApiFault(401, "InvalidLogin");
            }
            id = r.GetGuid(0); hash = r.GetString(1); disabled = r.GetBoolean(2); locked = !r.IsDBNull(3) && r.GetBoolean(3);
        }
        if (disabled || locked) throw new ApiFault(401, "InvalidLogin");
        var verified = hasher.VerifyHashedPassword(id.ToString(), hash, input.Password);
        if (verified == PasswordVerificationResult.Failed)
        {
            await using var fail = Database.Command(c, "UPDATE users SET failed_logins=failed_logins+1,locked_until=CASE WHEN failed_logins+1>=5 THEN now()+interval '5 minutes' ELSE NULL END WHERE id=$1", id);
            await fail.ExecuteNonQueryAsync(); await tx.CommitAsync();
            throw new ApiFault(401, "InvalidLogin");
        }
        string newHash = verified == PasswordVerificationResult.SuccessRehashNeeded ? hasher.HashPassword(id.ToString(), input.Password) : hash;
        await using (var ok = Database.Command(c, "UPDATE users SET failed_logins=0,locked_until=NULL,password_hash=$2 WHERE id=$1", id, newHash)) await ok.ExecuteNonQueryAsync();
        var reply = await Issue(c, id);
        await tx.CommitAsync(); return reply;
    }

    static async Task<AuthReply> Issue(NpgsqlConnection c, Guid user, string method="password", bool automatic=false)
    {
        string access = NewToken(), refresh = NewToken();
        var expires = DateTimeOffset.UtcNow.AddMinutes(15);
        await using var cmd = Database.Command(c, """
            WITH issued AS (
                INSERT INTO auth_sessions(id,user_id,access_hash,refresh_hash,access_expires,refresh_expires)
                VALUES($1,$2,$3,$4,$5,$6) RETURNING id,user_id
            )
            INSERT INTO member_access(session_id,user_id,method,automatic)
            SELECT id,user_id,$7,$8 FROM issued
            """, Guid.NewGuid(), user, Hash(access), Hash(refresh), expires, DateTimeOffset.UtcNow.AddDays(14),method,automatic);
        await cmd.ExecuteNonQueryAsync(); return new(user.ToString(), access, refresh, expires);
    }

    public async Task<AuthReply> Refresh(string token, bool restore=false)
    {
        if (string.IsNullOrEmpty(token) || token.Length != 64) throw new ApiFault(401, "InvalidToken");
        await using var c = await db.Source.OpenConnectionAsync();
        await using var tx = await c.BeginTransactionAsync();
        var tokenHash = Hash(token);
        Guid session = default, user = default; bool valid = false;
        await using (var cmd = Database.Command(c, "SELECT s.id,s.user_id,NOT s.revoked AND s.refresh_expires>now() AND NOT u.disabled FROM auth_sessions s JOIN users u ON u.id=s.user_id WHERE s.refresh_hash=$1 FOR UPDATE OF s", tokenHash))
        await using (var r = await cmd.ExecuteReaderAsync())
            if (await r.ReadAsync()) { session = r.GetGuid(0); user = r.GetGuid(1); valid = r.GetBoolean(2); }
        if (!valid)
        {
            // Reusing a rotated token revokes the whole session, including its latest access token.
            await using var revoke = Database.Command(c, "UPDATE auth_sessions SET revoked=true WHERE id IN (SELECT session_id FROM auth_refresh_uses WHERE token_hash=$1)", tokenHash);
            await revoke.ExecuteNonQueryAsync(); await tx.CommitAsync();
            throw new ApiFault(401, "InvalidToken");
        }
        if (restore)
        {
            await using var gate=Database.Command(c,"""
                SELECT operation_blocked('All',clock_timestamp()) AND NOT EXISTS(
                    SELECT FROM match_players p JOIN matches m ON m.id=p.match_id
                    WHERE p.user_id=$1 AND p.active AND m.phase=1)
                """,user);
            if(await gate.ExecuteScalarAsync() is true)throw new ApiFault(503,"Maintenance");
        }
        string access = NewToken(), refresh = NewToken(); var expires = DateTimeOffset.UtcNow.AddMinutes(15);
        await using (var used = Database.Command(c, "INSERT INTO auth_refresh_uses(token_hash,session_id) VALUES($1,$2)", tokenHash, session)) await used.ExecuteNonQueryAsync();
        await using (var update = Database.Command(c, "UPDATE auth_sessions SET access_hash=$2,refresh_hash=$3,access_expires=$4 WHERE id=$1", session, Hash(access), Hash(refresh), expires)) await update.ExecuteNonQueryAsync();
        if (restore)
        {
            await using var visit=Database.Command(c, """
                INSERT INTO member_access(session_id,user_id,method,automatic)
                VALUES ($1,$2,COALESCE((SELECT method FROM member_access WHERE session_id=$1 ORDER BY id DESC LIMIT 1),'unknown'),true)
                """,session,user);
            await visit.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync(); return new(user.ToString(), access, refresh, expires);
    }

    public async Task<(Guid User, Guid Session)?> Authenticate(string token)
    {
        if (token.Length != 64) return null;
        await using var cmd = db.Source.CreateCommand("SELECT s.user_id,s.id FROM auth_sessions s JOIN users u ON u.id=s.user_id WHERE s.access_hash=$1 AND s.access_expires>now() AND s.refresh_expires>now() AND NOT s.revoked AND NOT u.disabled");
        cmd.Parameters.AddWithValue(Hash(token));
        await using var r = await cmd.ExecuteReaderAsync();
        return await r.ReadAsync() ? (r.GetGuid(0), r.GetGuid(1)) : null;
    }
    public async Task Logout(Guid session)
    {
        await using var cmd = db.Source.CreateCommand("UPDATE auth_sessions SET revoked=true WHERE id=$1");
        cmd.Parameters.AddWithValue(session); await cmd.ExecuteNonQueryAsync();
    }
}

public sealed class SessionAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, Accounts accounts) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)) return AuthenticateResult.NoResult();
        var session = await accounts.Authenticate(header[7..]);
        if (session == null) return AuthenticateResult.Fail("InvalidToken");
        var claims = new[] { new Claim(ClaimTypes.NameIdentifier, session.Value.User.ToString()), new Claim("session", session.Value.Session.ToString()) };
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name));
    }
}
