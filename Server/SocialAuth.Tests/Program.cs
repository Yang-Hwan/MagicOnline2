using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Assets.Scripts.Exert.BackSys;
using MagicOnline.GameApi;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
var builder=WebApplication.CreateBuilder();builder.Logging.ClearProviders();
builder.WebHost.UseUrls("http://127.0.0.1:0");
builder.Configuration.AddInMemoryCollection(new Dictionary<string,string?> {
    ["Social:Origin"]="https://game.example",["Social:google:ClientId"]="test-google",
    ["Social:google:ClientSecret"]="test-secret",["Social:naver:ClientId"]="test-naver",["Social:naver:ClientSecret"]="test-secret" });
builder.Services.ConfigureHttpJsonOptions(o=>{o.SerializerOptions.PropertyNamingPolicy=null;o.SerializerOptions.UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow;});
builder.Services.AddAuthentication("Test").AddScheme<AuthenticationSchemeOptions,TestAuthentication>("Test",_=>{});
builder.Services.AddAuthorization();builder.Services.AddRateLimiter(o=>o.AddFixedWindowLimiter("auth",v=>{v.PermitLimit=1000;v.Window=TimeSpan.FromMinutes(1);}));
var accounts=new Accounts();var transport=new ProviderTransport();
using var social=new SocialAuth(builder.Configuration,builder.Environment,accounts,new HttpClient(transport));
builder.Services.AddSingleton(social);builder.Services.AddSingleton(accounts);
await using var app=builder.Build();
app.Use(async(ctx,next)=>{try{await next();}catch(ApiFault ex){ctx.Response.StatusCode=ex.Status;await ctx.Response.WriteAsJsonAsync(new{Code=ex.Message});}});
app.UseRateLimiter();app.UseAuthentication();app.UseAuthorization();SocialAuth.Map(app);
await app.StartAsync();
using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){BaseAddress=new Uri(app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single())};
async Task<HttpResponseMessage> Post(string path,object body,Guid? owner=null){
    var request=new HttpRequestMessage(HttpMethod.Post,path){Content=new StringContent(JsonSerializer.Serialize(body),Encoding.UTF8,"application/json")};
    if(owner.HasValue)request.Headers.Authorization=new("Bearer",owner.Value.ToString());
    return await client.SendAsync(request);
}
async Task<FlowFixture> Begin(string provider="google",Guid? owner=null,string? returnUrl=null){
    string verifier=SocialAuthProtocol.Secret(),state=SocialAuthProtocol.Secret();
    var start=await Post((owner.HasValue?"/api/me/social/":"/api/social/")+provider+"/begin-auto",new SocialBegin(SocialAuthProtocol.Challenge(verifier),returnUrl??SocialAuthProtocol.AppReturn,state),owner);
    Check(start.StatusCode==HttpStatusCode.OK,"Begin accepted");
    using var json=JsonDocument.Parse(await start.Content.ReadAsStringAsync());var root=json.RootElement;
    Check(root.GetProperty("Protocol").GetInt32()==2,"Automatic authentication protocol version");
    string ticket=root.GetProperty("Ticket").GetString()!,url=root.GetProperty("Url").GetString()!;
    Check(!url.Contains(ticket)&&!url.Contains(verifier),"Browser launch does not expose app proof");
    var opened=await client.GetAsync(new Uri(url).PathAndQuery);
    Check(opened.StatusCode==HttpStatusCode.Redirect,"Browser authorization redirects");
    string oauthState=Regex.Match(opened.Headers.Location!.Query,@"(?:\?|&)state=([^&]+)").Groups[1].Value;
    string cookie=opened.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
    if(provider=="google")Check(opened.Headers.Location.Query.Contains("code_challenge_method=S256"),"Google PKCE preserved");
    return new(provider,owner,verifier,state,ticket,oauthState,cookie,returnUrl??SocialAuthProtocol.AppReturn);
}
async Task<(HttpResponseMessage Response,string Return)> Callback(FlowFixture flow,string? code="provider-code",bool cookie=true,string? provider=null){
    var request=new HttpRequestMessage(HttpMethod.Get,"/api/social/"+(provider??flow.Provider)+"/callback?state="+flow.OAuthState+(code==null?"&error=access_denied":"&code="+code));
    if(cookie)request.Headers.Add("Cookie",flow.Cookie);
    var response=await client.SendAsync(request);var html=await response.Content.ReadAsStringAsync();
    var url=WebUtility.HtmlDecode(Regex.Match(html,"<a href=\"([^\"]+)\"").Groups[1].Value);
    if(response.IsSuccessStatusCode){
        Check(!html.Contains("인증번호")&&!html.Contains(flow.Ticket)&&!html.Contains(flow.Verifier),"No human code, ticket or verifier on browser page");
        Check(response.Headers.CacheControl?.NoStore==true&&response.Headers.Contains("Content-Security-Policy"),"Callback page cannot be cached or framed");
    }
    return(response,url);
}
async Task<HttpResponseMessage> Finish(FlowFixture flow,string code,string? verifier=null,Guid? owner=null)=>await Post(owner.HasValue?"/api/me/social/finish-auto":"/api/social/finish-auto",new SocialProof(flow.Ticket,code,verifier??flow.Verifier,"guest-key"),owner);

