using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace MagicOnline.GameApi;

// Only server configuration contains the service account. No user-entered text is sent to FCM.
public sealed class FirebaseGateway : IPushGateway, IDisposable
{
    const string TokenUri="https://oauth2.googleapis.com/token";
    readonly HttpClient client=new(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(12)};
    readonly RSA? signer;
    readonly string? issuer;
    string? access;
    DateTime refresh;
    public string? Project {get;}
    public FirebaseGateway(IConfiguration configuration,ILogger<FirebaseGateway> logger)
    {
        var cfg=configuration.GetSection("Push");
        if(!cfg.GetValue<bool>("Enabled"))return;
        issuer=cfg["ClientEmail"];
        if(string.IsNullOrWhiteSpace(issuer)||string.IsNullOrWhiteSpace(cfg["ProjectId"])||
           string.IsNullOrWhiteSpace(cfg["PrivateKey"])){
            logger.LogWarning("Push disabled: incomplete Firebase configuration");
            return;
        }
        try{
            signer=RSA.Create();
            signer.ImportFromPem(cfg["PrivateKey"]!.Replace("\\n","\n"));
            Project=cfg["ProjectId"];
        }catch(Exception ex) when(ex is ArgumentException or CryptographicException){
            logger.LogWarning("Push disabled: Firebase key could not be loaded");
        }
    }
    static string Encode(byte[] b)=>Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');
    async Task<string> Access(CancellationToken ct)
    {
        if(access!=null && refresh>DateTime.UtcNow)return access;
        long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var header=Encode(JsonSerializer.SerializeToUtf8Bytes(new { alg="RS256",typ="JWT" }));
        var claims=Encode(JsonSerializer.SerializeToUtf8Bytes(new {
            iss=issuer,scope="https://www.googleapis.com/auth/firebase.messaging",aud=TokenUri,iat=now,exp=now+3600
        }));
        string unsigned=header+"."+claims;
        string signature=Encode(signer!.SignData(System.Text.Encoding.ASCII.GetBytes(unsigned),
            HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
        using var data=new FormUrlEncodedContent(new Dictionary<string,string>{
            ["grant_type"]="urn:ietf:params:oauth:grant-type:jwt-bearer",["assertion"]=unsigned+"."+signature});
        using var response=await client.PostAsync(TokenUri,data,ct);
        response.EnsureSuccessStatusCode();
        using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        access=json.RootElement.GetProperty("access_token").GetString()!;
        refresh=DateTime.UtcNow.AddSeconds(json.RootElement.GetProperty("expires_in").GetInt32()-120);
        return access;
    }

    public static object Payload(string token,Guid binding,long message,long delivery)=>new { message=new {
        token,android=new { priority="HIGH",ttl="3600s" },
        data=new { binding=binding.ToString("N"),message=message.ToString(CultureInfo.InvariantCulture),
            delivery=delivery.ToString(CultureInfo.InvariantCulture) }
    }};
    public async Task<PushResult> Send(string token,Guid binding,long message,long delivery,CancellationToken ct)
    {
        if(Project==null)return PushResult.Rejected;
        using var req=new HttpRequestMessage(HttpMethod.Post,
            $"https://fcm.googleapis.com/v1/projects/{Uri.EscapeDataString(Project)}/messages:send");
        req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",await Access(ct));
        req.Content=JsonContent.Create(Payload(token,binding,message,delivery));
        using var response=await client.SendAsync(req,ct);
        if(response.IsSuccessStatusCode)return PushResult.Delivered;
        if(response.StatusCode==HttpStatusCode.Unauthorized){access=null;return PushResult.Retry;}
        if((int)response.StatusCode>=500||response.StatusCode==HttpStatusCode.TooManyRequests)return PushResult.Retry;
        if(response.StatusCode==HttpStatusCode.NotFound){
            using var doc=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            if(doc.RootElement.TryGetProperty("error",out var err)&&err.TryGetProperty("details",out var details)&&
                details.EnumerateArray().Any(d=>d.TryGetProperty("errorCode",out var code)&&code.GetString()=="UNREGISTERED"))
                return PushResult.Unregistered;
        }
        return PushResult.Rejected;
    }
    public void Dispose(){signer?.Dispose();client.Dispose();}
}
