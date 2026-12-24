using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MagicOnline.GameApi;
using MagicOnline.MatchSettlement;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Assets.Scripts.Prack.BackSys.ChartData;
using Assets.Scripts.Prack.BackSys.GameData;

// Real HTTP + PostgreSQL checks. Uses new, clearly prefixed development users; never deletes existing data.
var url = args.FirstOrDefault() ?? "http://127.0.0.1:5081";
if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || !uri.IsLoopback) throw new Exception("Tests are restricted to a local API.");
using var http = new HttpClient { BaseAddress = uri };
const long signupCoin = 100000; // Fresh DB fixture: BustMemReg grants Coin.
int passed = 0;
void Check(bool condition, string name) { if (!condition) throw new Exception("FAIL: " + name); Console.WriteLine("PASS: " + name); passed++; }
async Task<(HttpStatusCode Status, JsonElement Body)> Call(string path, object? body = null, string? token = null, string method = "POST")
{
    using var request = new HttpRequestMessage(new HttpMethod(method), path);
    if (body != null) request.Content = JsonContent.Create(body, options: new JsonSerializerOptions(JsonSerializerDefaults.Web) { IncludeFields = true });
    if (token != null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    using var response = await http.SendAsync(request); string text = await response.Content.ReadAsStringAsync();
    return (response.StatusCode, string.IsNullOrEmpty(text) ? default : JsonSerializer.Deserialize<JsonElement>(text));
}
var suffix = Guid.NewGuid().ToString("N")[..12]; string password = "Test-" + Guid.NewGuid().ToString("N");
var health = await Call("/health", method: "GET"); Check(health.Status == HttpStatusCode.OK, "DB-backed health");
PlayUpdateChecks.Run((await Call("/api/operations/status",method:"GET")).Body, Check);
Check((await Call("/api/me", method: "GET")).Status == HttpStatusCode.Unauthorized, "anonymous private profile denied");
var a = await Call("/api/auth/register", new { LoginId = "verify_a_" + suffix, Password = password });
var b = await Call("/api/auth/register", new { LoginId = "verify_b_" + suffix, Password = password });
Check(a.Status == HttpStatusCode.OK && b.Status == HttpStatusCode.OK, "two new accounts created");
string at = a.Body.GetProperty("AccessToken").GetString()!, bt = b.Body.GetProperty("AccessToken").GetString()!;
string au = a.Body.GetProperty("UserId").GetString()!, bu = b.Body.GetProperty("UserId").GetString()!;
await UserSeriesChecks.Run(at,bt,Call,Check,args.Contains("--series-only")?Guid.Parse(au):null);
if(args.Contains("--series-only"))return;
Check(au != bu, "server-generated distinct IDs");
Check((await Call("/api/auth/register", new { LoginId = "VERIFY_A_" + suffix, Password = password })).Status == HttpStatusCode.Conflict, "case-insensitive login uniqueness");
Check((await Call("/api/auth/login", new { LoginId = "verify_a_" + suffix, Password = "incorrect-password" })).Status == HttpStatusCode.Unauthorized, "wrong password rejected");
Check((await Call("/api/auth/login", new { LoginId = "verify_a_" + suffix, Password = password })).Status == HttpStatusCode.OK, "password login succeeds");
Check((await Call("/api/me", token: at, method: "GET")).Body.GetProperty("Coin").GetInt64() == signupCoin, "seed registration reward applied");
var opponent = (await Call("/api/players/" + bu, token: at, method: "GET")).Body;
Check(opponent.GetProperty("Coin").GetInt64() == signupCoin, "opponent card can read game coin display");
Check(!opponent.TryGetProperty("Jem", out _) && !opponent.TryGetProperty("LoginId", out _), "opponent card excludes account-private fields");
Check((await Call("/api/me/profile", new { NickName = "Changed", AvatarIdx = 1, Coin = 9999 }, at, "PATCH")).Status == HttpStatusCode.BadRequest, "profile cannot set wallet fields");
var refreshed = await Call("/api/auth/refresh", new { RefreshToken = a.Body.GetProperty("RefreshToken").GetString() });
Check(refreshed.Status == HttpStatusCode.OK, "refresh rotates token");
Check((await Call("/api/me", token: at, method: "GET")).Status == HttpStatusCode.Unauthorized, "old access token invalid after rotation");
Check((await Call("/api/auth/refresh", new { RefreshToken = a.Body.GetProperty("RefreshToken").GetString() })).Status == HttpStatusCode.Unauthorized, "refresh reuse denied");
Check((await Call("/api/me", token: refreshed.Body.GetProperty("AccessToken").GetString(), method: "GET")).Status == HttpStatusCode.Unauthorized, "refresh reuse revokes latest session");
var login = await Call("/api/auth/login", new { LoginId = "verify_a_" + suffix, Password = password }); at = login.Body.GetProperty("AccessToken").GetString()!;
var halls = (await Call("/api/charts/SkillMatch", token: at, method: "GET")).Body.EnumerateArray().ToArray();
Check(halls.Any(h=>h.GetProperty("HallIdx").GetInt32()==1 && h.GetProperty("MatchBall").GetInt32()==3) &&
      halls.Any(h=>h.GetProperty("HallIdx").GetInt32()==2 && h.GetProperty("MatchBall").GetInt32()==4), "3/4-ball seed charts available");
await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Call("/api/me/attendance", token: at)));
Check((await Call("/api/me", token: at, method: "GET")).Body.GetProperty("Coin").GetInt64() == signupCoin, "concurrent attendance records check-in without crediting wallet");
string match = Guid.NewGuid().ToString("N");
var rules = MatchRulesContract.FromHall(JsonSerializer.Deserialize<SkillMatchData>(halls.Single(h => h.GetProperty("HallIdx").GetInt32() == 2).GetRawText(), Database.Json)!, MatchRulesContract.Pavilion);
var registration = new { RequestId = match, OpponentUserId = bu, HallId = 2, Rules = rules };
Check((await Call("/api/matches", registration, at)).Status == HttpStatusCode.OK, "match registration from server chart");
Check((await Call("/api/matches", registration, at)).Status == HttpStatusCode.OK, "registration retry idempotent");
Check(!(await Call($"/api/matches/{match}/ready", new { Rules = rules }, at)).Body.GetProperty("Playing").GetBoolean(), "one readiness cannot debit both users");
var ready = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Call($"/api/matches/{match}/ready", new { Rules = rules }, bt)));
Check(ready.All(r => r.Status == HttpStatusCode.OK && r.Body.GetProperty("Playing").GetBoolean()), "concurrent ready replies confirm play");
var nextRoom = new { RequestId = Guid.NewGuid().ToString("N"), OpponentUserId = bu, HallId = 2, Rules = rules };
var pendingHost = await Call("/api/matches/prepare", nextRoom, at);
var pendingGuest = await Call("/api/matches/check-availability", token:bt);
Check(new[]{pendingHost,pendingGuest}.All(x=>x.Status==HttpStatusCode.Conflict &&
    x.Body.GetProperty("Code").GetString()=="PreviousMatchPending"), "both seats wait for previous match without evicting it");