Check(SocialAuthProtocol.IsReturnUrl(SocialAuthProtocol.AppReturn),"App return accepted");
Check(SocialAuthProtocol.IsReturnUrl("http://127.0.0.1:34567/social/complete"),"Loopback return accepted");
foreach(var url in new[]{"https://evil.example/social/complete","http://localhost:34567/social/complete","http://127.0.0.1:80/social/complete","http://127.0.0.1:34567/admin","http://127.0.0.1:34567/social/complete?x=1",SocialAuthProtocol.AppReturn+"#x","javascript:alert(1)"}){
    Check(!SocialAuthProtocol.IsReturnUrl(url),"Unsafe return rejected");
    var bad=await Post("/api/social/google/begin-auto",new SocialBegin(SocialAuthProtocol.Challenge(SocialAuthProtocol.Secret()),url,SocialAuthProtocol.Secret()));
    Check(bad.StatusCode==HttpStatusCode.BadRequest,"API rejects unsafe return");
}
Check((await Post("/api/social/google/begin-auto",new SocialBegin("bad",SocialAuthProtocol.AppReturn,SocialAuthProtocol.Secret()))).StatusCode==HttpStatusCode.BadRequest,"Missing app challenge rejected");
Check((await Post("/api/me/social/google/begin-auto",new SocialBegin(SocialAuthProtocol.Challenge(SocialAuthProtocol.Secret()),SocialAuthProtocol.AppReturn,SocialAuthProtocol.Secret()))).StatusCode==HttpStatusCode.Unauthorized,"Link initiation requires authentication");

var login=await Begin();
Check((await Callback(login,cookie:false)).Response.StatusCode==HttpStatusCode.BadRequest,"Missing browser cookie rejected without consuming request");
Check((await Callback(login,provider:"naver")).Response.StatusCode==HttpStatusCode.BadRequest,"Provider substitution rejected without consuming request");
var callback=await Callback(login);
Check(SocialAuthProtocol.TryReadReturn(callback.Return,login.ReturnUrl,login.State,out var completion,out _)&&SocialAuthProtocol.IsSecret(completion),"App receives a completion code automatically");
Check(!SocialAuthProtocol.TryReadReturn(callback.Return,login.ReturnUrl,SocialAuthProtocol.Secret(),out _,out _),"Different app request cannot accept callback");
Check(!SocialAuthProtocol.TryReadReturn(callback.Return+"&code="+completion,login.ReturnUrl,login.State,out _,out _),"Duplicate parameters rejected");
Check(!SocialAuthProtocol.TryReadReturn(callback.Return+"#extra",login.ReturnUrl,login.State,out _,out _),"Callback fragments rejected");
Check((await Finish(login,completion!,SocialAuthProtocol.Secret())).StatusCode==HttpStatusCode.BadRequest,"Intercepted completion cannot finish without app verifier");
Check((await Finish(login,SocialAuthProtocol.Secret())).StatusCode==HttpStatusCode.BadRequest,"Wrong completion rejected without consuming request");
Check((await Finish(login,completion!,owner:Guid.NewGuid())).StatusCode==HttpStatusCode.BadRequest,"Login cannot be substituted for account linking");
var concurrent=await Task.WhenAll(Enumerable.Range(0,8).Select(_=>Finish(login,completion!)));
Check(concurrent.Count(r=>r.StatusCode==HttpStatusCode.OK)==1&&accounts.Calls==1,"Parallel completion is consumed exactly once");
Check(concurrent.Count(r=>r.StatusCode==HttpStatusCode.BadRequest)==7,"Replayed completions rejected");

