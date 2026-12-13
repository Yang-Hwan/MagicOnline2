using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Caching.Memory;

namespace MagicOnline.GameApi;

public sealed record SocialProof(string Ticket,string Code,string? GuestKey);

public sealed class SocialAuth(IConfiguration config, IWebHostEnvironment environment, Accounts accounts) : IDisposable
{
    readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit=4096 });
    readonly HttpClient http = new(new HttpClientHandler { AllowAutoRedirect=false,UseCookies=false })
        { Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=65536 };
    record Flow(string Provider,Guid? Owner,string Ticket,string State,string Browser,string Verifier);
    record Verified(Flow Flow,string Subject,string Code);
    string Origin => (config["Social:Origin"]??"").TrimEnd('/');
    string Callback(string p) => Origin+"/api/social/"+p+"/callback";
    bool Enabled(string p) => p is "google" or "naver" &&
        Uri.TryCreate(Origin,UriKind.Absolute,out var uri) && uri.GetLeftPart(UriPartial.Authority)==Origin &&
        (uri.Scheme=="https" || (environment.IsDevelopment() && uri.IsLoopback && uri.Scheme=="http")) &&
        !string.IsNullOrWhiteSpace(config[$"Social:{p}:ClientId"]) &&
        !string.IsNullOrWhiteSpace(config[$"Social:{p}:ClientSecret"]);
    static string RandomKey() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    void Put(string key,object value) => cache.Set(key,value,new MemoryCacheEntryOptions
        { AbsoluteExpirationRelativeToNow=TimeSpan.FromMinutes(5),Size=1 });
    T Take<T>(string key) where T:class
    {
        lock(cache)
        {
            var value=cache.Get<T>(key) ?? throw new ApiFault(400,"SocialExpired");
            cache.Remove(key);
            return value;
        }
    }
    object Begin(string p,Guid? owner)
    {
        if (!Enabled(p)) throw new ApiFault(503,"SocialNotConfigured");
        var launch=RandomKey();
        var flow=new Flow(p,owner,RandomKey(),RandomKey(),RandomKey(),RandomKey());
        Put("launch:"+launch,flow);
        return new { Url=Origin+"/api/social/open/"+launch,flow.Ticket };
    }
    IResult Open(string launch,HttpContext ctx)
    {
        var flow=Take<Flow>("launch:"+launch);
        var p=flow.Provider;
        ctx.Response.Cookies.Append("mc_"+flow.State,flow.Browser,new CookieOptions {
            HttpOnly=true,Secure=Origin.StartsWith("https:"),SameSite=SameSiteMode.Lax,
            MaxAge=TimeSpan.FromMinutes(5),Path="/api/social/" });
        ctx.Response.Headers["Referrer-Policy"]="no-referrer";
        Put("state:"+flow.State,flow);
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
        var flow=Take<Flow>("state:"+state);
        if (flow.Provider!=provider || ctx.Request.Cookies["mc_"+state]!=flow.Browser)
            throw new ApiFault(400,"SocialExpired");
        ctx.Response.Cookies.Delete("mc_"+state,new CookieOptions { Path="/api/social/" });
        if (code.Length==0) return Results.Text("인증이 취소됐습니다. 게임으로 돌아가 주세요.");
        try
        {
            var subject=await Identify(provider,state,code,flow.Verifier);
            var pin=RandomNumberGenerator.GetInt32(10000000,100000000).ToString();
            Put("verified:"+flow.Ticket,new Verified(flow,subject,pin));
            var purpose=flow.Owner.HasValue?"기존 선수 계정 연동":"게임 로그인 및 신규 가입";
            return Results.Content($"""
                <!doctype html><html lang="ko"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
                <title>매직쿠션 인증</title><h2>매직쿠션 · {purpose}</h2><h1>{pin}</h1>
                <p>게임으로 돌아가 5분 안에 인증번호를 입력해 주세요.</p>
                <p>직접 요청한 경우에만 입력하세요. 다른 사람에게 번호를 알려주지 마세요.</p></html>
                ""","text/html; charset=utf-8");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException or KeyNotFoundException)
        { return Results.Text("인증을 완료하지 못했습니다. 게임에서 다시 시도해 주세요.",statusCode:502); }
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
    Task<object> Finish(SocialProof proof,Guid? owner,Guid? session)
    {
        var key="verified:"+proof.Ticket;
        var verified=Take<Verified>(key);
        if (verified.Flow.Owner!=owner || verified.Code!=proof.Code) throw new ApiFault(400,"SocialExpired");
        return accounts.Social(verified.Flow.Provider,verified.Subject,owner,session,proof.GuestKey);
    }
    public static void Map(WebApplication app)
    {
        static Guid Id(ClaimsPrincipal u)=>Guid.Parse(u.FindFirstValue(ClaimTypes.NameIdentifier)!);
        app.MapGet("/api/social/providers",(SocialAuth a)=>new { Google=a.Enabled("google"),Naver=a.Enabled("naver") });
        app.MapGet("/api/me/social",async (ClaimsPrincipal u,Accounts a)=>new { Providers=await a.Providers(Id(u)) }).RequireAuthorization();
        app.MapPost("/api/social/{provider}/begin",(string provider,SocialAuth a)=>a.Begin(provider,null)).RequireRateLimiting("auth");
        app.MapPost("/api/me/social/{provider}/begin",(string provider,ClaimsPrincipal u,SocialAuth a)=>a.Begin(provider,Id(u))).RequireAuthorization().RequireRateLimiting("auth");
        app.MapGet("/api/social/open/{launch}",(string launch,HttpContext ctx,SocialAuth a)=>a.Open(launch,ctx));
        app.MapGet("/api/social/{provider}/callback",(string provider,HttpContext ctx,SocialAuth a)=>a.CallbackPage(provider,ctx));
        app.MapPost("/api/social/finish",(SocialProof proof,SocialAuth a)=>a.Finish(proof,null,null)).RequireRateLimiting("auth");
        app.MapPost("/api/me/social/finish",(SocialProof proof,ClaimsPrincipal u,SocialAuth a)=>
            a.Finish(proof,Id(u),Guid.Parse(u.FindFirstValue("session")!))).RequireAuthorization().RequireRateLimiting("auth");
    }
    public void Dispose() { cache.Dispose(); http.Dispose(); }
}