// Opt in only on an isolated loopback schema. Keep the window active through the normal
// concurrent result/receipt/ranking checks below.
long testWindow=0;
var opsConfig=Environment.GetEnvironmentVariable("ConnectionStrings__GameDb");
if(args.Contains("--operations"))
{
    var cs=new NpgsqlConnectionStringBuilder(opsConfig);
    if(cs.Host is not ("localhost" or "127.0.0.1") || cs.SearchPath!="mc_ops_verify_1217")
        throw new Exception("Use only the local mc_ops_verify_1217 schema.");
    // Both existing players are in a live match. A busy caller gets PreviousMatchPending
    // before the maintenance check, so use an idle caller for the new-match test.
    var idle = await Call("/api/auth/register", new { LoginId = "verify_idle_" + suffix, Password = password });
    var idleToken = idle.Body.GetProperty("AccessToken").GetString()!;
    await using var c=new NpgsqlConnection(opsConfig);await c.OpenAsync();
    await using var create=Database.Command(c,"""
        INSERT INTO maintenance_windows(scope,emergency,message,reason,notify_at,stop_matches_at,starts_at,ends_at)
        VALUES('All',true,'검증 중','test',now()-interval '30 minutes',now()-interval '5 minutes',
          now(),now()+interval '3 minutes') RETURNING id
        """);
    testWindow=(long)(await create.ExecuteScalarAsync())!;
    await using var edges=Database.Command(c,"""
        SELECT NOT operation_blocked('NewMatch',stop_matches_at-interval '1 millisecond')
          AND operation_blocked('NewMatch',stop_matches_at) AND NOT operation_blocked('Shop',stop_matches_at)
          AND operation_blocked('All',starts_at) AND NOT operation_blocked('All',ends_at)
        FROM maintenance_windows WHERE id=$1
        """,testWindow);
    Check(await edges.ExecuteScalarAsync() is true,"maintenance half-open cutoffs");
    var status=await Call("/api/operations/status",method:"GET");
    Check(status.Status==HttpStatusCode.OK && status.Body.GetProperty("State").GetString()=="Maintenance","public status before login");
    Check((await Call("/api/auth/login",new { LoginId="test",Password="invalid" })).Status==HttpStatusCode.ServiceUnavailable,"login held");
    Check((await Call("/api/matches",registration,at)).Status==HttpStatusCode.OK,"registered retry during outage");
    var fresh=await Call("/api/matches/prepare",new { RequestId=Guid.NewGuid().ToString("N"),OpponentUserId=bu,HallId=2,Rules=rules },idleToken);
    Check(fresh.Status==HttpStatusCode.ServiceUnavailable && fresh.Body.GetProperty("Code").GetString()=="Maintenance","new match denied");
    Check(fresh.Body.GetProperty("RetryAfterSeconds").GetInt32()==30,"maintenance retry interval");
    Check((await Call($"/api/matches/{Guid.NewGuid():N}/equipment",new { OpponentUserId=bu },at)).Status==HttpStatusCode.ServiceUnavailable,"friendly match denied");
    Check((await Call("/api/shop/purchases",new {RequestId=Guid.NewGuid(),ProductId=1,ExpectedPriceGem=1,ExpectedRevision=1},at)).Status==HttpStatusCode.ServiceUnavailable,"purchase denied");
    Check((await Call($"/api/matches/{match}/heartbeat",token:at)).Status==HttpStatusCode.NoContent,"heartbeat during maintenance");
}
// Pavilion reserves ScoreTransfer entry in match state and debits at settlement.
long playingCoin = rules.CoinPolicy == (int)CoinPolicy.ScoreTransfer ? signupCoin : signupCoin - rules.EntryCoin;
Check((await Call("/api/me", token: at, method: "GET")).Body.GetProperty("Coin").GetInt64() == playingCoin, "entry reservation A");
Check((await Call("/api/me", token: bt, method: "GET")).Body.GetProperty("Coin").GetInt64() == playingCoin, "entry reservation B");
var report = new { ScoreA = 3, ScoreB = 0, WinnerSeat = 0 };
Check((await Call($"/api/matches/{match}/result", new { ScoreA=0, ScoreB=3, WinnerSeat=0 },at)).Status == HttpStatusCode.Conflict, "winner contradicting score rejected");
Check((await Call($"/api/matches/{match}/result", new { ScoreA=0, ScoreB=0, WinnerSeat=1 },at)).Status == HttpStatusCode.Conflict, "tie with a winner rejected");
Check((await Call($"/api/matches/{match}/result", new { ScoreA=1, ScoreB=0, WinnerSeat=-1 },at)).Status == HttpStatusCode.Conflict, "unequal-score draw rejected");
Check((await Call($"/api/matches/{match}",token:at,method:"GET")).Body.GetProperty("Phase").GetString() == "Playing" &&
    (await Call("/api/me",token:at,method:"GET")).Body.GetProperty("Coin").GetInt64() == playingCoin, "invalid results preserve active match and wallet");
