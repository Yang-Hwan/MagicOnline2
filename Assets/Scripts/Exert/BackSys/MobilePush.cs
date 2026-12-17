using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Assets.Scripts.Exert.BackSys
{
    // Consent is local to this server and player. A tap is only a message ID hint.
    // The authenticated message endpoint still decides whether it can be opened.
    internal static class MobilePush
    {
        const string Route="/api/me/push";
        public static bool Enabled {get;private set;}
        public static string Status {get;private set;}="이 기기에서는 푸시 알림을 사용할 수 없습니다.";
        public static bool Available {get;private set;}
#if UNITY_ANDROID && !UNITY_EDITOR
        [Serializable] sealed class Config { public bool Enabled;public string Project; }
        [Serializable] sealed class Device { public string Installation,Binding,Token,Project; }
        const string PermissionName="android.permission.POST_NOTIFICATIONS";
        static string user,binding,registered;
        static int epoch;
        static float next;
        static bool working,ready,pendingRemoval;
        static AndroidJavaClass bridge;
        static string Key=>"push-"+user;
        static AndroidJavaObject Activity()
        {
            using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                return player.GetStatic<AndroidJavaObject>("currentActivity");
        }
        static Task<bool> Ask()
        {
            var source=new TaskCompletionSource<bool>();
            var events=new UnityEngine.Android.PermissionCallbacks();
            events.PermissionGranted+=_=>source.TrySetResult(true);
            events.PermissionDenied+=_=>source.TrySetResult(false);
            UnityEngine.Android.Permission.RequestUserPermission(PermissionName,events);
            return source.Task;
        }
        static bool Same(int version)=>epoch==version&&user==GameApiClient.UserId;
        public static void Logout()
        {
            epoch++;next=0;pendingRemoval=working=ready=Enabled=false;registered=binding=null;
            try{
                if(bridge!=null){using(var activity=Activity())bridge.CallStatic("disable",activity);}
                if(!string.IsNullOrEmpty(user))LoginVault.Save(Key,"");
            }catch(Exception){Debug.LogWarning("알림 기기 설정을 해제할 수 없습니다.");}
            user=null;
        }
        static void Init()
        {
            if(!string.IsNullOrEmpty(user)&&user!=GameApiClient.UserId)Logout();
            if(string.IsNullOrEmpty(GameApiClient.UserId))return;
            user=GameApiClient.UserId;
            try{
                using var activity=Activity();
                using var resources=activity.Call<AndroidJavaObject>("getResources");
                if(resources.Call<int>("getIdentifier","google_app_id","string",Application.identifier)==0){
                    Status="이 빌드에는 Firebase 설정이 없습니다.";Available=false;return;
                }
                bridge??=new AndroidJavaClass("com.starloft.magic.MagicPush");
                Available=true;
                binding=LoginVault.Read(Key);
                pendingRemoval=binding=="remove";
                Enabled=Guid.TryParseExact(binding,"N",out _);
                if(!Enabled){bridge.CallStatic("disable",activity);Status="알림 수신이 꺼져 있습니다.";}
                else Status="기기 알림 설정을 확인하고 있습니다.";
            }catch(Exception){Available=false;Status="알림 설정을 불러오지 못했습니다.";}
        }
        public static void Focus(){next=0;registered=null;}
        public static long Tick(bool canOpen)
        {
            if(user!=GameApiClient.UserId)Init();
            if(!Available||working)return 0;
            if(pendingRemoval && Time.realtimeSinceStartup>=next){_=Change(false,false);return 0;}
            if(!Enabled)return 0;
            if(Time.realtimeSinceStartup>=next)_=Change(true,false);
            if(!canOpen)return 0;
            try{
                using var activity=Activity();
                if(long.TryParse(bridge.CallStatic<string>("consume",activity,binding),out var id))return id;
            }catch(Exception){Status="알림을 열 수 없습니다. 우편함에서 확인하세요.";}
            return 0;
        }
        public static async Task Change(bool enable,bool interactive=true)
        {
            if(working||!Available||string.IsNullOrEmpty(user)||user!=GameApiClient.UserId)return;
            working=true;
            int version=epoch;
            next=Time.realtimeSinceStartup+15;
            try{
                using var activity=Activity();
                if(!enable){
                    Disable(activity);
                    await Remove(version);
                    return;
                }
                if(!ready){
                    var config=await GameApiClient.Request<Config>(Route,timeoutSeconds:6);
                    if(!Same(version))return;
                    if(!config.Enabled||config.Project!=bridge.CallStatic<string>("project",activity)){
                        Status="서버의 푸시 연결을 준비 중입니다.";return;
                    }
                    ready=true;
                }
                using var android=new AndroidJavaClass("android.os.Build$VERSION");
                if(interactive && android.GetStatic<int>("SDK_INT")>=33 &&
                   !UnityEngine.Android.Permission.HasUserAuthorizedPermission(PermissionName)){
                    await Ask();
                    if(!Same(version))return;
                }
                if(!bridge.CallStatic<bool>("permitted",activity)){
                    bool remove=Enabled;
                    Disable(activity);
                    Status="휴대폰 설정에서 매직쿠션 알림을 허용해 주세요.";
                    if(remove)await Remove(version);
                    return;
                }
                if(!Enabled){
                    binding=Guid.NewGuid().ToString("N");
                    LoginVault.Save(Key,binding);
                    pendingRemoval=false;
                    Enabled=true;
                }
                if(string.IsNullOrEmpty(registered))bridge.CallStatic("enable",activity,binding);
                string token=bridge.CallStatic<string>("currentToken");
                if(string.IsNullOrEmpty(token)){
                    Status="기기 등록을 기다리고 있습니다.";next=Time.realtimeSinceStartup+3;return;
                }
                if(token!=registered){
                    var data=new Device{Installation=bridge.CallStatic<string>("installation",activity),
                        Binding=Guid.Parse(binding).ToString(),Token=token,Project=bridge.CallStatic<string>("project",activity)};
                    await GameApiClient.Request<object>(Route,"POST",data,timeoutSeconds:8);
                    if(!Same(version))return;
                    registered=token;
                }
                Status="이 기기에서 알림을 받고 있습니다.";
            }catch(Exception){
                if(Same(version))Status=pendingRemoval?"기기 알림을 껐습니다. 서버 연결 해제를 다시 시도합니다.":"알림 등록을 확인하지 못했습니다. 다시 시도해 주세요.";
            }finally{if(epoch==version)working=false;}
        }
        static async Task Remove(int version)
        {
            await GameApiClient.Request<object>(Route,"DELETE");
            if(!Same(version))return;
            LoginVault.Save(Key,"");
            pendingRemoval=false;
        }
        static void Disable(AndroidJavaObject activity)
        {
            pendingRemoval|=Enabled;
            Enabled=false;registered=binding=null;
            bridge.CallStatic("disable",activity);
            LoginVault.Save(Key,pendingRemoval?"remove":"");
            Status="알림 수신이 꺼져 있습니다.";
        }
#else
        public static void Logout(){}
        public static void Focus(){}
        public static long Tick(bool canOpen)=>0;
        public static Task Change(bool enable,bool interactive=true)=>Task.CompletedTask;
#endif
    }
}
