using System;
using System.Threading.Tasks;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Prack.BackSys.GameData;
using Assets.Scripts.Sight.Surface.Pavilion;
using Photon.Pun;
using UnityEngine;

namespace Assets.Scripts.Exert.Network
{
    public partial class PunNetwork
    {
        string cueRequest,peerCueRequest;
        bool cueCommitted,peerCueCommitted,peerCueFetching;
        string cueGateMatch;
        double cueGateUntil;
        TaskCompletionSource<int> cueReady, cueApplied;
        public bool CueSelectionBusy => HasLegacyMatch&&!historyEnded && cueGateMatch==LegacyMatchId &&
            ((cueRequest!=null||peerCueRequest!=null)&&Time.realtimeSinceStartupAsDouble<cueGateUntil || cueCommitted || peerCueCommitted);
        bool CuePeer(PhotonMessageInfo info)=>historyOffer!=null && info.Sender!=null &&
            info.Sender.ActorNumber==(LegacyLocalSeat==0?historyOffer.actor1:historyOffer.actor0);
        bool CueMatch(string id)=>HasLegacyMatch&&!historyEnded&&LegacyMatchId==id&&PhotonNetwork.InRoom;
        bool ShotBusy=>PnlMatch.Instance && PnlMatch.Instance.LegacyShotBusy;
        // Changes are installed only after both clients reach an idle boundary. The cue must
        // already be active during the wind-up, before BeginLegacyShot increments the serial.
        public MatchEquipmentProfile CueProfile(int seat)=>MatchEquipment.ForShot(seat,int.MaxValue);
        public async Task SelectMatchCue(long product)
        {
            if(CueSelectionBusy)throw new InvalidOperationException("큐대 변경을 처리 중입니다. 잠시 후 다시 시도해 주세요.");
            string id=LegacyMatchId,request=Guid.NewGuid().ToString("N");
            if(cueGateMatch!=id){peerCueRequest=null;peerCueCommitted=false;}
            cueGateMatch=id;cueRequest=request;cueCommitted=false;cueGateUntil=Time.realtimeSinceStartupAsDouble+45;
            cueReady=new TaskCompletionSource<int>();cueApplied=new TaskCompletionSource<int>();
            try{
                if(!CueMatch(id)||opponentPlayer==null)throw new InvalidOperationException("진행 중인 경기에서 변경할 수 있습니다.");
                view.RPC(nameof(CuePrepareRPC),opponentPlayer,id,request);
                int peerSerial=await WaitCueReply(cueReady.Task,35000,id);
                while(ShotBusy && CueMatch(id) && Time.realtimeSinceStartupAsDouble<cueGateUntil-5)await Task.Delay(50);
                if(!CueMatch(id)||ShotBusy||peerSerial!=legacyShotSerial)throw new InvalidOperationException("샷이 전환되었습니다. 다시 시도해 주세요.");
                cueGateUntil=Time.realtimeSinceStartupAsDouble+45;
                int first=legacyShotSerial+1;
                MatchEquipmentSnapshot snapshot;
                try{snapshot=await GameApiClient.Request<MatchEquipmentSnapshot>("/api/matches/"+id+"/equipment/cue","POST",new CueSelectionInput{ProductId=product,FirstShot=first});}
                catch{
                    // A lost HTTP response may still have committed. Reconcile before releasing input.
                    snapshot=await GameApiClient.Request<MatchEquipmentSnapshot>("/api/matches/"+id+"/equipment");
                    if(!Array.Exists(snapshot.CueSelections??Array.Empty<MatchCueSelection>(),s=>s.Seat==LegacyLocalSeat&&s.FirstShot==first&&s.Profile.CueId==product))throw;
                }
                if(!CueMatch(id))return;
                cueCommitted=true;
                MatchEquipment=snapshot;
                while(CueMatch(id)&&!cueApplied.Task.IsCompleted){
                    view.RPC(nameof(CueApplyRPC),opponentPlayer,id,request,first,product);
                    await Task.WhenAny(cueApplied.Task,Task.Delay(2500));
                }
            }finally{
                if(CueMatch(id)&&opponentPlayer!=null)view.RPC(nameof(CueReleaseRPC),opponentPlayer,id,request);
                if(cueRequest==request){cueRequest=null;cueCommitted=false;}
            }
        }
        [Serializable] sealed class CueSelectionInput {public long ProductId;public int FirstShot;}
        async Task<int> WaitCueReply(Task<int> task,int timeout,string id)
        {
            double until=Time.realtimeSinceStartupAsDouble+timeout/1000.0;
            while(!task.IsCompleted&&CueMatch(id)&&Time.realtimeSinceStartupAsDouble<until)await Task.WhenAny(task,Task.Delay(100));
            if(!task.IsCompleted)throw new InvalidOperationException("상대방 연결을 확인한 뒤 다시 시도해 주세요.");
            int value=await task;if(value<0)throw new InvalidOperationException("상대방이 큐대를 변경 중입니다. 다시 시도해 주세요.");return value;
        }
        [PunRPC] async void CuePrepareRPC(string id,string request,PhotonMessageInfo info)
        {
            if(!CueMatch(id)||!CuePeer(info))return;
            if(CueSelectionBusy){view.RPC(nameof(CueReadyRPC),info.Sender,id,request,-1);return;}
            if(cueGateMatch!=id){cueRequest=null;cueCommitted=false;}
            cueGateMatch=id;peerCueRequest=request;peerCueCommitted=false;cueGateUntil=Time.realtimeSinceStartupAsDouble+45;
            while(ShotBusy&&CueMatch(id)&&peerCueRequest==request&&Time.realtimeSinceStartupAsDouble<cueGateUntil-10)await Task.Delay(50);
            if(CueMatch(id)&&peerCueRequest==request){cueGateUntil=Time.realtimeSinceStartupAsDouble+45;view.RPC(nameof(CueReadyRPC),info.Sender,id,request,ShotBusy?-1:legacyShotSerial);}
        }
        [PunRPC] void CueReadyRPC(string id,string request,int serial,PhotonMessageInfo info)
        {if(CueMatch(id)&&CuePeer(info)&&cueRequest==request)cueReady?.TrySetResult(serial);}
        [PunRPC] async void CueApplyRPC(string id,string request,int first,long product,PhotonMessageInfo info)
        {
            if(!CueMatch(id)||!CuePeer(info)||peerCueRequest!=request)return;
            if(peerCueFetching)return;
            peerCueFetching=true;
            peerCueCommitted=true;
            try{
                // Never trust cue stats supplied by an RPC: independently fetch the server profile.
                var snapshot=await GameApiClient.Request<MatchEquipmentSnapshot>("/api/matches/"+id+"/equipment");
                if(!CueMatch(id)||peerCueRequest!=request)return;
                if(snapshot.ForShot(1-LegacyLocalSeat,first).CueId!=product)throw new InvalidOperationException("Cue snapshot mismatch");
                MatchEquipment=snapshot;
                view.RPC(nameof(CueAppliedRPC),info.Sender,id,request,first);
            }catch(Exception e){Debug.LogWarning("Cue synchronization will retry: "+e.Message);}
            finally{peerCueFetching=false;}
        }
        [PunRPC] void CueAppliedRPC(string id,string request,int first,PhotonMessageInfo info)
        {if(CueMatch(id)&&CuePeer(info)&&cueRequest==request)cueApplied?.TrySetResult(first);}
        [PunRPC] void CueReleaseRPC(string id,string request,PhotonMessageInfo info)
        {if(CueMatch(id)&&CuePeer(info)&&peerCueRequest==request){peerCueRequest=null;peerCueCommitted=false;}}
    }
}