var ownerId=Guid.NewGuid();var linking=await Begin("naver",ownerId,"http://127.0.0.1:34567/social/complete");
var linkedCallback=await Callback(linking);
Check(SocialAuthProtocol.TryReadReturn(linkedCallback.Return,linking.ReturnUrl,linking.State,out var linkCode,out _),"PC/Editor receives loopback callback");
Check((await Finish(linking,linkCode!)).StatusCode==HttpStatusCode.BadRequest,"Link cannot issue an unrelated login");
Check((await Finish(linking,linkCode!,owner:Guid.NewGuid())).StatusCode==HttpStatusCode.BadRequest,"Link owner cannot be changed");
Check((await Finish(linking,linkCode!,owner:ownerId)).StatusCode==HttpStatusCode.OK&&accounts.LastOwner==ownerId&&accounts.LastGuestKey=="guest-key","Link preserves original player and guest proof");

var cancelled=await Begin("naver");var cancelledCallback=await Callback(cancelled,null);
Check(SocialAuthProtocol.TryReadReturn(cancelledCallback.Return,cancelled.ReturnUrl,cancelled.State,out _,out var cancelError)&&cancelError=="SocialCancelled","Provider cancellation returns to app");
Check((await Finish(cancelled,SocialAuthProtocol.Secret())).StatusCode==HttpStatusCode.BadRequest,"Cancelled flow cannot finish");
var failed=await Begin();transport.Fail=true;var failedCallback=await Callback(failed);transport.Fail=false;
Check(SocialAuthProtocol.TryReadReturn(failedCallback.Return,failed.ReturnUrl,failed.State,out _,out var failedError)&&failedError=="SocialFailed","Provider failure returns actionable app error");
Check(accounts.Calls==2,"Cancelled and failed callbacks cannot modify accounts");
var expired=await Begin();var expiryCallback=await Callback(expired);
SocialAuthProtocol.TryReadReturn(expiryCallback.Return,expired.ReturnUrl,expired.State,out var expiredCode,out _);
var cache=(MemoryCache)typeof(SocialAuth).GetField("cache",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(social)!;
cache.Remove("verified:"+expired.Ticket);
Check((await Finish(expired,expiredCode!)).StatusCode==HttpStatusCode.BadRequest,"Expired/removed results cannot finish");
Check(accounts.Calls==2,"Expired flow cannot modify accounts");
foreach(var legacyOwner in new Guid?[]{null,Guid.NewGuid()}){
    string prefix=legacyOwner.HasValue?"/api/me/social/":"/api/social/";
    var legacyStart=await Post(prefix+"google/begin",new{},legacyOwner);
    Check(legacyStart.StatusCode==HttpStatusCode.OK,"Existing app begin still works");
    using var legacyJson=JsonDocument.Parse(await legacyStart.Content.ReadAsStringAsync());
    string ticket=legacyJson.RootElement.GetProperty("Ticket").GetString()!;
    Check(legacyJson.RootElement.GetProperty("Protocol").GetInt32()==1,"Existing app is isolated from automatic protocol");
    var launch=await client.GetAsync(new Uri(legacyJson.RootElement.GetProperty("Url").GetString()!).PathAndQuery);
    string state=Regex.Match(launch.Headers.Location!.Query,@"(?:\?|&)state=([^&]+)").Groups[1].Value;
    var request=new HttpRequestMessage(HttpMethod.Get,"/api/social/google/callback?state="+state+"&code=legacy-code");
    request.Headers.Add("Cookie",launch.Headers.GetValues("Set-Cookie").Single().Split(';')[0]);
    var page=await client.SendAsync(request);string html=await page.Content.ReadAsStringAsync();
    Check(page.Headers.Contains("Content-Security-Policy")&&html.Contains(legacyOwner.HasValue?"기존 선수 계정 연동":"게임 로그인 및 신규 가입"),"Existing app browser protections and purpose are preserved");
    string pin=Regex.Match(html,"<h1>([0-9]{8})</h1>").Groups[1].Value;
    Check(pin.Length==8,"Existing app browser PIN flow is preserved");
    Check((await Post(prefix+"finish-auto",new SocialProof(ticket,pin,SocialAuthProtocol.Secret(),""),legacyOwner)).StatusCode==HttpStatusCode.BadRequest,"Legacy result cannot cross into automatic completion");
    var legacyFinish=await Post(prefix+"finish",new LegacySocialProof(ticket,pin,""),legacyOwner);
    Check(legacyFinish.StatusCode==HttpStatusCode.OK,"Existing app can finish authentication");
    Check((await Post(prefix+"finish",new LegacySocialProof(ticket,pin,""),legacyOwner)).StatusCode==HttpStatusCode.BadRequest,"Existing app PIN cannot be replayed");
}
var isolated=await Begin();var isolatedCallback=await Callback(isolated);
SocialAuthProtocol.TryReadReturn(isolatedCallback.Return,isolated.ReturnUrl,isolated.State,out var isolatedCode,out _);
Check((await Post("/api/social/finish",new LegacySocialProof(isolated.Ticket,isolatedCode!,""))).StatusCode==HttpStatusCode.BadRequest,"Automatic result cannot downgrade to legacy completion");
Check((await Finish(isolated,isolatedCode!)).StatusCode==HttpStatusCode.OK,"Downgrade attempt does not consume valid automatic result");
var capabilities=await client.GetStringAsync("/api/social/providers");
Check(JsonDocument.Parse(capabilities).RootElement.GetProperty("Protocol").GetInt32()==2,"Deployment exposes automatic protocol capability");
await app.StopAsync();Console.WriteLine($"PASS: {checks} social authentication checks; no external OAuth or database used.");

record FlowFixture(string Provider,Guid? Owner,string Verifier,string State,string Ticket,string OAuthState,string Cookie,string ReturnUrl);
sealed class ProviderTransport : HttpMessageHandler {
    public bool Fail;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){
        string host=request.RequestUri!.Host;
        bool profile=host is "openidconnect.googleapis.com" or "openapi.naver.com";
        string json=Fail?"invalid-json":profile?(host=="openidconnect.googleapis.com"?"{\"sub\":\"google-subject\"}":"{\"resultcode\":\"00\",\"response\":{\"id\":\"naver-subject\"}}") : "{\"access_token\":\"provider-token\"}";
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(json)});
    }
}
sealed class TestAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,ILoggerFactory logger,UrlEncoder encoder):AuthenticationHandler<AuthenticationSchemeOptions>(options,logger,encoder){
    protected override Task<AuthenticateResult> HandleAuthenticateAsync(){
        string header=Request.Headers.Authorization.ToString();
        if(!header.StartsWith("Bearer ")||!Guid.TryParse(header[7..],out var owner))return Task.FromResult(AuthenticateResult.NoResult());
        var identity=new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,owner.ToString()),new Claim("session",Guid.NewGuid().ToString())},Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity),Scheme.Name)));
    }
}
namespace MagicOnline.GameApi {
    public sealed class ApiFault(int status,string code):Exception(code){public int Status=>status;}
    public sealed class Accounts {
        public int Calls;public Guid? LastOwner;public string? LastGuestKey;
        public Task<string[]> Providers(Guid user)=>Task.FromResult(Array.Empty<string>());
        public Task<object> Social(string provider,string subject,Guid? owner,Guid? session,string? guestKey){
            Interlocked.Increment(ref Calls);LastOwner=owner;LastGuestKey=guestKey;
            return Task.FromResult<object>(new{UserId=(owner??Guid.NewGuid()).ToString(),LoginId=provider+":test",Tokens=owner==null?new{AccessToken="test-only"}:null});
        }
    }
}
