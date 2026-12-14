using System.Net;
using System.Net.Sockets;
using Assets.Scripts.Exert.BackSys;

int checks=0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
using var http=new HttpClient { Timeout=TimeSpan.FromSeconds(6) };
using(var session=new SocialAuthSession()){
    Check(SocialAuthProtocol.IsReturnUrl(session.ReturnUrl)&&new Uri(session.ReturnUrl).Host=="127.0.0.1","Editor listener is loopback-only");
    Check(session.Challenge==SocialAuthProtocol.Challenge(session.Verifier),"App challenge binds its secret");
    var code=SocialAuthProtocol.Secret();
    var wrong=await http.GetAsync(session.ReturnUrl+"?state="+SocialAuthProtocol.Secret()+"&code="+code);
    Check(wrong.StatusCode==HttpStatusCode.BadRequest&&!session.Completion.IsCompleted,"Wrong-state request cannot complete app session");
    var malformed=await http.GetAsync(session.ReturnUrl+"?state="+session.State+"&code="+code+"&code="+code);
    Check(malformed.StatusCode==HttpStatusCode.BadRequest&&!session.Completion.IsCompleted,"Duplicate callback parameters cannot complete app session");
    var valid=await http.GetAsync(session.ReturnUrl+"?state="+session.State+"&code="+code);
    Check(valid.IsSuccessStatusCode&&await session.Completion.WaitAsync(TimeSpan.FromSeconds(3))==code,"Browser completes the app automatically without user-entered code");
    string html=await valid.Content.ReadAsStringAsync();
    Check(!html.Contains(code)&&!html.Contains(session.Verifier)&&valid.Headers.CacheControl?.NoStore==true,"Loopback page contains no app secrets");
    Check(html.Contains("window.close()")&&html.Contains("자동으로 닫히지 않으면"),"Callback attempts automatic close with a manual fallback");
    string policy=string.Join("",valid.Headers.GetValues("Content-Security-Policy"));
    string nonce=html.Split("nonce=\"")[1].Split('"')[0];
    Check(policy.Contains("'nonce-"+nonce+"'")&&!policy.Contains("unsafe-inline"),"Automatic close script is allowed only by its response nonce");
}
using(var session=new SocialAuthSession()){
    await http.GetAsync(session.ReturnUrl+"?state="+session.State+"&error=SocialCancelled");
    try{await session.Completion;Check(false,"Cancellation must return an error");}
    catch(InvalidOperationException ex){Check(ex.Message=="SocialCancelled","Browser cancellation is distinguished from network failure");}
}
var disposed=new SocialAuthSession();string disposedUrl=disposed.ReturnUrl;
disposed.Dispose();disposed.Dispose();
Check(disposed.Completion.IsCanceled,"Closing popup cancels pending app session");
try{await http.GetAsync(disposedUrl+"?state="+disposed.State+"&code="+SocialAuthProtocol.Secret());Check(false,"Disposed listener must close");}
catch(HttpRequestException){Check(true,"Closing popup releases callback listener");}
using(var first=new SocialAuthSession())using(var second=new SocialAuthSession()){
    Check(first.ReturnUrl!=second.ReturnUrl&&first.State!=second.State&&first.Verifier!=second.Verifier,"Retries isolate callback ports and app secrets");
    var cross=await http.GetAsync(second.ReturnUrl+"?state="+first.State+"&code="+SocialAuthProtocol.Secret());
    Check(cross.StatusCode==HttpStatusCode.BadRequest&&!first.Completion.IsCompleted&&!second.Completion.IsCompleted,"Callbacks cannot cross app attempts");
}
Console.WriteLine($"PASS: {checks} automatic browser-to-app callback checks.");

namespace UnityEngine {
    public static class Application {
        public static event Action<string> deepLinkActivated;
        public static void ReceiveDeepLink(string url)=>deepLinkActivated?.Invoke(url);
    }
}
