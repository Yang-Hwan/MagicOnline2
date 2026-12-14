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
        NetworkState state;
        NetworkEngine subscribedNetwork;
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
            BindNetwork();
            NetworkManager.OnMainPlayerLoaded += NetworkManager_OnMainPlayerLoaded;
        }

        void BindNetwork()
        {
            if(subscribedNetwork)subscribedNetwork.OnNetwork -= NetworkManager_network_OnNetwork;
            subscribedNetwork=NetworkManager.network;
            subscribedNetwork.OnNetwork -= NetworkManager_network_OnNetwork;
            subscribedNetwork.OnNetwork += NetworkManager_network_OnNetwork;
        }

        private void OnDisable()
        {
            allowLoginScene=false;pendingLogin?.TrySetCanceled();
            if (subscribedNetwork) subscribedNetwork.OnNetwork -= NetworkManager_network_OnNetwork;
            subscribedNetwork = null;
            NetworkManager.OnMainPlayerLoaded -= NetworkManager_OnMainPlayerLoaded;
            if(active==this)active=null;
        }




        void NetworkManager_network_OnNetwork(NetworkState state)
        {
            Debug.Log($"NetworkDuty NetworkManager_network_OnNetwork this.state : {this.state}, state : {state}");
            this.state = state;
            switch (this.state)
            {
                case NetworkState.Connected:
                    if(allowLoginScene)NetworkManager.LoadMainPlayer().Forget();
                    break;
                case NetworkState.LostConnection:
                    pendingLogin?.TrySetException(new System.InvalidOperationException("LoginConnectionLost"));
                    break;

            }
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
                        throw new System.InvalidOperationException("LoginConnectionTimeout");
                    await completion.Task;succeeded=true;
                }
                finally{
                    timeout.Cancel();pendingLogin=null;
                    if(!succeeded){allowLoginScene=false;if(NetworkManager.TryGetExistingNetwork(out var network))network.Disconnect();}
                }
            }
        }

        public void NetworkSetup()
        {
            if(!isActiveAndEnabled || active!=this)
                throw new System.InvalidOperationException("LoginListenerUnavailable");
            BindNetwork();
            allowLoginScene=true;
            UserInfo.LoadUserInfo();
            // Profile was awaited before entering the network flow.

            NetworkManager.ResetAccountProfile();
            NetworkManager.uuid = GameApiClient.UserId;
            NetworkManager.nickName = UserInfo.DisplayName;
            NetworkManager.user_coin = BackendGame.Instance.UserMainData.Coin;
            NetworkManager.network.Connect();
            NetworkManager.initialized = true;
            state = NetworkManager.network.state;
            Debug.Log("NetworkSetup userid : " + UserInfo.userInfo.gamerId + ", nick : " + UserInfo.userInfo.nickname +  ", coin  : " + NetworkManager.user_coin + ", state : " + state.ToString());
        }

    }
}
