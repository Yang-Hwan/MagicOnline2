using UnityEngine;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Exert.Network;
using Cysharp.Threading.Tasks;
using Assets.Scripts.Prack.BackSys;
using Assets.Scripts.Exert.Match;
using Assets.Scripts.Often;

namespace Assets.Scripts.Sight.Surface.Come
{
    public class NetworkDuty : MonoBehaviour
    {
        static NetworkDuty active;
        System.Threading.Tasks.TaskCompletionSource<bool> pendingLogin;
        bool allowLoginScene;

        private void Awake()
        {
            // This listener belongs to Come. Keeping it across scene changes lets
            // a later login retain a retired listener instead of the new one.
            active=this;
        }

        internal static NetworkDuty ForLogin()
        {
            if(active && active.isActiveAndEnabled) return active;
            throw new System.InvalidOperationException("LoginListenerUnavailable");
        }

        internal static void ReturnToLogin()
        {
            // Come creates its own network listener on every visit.
            if (active)
            {
                var retiring=active;
                retiring.enabled=false;
                retiring.gameObject.SetActive(false);
                Destroy(retiring.gameObject);
                active=null;
            }
            NetworkManager.EndAccount();
            PoolPlayer.players=null;
            PoolPlayer.playersCount=0;
            BackendGame.Instance.ResetAccount();
            BackendAttendance.Instance.ResetAccount();
            SceneMove.LoadScene(SceneNames.Come);
        }

        private void OnEnable()
        {
            active=this;
            NetworkManager.OnMainPlayerLoaded += NetworkManager_OnMainPlayerLoaded;
        }

        private void OnDisable()
        {
            allowLoginScene=false;pendingLogin?.TrySetCanceled();
            NetworkManager.OnMainPlayerLoaded -= NetworkManager_OnMainPlayerLoaded;
            if(active==this)active=null;
        }


        void NetworkManager_OnMainPlayerLoaded(PlayerProfile player)
        {
            if(!allowLoginScene)return;
            allowLoginScene=false;
            try{
                string str = $"  ... Nick : {UserInfo.userInfo.nickname}, {BackendGame.Instance.UserMainData.ToString()}";
                Debug.Log($"NetworkDuty NetworkManager_OnMainPlayerLoaded OK OK OK OK OK OK NEXT SCENE {str} .. SceneNames.Consist : {SceneNames.Consist}");

                PoolPlayer.OnMainPlayerLoaded(0, UserInfo.DisplayName, BackendGame.Instance.UserMainData.Coin, GameApiClient.UserId, player.image, player.imageURL, player.prize);
                SceneMove.LoadScene(SceneNames.Consist);
                pendingLogin?.TrySetResult(true);
            }catch(System.Exception error){if(pendingLogin!=null)pendingLogin.TrySetException(error);else Debug.LogException(error);}
        }

        public async System.Threading.Tasks.Task NetworkSetupAsync()
        {
            if(pendingLogin!=null)throw new System.InvalidOperationException("LoginAlreadyConnecting");
            var completion=new System.Threading.Tasks.TaskCompletionSource<bool>();pendingLogin=completion;
            bool succeeded=false;
            using(var timeout=new System.Threading.CancellationTokenSource())
            {
                try{
                    NetworkSetup();
                    var elapsed=System.Threading.Tasks.Task.Delay(30000,timeout.Token);
                    if(await System.Threading.Tasks.Task.WhenAny(completion.Task,elapsed)!=completion.Task)
                        throw new System.InvalidOperationException("ProfileSetupTimeout");
                    await completion.Task;succeeded=true;
                }
                finally{
                    timeout.Cancel();pendingLogin=null;
                    if(!succeeded)allowLoginScene=false;
                }
            }
        }

        public void NetworkSetup()
        {
            if(!isActiveAndEnabled || active!=this)
                throw new System.InvalidOperationException("LoginListenerUnavailable");
            allowLoginScene=true;
            UserInfo.LoadUserInfo();
            // Profile was awaited before entering the network flow.

            NetworkManager.ResetAccountProfile();
            NetworkManager.uuid = GameApiClient.UserId;
            NetworkManager.nickName = UserInfo.DisplayName;
            NetworkManager.user_coin = BackendGame.Instance.UserMainData.Coin;
            // The API already provided the profile. A Photon lobby is only needed for multiplayer.
            NetworkManager.initialized = true;
            NetworkManager.LoadMainPlayer().Forget();
        }

    }
}