await Call($"/api/matches/{match}/result", report, at);
var settles = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Call($"/api/matches/{match}/result", report, bt)));
Check(settles.All(r => r.Status == HttpStatusCode.OK), "parallel settlement retries all return receipt");
if(testWindow>0){
    await using var c=new NpgsqlConnection(opsConfig);await c.OpenAsync();
    await using var finish=Database.Command(c,"UPDATE maintenance_windows SET stopped_at=now() WHERE id=$1",testWindow);
    await finish.ExecuteNonQueryAsync();
    Check((await Call("/api/operations/status",method:"GET")).Body.GetProperty("State").GetString()=="Normal","early release");
    var games=await Call("/api/me/support/matches",token:at,method:"GET");
    Check(games.Status==HttpStatusCode.OK && games.Body.GetProperty("Rows").EnumerateArray().Any(g=>
        g.GetProperty("Id").GetString()==match && g.GetProperty("Result").GetString()=="승리"),"support lists own settled match");
    var ticket=await Call("/api/me/support/tickets",new {RequestKey=Guid.NewGuid(),Category="경기 결과·순위",
        Subject="경기 확인",Body="결과 확인 요청",MatchId=match},at);
    Check(ticket.Status==HttpStatusCode.OK,"member ticket linked to own match");
    var guestLogin=await Call("/api/auth/guest",new {Secret=Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),Create=true});
    var guestToken=guestLogin.Body.GetProperty("AccessToken").GetString()!;
    var question=new {RequestKey=Guid.NewGuid(),Category="게임 오류",Subject="게스트 문의",Body="오류 확인 요청"};
    var submitted=await Call("/api/me/support/tickets",question,guestToken);
    var retried=await Call("/api/me/support/tickets",question,guestToken);
    Check(submitted.Status==HttpStatusCode.OK && retried.Body.GetProperty("Id").GetInt64()==submitted.Body.GetProperty("Id").GetInt64(),"guest submission retries reuse ticket");
    Check((await Call("/api/me/support/tickets/"+submitted.Body.GetProperty("Id"),token:bt,method:"GET")).Status==HttpStatusCode.NotFound,"guest ticket is private");
    Check((await Call("/api/me/push",token:at,method:"GET")).Body.GetProperty("Enabled").GetBoolean()==false,"push off without configuration");
    await DeliveryChecks.Run(opsConfig!,guestLogin.Body.GetProperty("UserId").GetGuid(),Guid.Parse(bu),Check);
}
var board = await Call("/api/rankings?period=alltime&ball=4", token:at, method:"GET");
Check(board.Status == HttpStatusCode.OK && board.Body.GetProperty("Me").GetProperty("Wins").GetInt32()==1,
    "concurrent settlements count one ranking win");
