using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;
using Assets.Scripts.Exert.BackSys;
using System.Text.Encodings.Web;

namespace MagicOnline.GameApi;

public sealed record SocialBegin(string CodeChallenge,string ReturnUrl,string ClientState);
public sealed record SocialProof(string Ticket,string Code,string Verifier,string? GuestKey);
public sealed record LegacySocialProof(string Ticket,string Code,string? GuestKey);

public sealed class SocialAuth(IConfiguration config, IWebHostEnvironment environment, Accounts accounts, HttpClient? providerHttp=null) : IDisposable
{
    readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit=4096 });
    readonly HttpClient http = providerHttp ?? new(new HttpClientHandler { AllowAutoRedirect=false,UseCookies=false })
        { Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=65536 };
    record Flow(string Provider,Guid? Owner,string Ticket,string State,string Browser,string Verifier,
        string CodeChallenge,string ReturnUrl,string ClientState,DateTimeOffset Expires);
    record Verified(Flow Flow,string Subject,string Code);
    string Origin => (config["Social:Origin"]??"").TrimEnd('/');
    string Callback(string p) => Origin+"/api/social/"+p+"/callback";
    bool Enabled(string p) => p is "google" or "naver" &&
        Uri.TryCreate(Origin,UriKind.Absolute,out var uri) && uri.GetLeftPart(UriPartial.Authority)==Origin &&
        (uri.Scheme=="https" || (environment.IsDevelopment() && uri.IsLoopback && uri.Scheme=="http")) &&
        !string.IsNullOrWhiteSpace(config[$"Social:{p}:ClientId"]) &&
        !string.IsNullOrWhiteSpace(config[$"Social:{p}:ClientSecret"]);
    static string RandomKey() => SocialAuthProtocol.Secret();
    void Put(string key,object value,DateTimeOffset expires) => cache.Set(key,value,new MemoryCacheEntryOptions
        { AbsoluteExpiration=expires,Size=1 });
    T Take<T>(string key) where T:class
    {
        lock(cache)
        {
            var value=cache.Get<T>(key) ?? throw new ApiFault(400,"SocialExpired");
            cache.Remove(key);
            return value;
        }
    }
    object Begin(string p,Guid? owner,SocialBegin? input)
    {
        if (!Enabled(p)) throw new ApiFault(503,"SocialNotConfigured");
        if (input!=null && (!SocialAuthProtocol.IsChallenge(input.CodeChallenge) || !SocialAuthProtocol.IsSecret(input.ClientState) ||
            !SocialAuthProtocol.IsReturnUrl(input.ReturnUrl))) throw new ApiFault(400,"InvalidSocialRequest");
        var launch=RandomKey();
        var flow=new Flow(p,owner,RandomKey(),RandomKey(),RandomKey(),RandomKey(),
            input?.CodeChallenge??"",input?.ReturnUrl??"",input?.ClientState??"",DateTimeOffset.UtcNow.AddSeconds(SocialAuthProtocol.LifetimeSeconds));
        Put("launch:"+launch,flow,flow.Expires);
        return new { Url=Origin+"/api/social/open/"+launch,flow.Ticket,Protocol=input==null?1:SocialAuthProtocol.Version };
    }
    IResult Open(string launch,HttpContext ctx)
    {
        var flow=Take<Flow>("launch:"+launch);
        var p=flow.Provider;
        ctx.Response.Cookies.Append("mc_"+flow.State,flow.Browser,new CookieOptions {
            HttpOnly=true,Secure=Origin.StartsWith("https:"),SameSite=SameSiteMode.Lax,
            MaxAge=TimeSpan.FromMinutes(5),Path="/api/social/" });
        ctx.Response.Headers["Referrer-Policy"]="no-referrer";
        Put("state:"+flow.State,flow,flow.Expires);
        var args=new Dictionary<string,string?> { ["client_id"]=config[$"Social:{p}:ClientId"],
            ["redirect_uri"]=Callback(p),["response_type"]="code",["state"]=flow.State };
        if (p=="google")
        {
            args["scope"]="openid";
            args["prompt"]="select_account";
            args["code_challenge_method"]="S256";
            args["code_challenge"]=WebEncoders.Base64UrlEncode(SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(flow.Verifier)));
        }
        return Results.Redirect(QueryHelpers.AddQueryString(p=="google" ?
            "https://accounts.google.com/o/oauth2/v2/auth" : "https://nid.naver.com/oauth2.0/authorize",args));
    }
    async Task<IResult> CallbackPage(string provider,HttpContext ctx)
    {
        ctx.Response.Headers["Referrer-Policy"]="no-referrer";
        ctx.Response.Headers.ContentSecurityPolicy="default-src 'none'; frame-ancestors 'none'";
        var state=ctx.Request.Query["state"].ToString();
        var code=ctx.Request.Query["code"].ToString();
        Flow flow;
        lock(cache)
        {
            flow=cache.Get<Flow>("state:"+state) ?? throw new ApiFault(400,"SocialExpired");
            if (flow.Provider!=provider || ctx.Request.Cookies["mc_"+state]!=flow.Browser)
                throw new ApiFault(400,"SocialExpired");
            cache.Remove("state:"+state);
        }
        ctx.Response.Cookies.Delete("mc_"+state,new CookieOptions { Path="/api/social/" });
        if (code.Length==0) return flow.ReturnUrl.Length==0?Results.Text("인증이 취소됐습니다. 게임으로 돌아가 주세요."):ReturnPage(flow,ctx,null,"SocialCancelled");
        try
        {
            var subject=await Identify(provider,state,code,flow.Verifier);
            if (flow.Expires<=DateTimeOffset.UtcNow) throw new InvalidOperationException();
            bool legacy=flow.ReturnUrl.Length==0;
            var completion=legacy?RandomNumberGenerator.GetInt32(10000000,100000000).ToString():SocialAuthProtocol.Secret();
            Put("verified:"+flow.Ticket,new Verified(flow,subject,completion),flow.Expires);
            if(legacy)return Results.Content($"""
                <!doctype html><html lang="ko"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
                <title>매직쿠션 인증</title><h2>매직쿠션 · {(flow.Owner.HasValue?"기존 선수 계정 연동":"게임 로그인 및 신규 가입")}</h2><h1>{completion}</h1>
                <p>게임으로 돌아가 인증번호를 입력해 주세요. 직접 요청한 경우에만 입력하세요.</p></html>
                ""","text/html; charset=utf-8");
            return ReturnPage(flow,ctx,completion,null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or KeyNotFoundException)
        { return flow.ReturnUrl.Length==0?Results.Text("인증을 완료하지 못했습니다. 게임에서 다시 시도해 주세요.",statusCode:502):ReturnPage(flow,ctx,null,"SocialFailed"); }
    }
    static IResult ReturnPage(Flow flow,HttpContext ctx,string? code,string? error)
    {
        string url=flow.ReturnUrl+"?state="+Uri.EscapeDataString(flow.ClientState)+
            (code!=null?"&code="+code:"&error="+error);
        string nonce=RandomKey();
        ctx.Response.Headers.CacheControl="no-store";
        ctx.Response.Headers.XContentTypeOptions="nosniff";
        ctx.Response.Headers.ContentSecurityPolicy=$"default-src 'none'; script-src 'nonce-{nonce}'; style-src 'nonce-{nonce}'; frame-ancestors 'none'; base-uri 'none'";
        string message=error==null?"인증이 완료되었습니다.":error=="SocialCancelled"?"인증을 취소했습니다.":"인증을 완료하지 못했습니다.";
        return Results.Content($$"""
            <!doctype html><html lang="ko"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <title>매직쿠션 인증</title><style nonce="{{nonce}}">body{background:#070d24;color:#fff;font:18px sans-serif;text-align:center;padding:12vh 24px}a{display:inline-block;background:#ffe234;color:#101426;padding:18px 32px;border-radius:12px;text-decoration:none}</style>
            <h1>매직쿠션</h1><h2>{{message}}</h2><p>게임으로 돌아가면 결과를 자동으로 확인합니다.</p>
            <a href="{{HtmlEncoder.Default.Encode(url)}}">게임으로 돌아가기</a><p>자동으로 이동하지 않으면 위 버튼을 눌러 주세요. 자동으로 닫히지 않으면 이 창을 닫아도 됩니다.</p>
            <script nonce="{{nonce}}">function closeAfterReturn(){if(document.hidden)window.close();}document.addEventListener('visibilitychange',closeAfterReturn);setTimeout(closeAfterReturn,1500);window.location.replace({{JsonSerializer.Serialize(url)}});</script></html>
            ""","text/html; charset=utf-8");
    }
    async Task<string> Identify(string p,string state,string code,string verifier)
    {
        var google=p=="google";
        var fields=new Dictionary<string,string> {
            ["grant_type"]="authorization_code", ["client_id"]=config[$"Social:{p}:ClientId"]!,
            ["client_secret"]=config[$"Social:{p}:ClientSecret"]!, ["redirect_uri"]=Callback(p),
            ["code"]=code };
        if (google) fields["code_verifier"]=verifier;
        else fields["state"]=state;
        using var body=new FormUrlEncodedContent(fields);
        using var response=await http.PostAsync(google?"https://oauth2.googleapis.com/token":"https://nid.naver.com/oauth2.0/token",body);
        response.EnsureSuccessStatusCode();
        using var tokens=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        using var lookup=new HttpRequestMessage(HttpMethod.Get,google?
            "https://openidconnect.googleapis.com/v1/userinfo":"https://openapi.naver.com/v1/nid/me");
        lookup.Headers.Authorization=new("Bearer",tokens.RootElement.GetProperty("access_token").GetString());
        using var profile=await http.SendAsync(lookup);
        profile.EnsureSuccessStatusCode();
        using var data=JsonDocument.Parse(await profile.Content.ReadAsStringAsync());
        var root=data.RootElement;
        if (!google && root.GetProperty("resultcode").GetString()!="00") throw new InvalidOperationException();
        return (google ? root.GetProperty("sub") : root.GetProperty("response").GetProperty("id")).GetString()
            ?? throw new InvalidOperationException();
    }
    Task<object> Finish(SocialProof proof,Guid? owner,Guid? session,bool automatic=true)
    {
        bool validCode=automatic?SocialAuthProtocol.IsSecret(proof.Code)&&SocialAuthProtocol.IsSecret(proof.Verifier):
            proof.Code!=null&&proof.Code.Length==8&&proof.Code.All(c=>c is >= '0' and <= '9');
        if (!SocialAuthProtocol.IsSecret(proof.Ticket)||!validCode)
            throw new ApiFault(400,"SocialExpired");
        var key="verified:"+proof.Ticket;
        Verified verified;
        lock(cache)
        {
            verified=cache.Get<Verified>(key) ?? throw new ApiFault(400,"SocialExpired");
            if (verified.Flow.Owner!=owner || automatic!=(verified.Flow.ReturnUrl.Length>0) || !Equal(verified.Code,proof.Code!) ||
                (automatic&&!Equal(verified.Flow.CodeChallenge,SocialAuthProtocol.Challenge(proof.Verifier)))) throw new ApiFault(400,"SocialExpired");
            cache.Remove(key);
        }
        return accounts.Social(verified.Flow.Provider,verified.Subject,owner,session,proof.GuestKey);
    }
    static bool Equal(string a,string b)=>CryptographicOperations.FixedTimeEquals(
        System.Text.Encoding.ASCII.GetBytes(a),System.Text.Encoding.ASCII.GetBytes(b));
    public static void Map(WebApplication app)
    {
        static Guid Id(ClaimsPrincipal u)=>Guid.Parse(u.FindFirstValue(ClaimTypes.NameIdentifier)!);
        app.MapGet("/api/social/providers",(SocialAuth a)=>new { Google=a.Enabled("google"),Naver=a.Enabled("naver"),Protocol=SocialAuthProtocol.Version });
        app.MapGet("/api/me/social",async (ClaimsPrincipal u,Accounts a)=>new { Providers=await a.Providers(Id(u)) }).RequireAuthorization();
        app.MapPost("/api/social/{provider}/begin-auto",(string provider,SocialBegin input,SocialAuth a)=>a.Begin(provider,null,input)).RequireRateLimiting("auth");
        app.MapPost("/api/me/social/{provider}/begin-auto",(string provider,SocialBegin input,ClaimsPrincipal u,SocialAuth a)=>a.Begin(provider,Id(u),input)).RequireAuthorization().RequireRateLimiting("auth");
        app.MapPost("/api/social/{provider}/begin",(string provider,SocialAuth a)=>a.Begin(provider,null,null)).RequireRateLimiting("auth");
        app.MapPost("/api/me/social/{provider}/begin",(string provider,ClaimsPrincipal u,SocialAuth a)=>a.Begin(provider,Id(u),null)).RequireAuthorization().RequireRateLimiting("auth");
        app.MapGet("/api/social/open/{launch}",(string launch,HttpContext ctx,SocialAuth a)=>a.Open(launch,ctx));
        app.MapGet("/api/social/{provider}/callback",(string provider,HttpContext ctx,SocialAuth a)=>a.CallbackPage(provider,ctx));
        app.MapPost("/api/social/finish-auto",(SocialProof proof,SocialAuth a)=>a.Finish(proof,null,null)).RequireRateLimiting("auth");
        app.MapPost("/api/me/social/finish-auto",(SocialProof proof,ClaimsPrincipal u,SocialAuth a)=>
            a.Finish(proof,Id(u),Guid.Parse(u.FindFirstValue("session")!))).RequireAuthorization().RequireRateLimiting("auth");
        app.MapPost("/api/social/finish",(LegacySocialProof proof,SocialAuth a)=>a.Finish(new(proof.Ticket,proof.Code,"",proof.GuestKey),null,null,false)).RequireRateLimiting("auth");
        app.MapPost("/api/me/social/finish",(LegacySocialProof proof,ClaimsPrincipal u,SocialAuth a)=>
            a.Finish(new(proof.Ticket,proof.Code,"",proof.GuestKey),Id(u),Guid.Parse(u.FindFirstValue("session")!),false)).RequireAuthorization().RequireRateLimiting("auth");
    }
    public void Dispose() { cache.Dispose(); http.Dispose(); }
}