Check((await Call("/api/rankings",method:"GET")).Status==HttpStatusCode.Unauthorized,"rankings require login");
foreach (var period in new[]{"weekly","monthly","alltime"})
foreach (var ball in new[]{"all","3","4"}) {
    var page = await Call($"/api/rankings?period={period}&ball={ball}&limit=100",token:at,method:"GET");
    var me = page.Body.GetProperty("Me");
    Check(page.Status==HttpStatusCode.OK && page.Body.GetProperty("Top").GetArrayLength()<=100 &&
        (ball=="3" ? me.ValueKind==JsonValueKind.Null :
        me.GetProperty("PlayerId").GetString()==au && me.GetProperty("Wins").GetInt32()==1 &&
        me.GetProperty("WinRate").GetDecimal()==100 && me.GetProperty("Rp").GetInt64()>0 &&
        me.GetProperty("Portrait").ValueKind==JsonValueKind.String && me.GetProperty("AvatarIdx").GetInt32()>=0) &&
        !page.Body.GetRawText().Contains("LoginId") && !page.Body.GetRawText().Contains("Email"),
        $"ranking {period}/{ball} uses public fields and session owner");
}
foreach (string filter in new[]{"period=daily","ball=5","limit=101","limit=0"})
    Check((await Call("/api/rankings?"+filter,token:at,method:"GET")).Status==HttpStatusCode.BadRequest,"reject "+filter);
var pa = (await Call("/api/me", token: at, method: "GET")).Body; var pb = (await Call("/api/me", token: bt, method: "GET")).Body;
Check(pa.GetProperty("Coin").GetInt64() == signupCoin + 1 && pb.GetProperty("Coin").GetInt64() == signupCoin - 1, "winner paid entry pool once");
Check(pa.GetProperty("Ball_4_Win").GetInt32() == 1 && pb.GetProperty("Ball_4_Lose").GetInt32() == 1 && pa.GetProperty("Ball_3_Win").GetInt32() == 0, "4-ball and 3-ball stats separated");
Check((await Call("/api/me/history", token: at, method: "GET")).Body.GetArrayLength() == 1, "one personal history");
// A real rematch can lose the network between accepting the invitation and
// reaching the table. The cancellation must also release both active slots.
Check((await Call("/api/matches/check-availability",token:bt)).Status==HttpStatusCode.NoContent,
    "guest released after settlement");
Check((await Call("/api/matches/prepare",nextRoom,at)).Status==HttpStatusCode.OK,
    "same pending request can register after settlement");
Check((await Call($"/api/matches/{nextRoom.RequestId}/cancel-preparation",token:at)).Body.GetProperty("Cancelled").GetBoolean(),
    "release test reservation");
var pending = Guid.NewGuid().ToString("N");
var pendingInput = new { RequestId = pending, OpponentUserId = bu, HallId = 2, Rules = rules };
var beforeA = (await Call("/api/me",token:at,method:"GET")).Body;
var beforeB = (await Call("/api/me",token:bt,method:"GET")).Body;
foreach (int attempt in new[] { 1, 2 })
    Check((await Call("/api/matches/prepare",pendingInput,at)).Status == HttpStatusCode.OK, "safe rematch registration and retry");
Check((await Call("/api/matches",pendingInput,at)).Status == HttpStatusCode.Conflict, "cannot downgrade table confirmation");
foreach (var token in new[]{at,bt,bt})
    Check(!(await Call($"/api/matches/{pending}/ready",new { Rules=rules },token)).Body.GetProperty("Playing").GetBoolean(), "ready does not start a rematch");
foreach (int attempt in new[] { 1, 2 })
    Check(!(await Call($"/api/matches/{pending}/entered",token:at)).Body.GetProperty("Playing").GetBoolean(), "one device and its retry cannot start");
Check((await Call($"/api/matches/{pending}",token:bt,method:"GET")).Body.GetProperty("Phase").GetString()=="Registered","waiting for both tables");
Check((await Call($"/api/matches/{pending}/cancel-preparation",token:bt)).Body.GetProperty("Cancelled").GetBoolean(),"cancel before second table");
Check(!(await Call($"/api/matches/{pending}/entered",token:bt)).Body.GetProperty("Playing").GetBoolean(),"late table ignored");
var voidReceipt=(await Call($"/api/matches/{pending}",token:at,method:"GET")).Body.GetProperty("Receipt");
Check(voidReceipt.GetProperty("Reason").GetString()=="Cancelled" && voidReceipt.GetProperty("ResultA").GetString()=="Void" &&
    voidReceipt.GetProperty("ResultB").GetString()=="Void","cancelled game has no winner");
foreach(var (token,before) in new[]{(at,beforeA),(bt,beforeB)}) {
    var after=(await Call("/api/me",token:token,method:"GET")).Body;
    foreach(var field in new[]{"Coin","Ball_4_Win","Ball_4_Lose","Ball_4_Draw","LvProc"})
        Check(after.GetProperty(field).GetInt64()==before.GetProperty(field).GetInt64(),"cancel preserves "+field);
}
// Direct adapter failure injection verifies rollback against the actual same local database.
var config = new ConfigurationBuilder().AddUserSecrets<Accounts>().AddEnvironmentVariables().Build();
await using var source = NpgsqlDataSource.Create(config.GetConnectionString("GameDb")!);
var store = new PostgresSettlementStore(new Database(source));
try { store.Execute<bool>(match, c => { c.UserA.Coin += 100; throw new InvalidOperationException("injected"); }); } catch (InvalidOperationException) { }
Check((await Call("/api/me", token: at, method: "GET")).Body.GetProperty("Coin").GetInt64() == signupCoin + 1, "exception rolls back wallet");
// Exercise remaining domain policies using real PostgreSQL with a controllable server clock.
var clock = new TestClock { UtcMilliseconds = DateTimeOffset.UtcNow.AddDays(1).ToUnixTimeMilliseconds() };
var service = new SettlementService(store, clock);
// Simulate losing the final HTTP response after both tables posted entry.
// Neither app starts its heartbeat until both have opened turn one.
var interrupted = Guid.NewGuid().ToString("N");
Check((await Call("/api/matches/prepare",new { RequestId=interrupted, OpponentUserId=bu, HallId=2, Rules=rules },at)).Status
    == HttpStatusCode.OK, "new game immediately after a cancelled preparation");
foreach(var token in new[]{at,bt})
    Check(!(await Call($"/api/matches/{interrupted}/ready", new { Rules=rules },token)).Body.GetProperty("Playing").GetBoolean(),
        "consent leaves both seats in preparation");
Check(!(await Call($"/api/matches/{interrupted}/entered",token:at)).Body.GetProperty("Playing").GetBoolean(),"first table waits");
var entries=await Task.WhenAll(Enumerable.Range(0,4).Select(_=>Call($"/api/matches/{interrupted}/entered",token:bt)));
Check(entries.All(r=>r.Status==HttpStatusCode.OK && r.Body.GetProperty("Playing").GetBoolean()),"second table starts exactly once");
Check(!(await Call($"/api/matches/{interrupted}/cancel-preparation",token:at)).Body.GetProperty("Cancelled").GetBoolean(),
    "delayed pregame cleanup cannot convert into a loss");
var noStart = service.EvaluateDisconnect(interrupted,au);
Check(noStart is {ResultA:"Void",ResultB:"Void"} && noStart.EntryA == noStart.RewardA &&
    noStart.EntryB == noStart.RewardB, "no shared first turn, no loss or net charge");
foreach(var (token,before) in new[]{(at,beforeA),(bt,beforeB)}) {
    var after=(await Call("/api/me",token:token,method:"GET")).Body;
    foreach(var field in new[]{"Coin","Ball_4_Win","Ball_4_Lose","Ball_4_Draw","LvProc"})
        Check(after.GetProperty(field).GetInt64()==before.GetProperty(field).GetInt64(),"interrupted start preserves "+field);
}
string Register(int ball, long fee = 1)
{
    var id = Guid.NewGuid().ToString("N");
    service.Register(new VerifiedRegistration(id, au, bu, "A", "B", ball, ball == 3 ? 1 : 2, fee, CoinPolicy.EntryPool, "{}")); return id;
}
string draw = Register(3); service.Ready(draw, au); service.Ready(draw, bu);
service.ConfirmResult(draw, au, new ResultReport(2,2,-1)); service.ConfirmResult(draw, bu, new ResultReport(2,2,-1));
pa = (await Call("/api/me", token: at, method: "GET")).Body;
Check(pa.GetProperty("Coin").GetInt64() == signupCoin + 1 && pa.GetProperty("Ball_3_Draw").GetInt32() == 1, "3-ball draw refunds fees and counts separately");
string abandon = Register(3); service.Ready(abandon, au); service.Ready(abandon, bu);
var admissionDb = new Database(source);
var admission = new Matches(admissionDb, new GameData(admissionDb), service);
bool stillPlaying = false;
try { await admission.CheckAvailability(Guid.Parse(au)); }
catch(ApiFault e) when (e.Status == 409 && e.Message == "PreviousMatchPending") { stillPlaying = true; }
Check(stillPlaying, "admission does not surrender or cancel a live game");
clock.UtcMilliseconds += 46000; service.Heartbeat(abandon, au);
await Task.WhenAll(admission.CheckAvailability(Guid.Parse(au)), admission.CheckAvailability(Guid.Parse(bu)));
Check((await Call("/api/matches/check-availability",token:at)).Status==HttpStatusCode.NoContent &&
    (await Call("/api/matches/check-availability",token:bt)).Status==HttpStatusCode.NoContent,
    "concurrent re-entry releases both slots after a peer timeout");
Check(service.EvaluateDisconnect(abandon, au)?.WinnerUserId == au, "server heartbeat timeout forfeits disconnected user");
string both = Register(4); service.Ready(both, au); service.Ready(both, bu); clock.UtcMilliseconds += 46000;
await admission.CheckAvailability(Guid.Parse(bu));
Check(service.EvaluateDisconnect(both, au)?.Reason == "BothDisconnected", "both disconnected refunds without a loss");
var third = await new Accounts(new Database(source)).Register(new Credentials("verify_c_"+suffix,password));
string invite = Guid.NewGuid().ToString("N"), otherGame = Guid.NewGuid().ToString("N");
service.Register(new VerifiedRegistration(invite,third.UserId,bu,"C","B",3,1,1,CoinPolicy.EntryPool,"{}"));
service.Register(new VerifiedRegistration(otherGame,bu,au,"B","A",3,1,1,CoinPolicy.EntryPool,"{}"));
Check(service.Ready(otherGame,bu) == false && service.Ready(otherGame,au), "unaccepted invitation does not reserve recipient slot");
service.Ready(invite,third.UserId);
bool busyRejected = false;
try { service.Ready(invite,bu); } catch(PostgresException e) when(e.SqlState == PostgresErrorCodes.UniqueViolation) { busyRejected = true; }
Check(busyRejected,"recipient cannot accept two active matches");
Check((await new GameData(new Database(source)).Profile(Guid.Parse(third.UserId))).Coin == signupCoin,"failed acceptance rolls back inviter entry fee");
service.Surrender(invite,third.UserId); service.Surrender(otherGame,au);
string insufficient = Register(4, 999999); service.Ready(insufficient, au);
bool rejected = false; try { service.Ready(insufficient, bu); } catch(InvalidOperationException) { rejected = true; }
Check(rejected, "insufficient funds rejects entire start transaction");
service.Surrender(insufficient, au);
string surrender = Register(3); service.Ready(surrender, au); service.Ready(surrender, bu);
Check(service.Surrender(surrender, bu)?.WinnerUserId == au, "authenticated surrender awards opponent");
string dispute = Register(4); service.Ready(dispute, au); service.Ready(dispute, bu);
service.ConfirmResult(dispute, au,new ResultReport(3,0,0));
Check(service.ConfirmResult(dispute,bu,new ResultReport(0,3,1)) == null, "conflicting results are not paid");
// Check a constraint failure AFTER wallet writes rolls those writes back as well.
long beforeRollback = (await Call("/api/me", token: at, method:"GET")).Body.GetProperty("Coin").GetInt64();
try { store.Execute<bool>(dispute,c => { c.UserA.Coin += 99; c.UserB.Coin = -1; return true; }); } catch(PostgresException) { }
Check((await Call("/api/me", token: at, method:"GET")).Body.GetProperty("Coin").GetInt64() == beforeRollback, "DB constraint rolls back prior user write");
await using (var privateCheck = source.CreateCommand("SELECT count(*) FROM settlement_receipts WHERE data ? 'Match' AND data->>'Match' IS NOT NULL"))
    Check((long)(await privateCheck.ExecuteScalarAsync())! == 0, "permanent receipts exclude expiring detail");
// Only expire rows created by THIS test run, then let the actual server maintenance remove details.
foreach (var table in new[] { "match_history", "user_match_history" })
{
    await using var expire = source.CreateCommand($"UPDATE {table} SET expires_at=now()-interval '1 day' WHERE match_id=$1");
    expire.Parameters.AddWithValue(match); await expire.ExecuteNonQueryAsync();
}
await using (var age = source.CreateCommand("UPDATE settlement_receipts SET settled_at=now()-interval '7 months' WHERE match_id=$1")) { age.Parameters.AddWithValue(match); await age.ExecuteNonQueryAsync(); }
bool removed = false;
for (int i=0;i<15;i++)
{
    await using var query = source.CreateCommand("SELECT NOT EXISTS(SELECT 1 FROM match_history WHERE match_id=$1) AND NOT EXISTS(SELECT 1 FROM user_match_history WHERE match_id=$1) AND NOT EXISTS(SELECT 1 FROM matches WHERE id=$1 AND state->'Registration' ? 'RulesSnapshot')");
    query.Parameters.AddWithValue(match); removed = (bool)(await query.ExecuteScalarAsync())!;
    if(removed) break; await Task.Delay(1000);
}
Check(removed, "maintenance removes expired detail and scrubs rules/names");
Check(service.ConfirmResult(match,au,new ResultReport(3,0,0))?.Reason == "MutualConfirmation", "old receipt prevents re-settlement after history cleanup");
await using (var audit = source.CreateCommand("SELECT count(*) FROM ranking_changes WHERE match_id=$1"))
{
    audit.Parameters.AddWithValue(match);
    var retained = await Call("/api/rankings?period=alltime&ball=4",token:at,method:"GET");
    Check((long)(await audit.ExecuteScalarAsync())! == 12 &&
        retained.Body.GetProperty("Me").GetProperty("Rp").GetInt64()==board.Body.GetProperty("Me").GetProperty("Rp").GetInt64(),
        "six months cleanup preserves RP and all twelve ledger rows");
}
await using (var query = source.CreateCommand("SELECT coin=(SELECT sum(coin_delta) FROM wallet_ledger WHERE user_id=$1) FROM wallets WHERE user_id=$1"))
{ query.Parameters.AddWithValue(Guid.Parse(au)); Check((bool)(await query.ExecuteScalarAsync())!, "wallet equals persistent ledger"); }
Check((await Call("/api/auth/logout", token: at)).Status == HttpStatusCode.NoContent, "logout succeeds");
Check((await Call("/api/me", token: at, method: "GET")).Status == HttpStatusCode.Unauthorized, "logout revokes access");
Console.WriteLine($"{passed} checks passed. Development test users: verify_a_{suffix}, verify_b_{suffix}. Passwords/tokens not logged.");
sealed class TestClock : IServerClock { public long UtcMilliseconds { get; set; } }
