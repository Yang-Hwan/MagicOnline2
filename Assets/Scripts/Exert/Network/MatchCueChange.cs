using System;
using System.Linq;
using System.Threading.Tasks;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Often;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Assets.Scripts.Exert.Network
{
    public static class MatchCueChange
    {
        public static bool Saving {get;private set;}
        public static bool BlocksInput=>Saving || NetworkManager.TryGetExistingNetwork(out var n)&&n is PunNetwork p&&p.CueSelectionBusy;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void Reset(){Saving=false;}
        public static async Task EquipAsync(long product)
        {
            if(Saving)throw new InvalidOperationException("큐대 변경 중입니다.");
            Saving=true;
            try{
                if(NetworkManager.TryGetExistingNetwork(out var net)&&net is PunNetwork pun&&pun.HasLegacyMatch){await pun.SelectMatchCue(product);return;}
                if(PracticeSceneFlow.SelectedMode==PracticeSceneFlow.Mode.Stage || PracticeSceneFlow.Configuration.Execution!=MatchExecutionMode.LocalPractice)
                    throw new InvalidOperationException("이 모드에서는 큐대를 변경할 수 없습니다.");
                string owner=GameApiClient.UserId;var scene=SceneManager.GetActiveScene();
                var physics=UnityEngine.Object.FindAnyObjectByType<Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital.PhysicsMng>();
                var shot=UnityEngine.Object.FindAnyObjectByType<Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital.ShotCtrl>();
                double deadline=Time.realtimeSinceStartupAsDouble+40;
                while((physics&&physics.inMove||shot&&shot.IsShotAnimating)&&scene==SceneManager.GetActiveScene()&&Time.realtimeSinceStartupAsDouble<deadline)await Task.Delay(50);
                if(scene!=SceneManager.GetActiveScene()||owner!=GameApiClient.UserId)throw new InvalidOperationException("경기가 종료되었습니다.");
                if(physics&&physics.inMove||shot&&shot.IsShotAnimating)throw new InvalidOperationException("샷이 끝난 후 다시 시도해 주세요.");
                long selected=product;
                if(product==0){var inventory=await GameApiClient.Request<ShopCatalogData>("/api/me/inventory");selected=inventory.Products.FirstOrDefault(p=>p.Kind=="Cue"&&p.Equipped)?.Id??0;}
                if(selected>0)await GameApiClient.Request<object>("/api/me/equipment","POST",new ShopEquipmentInput{Slot="Cue",ProductId=selected,Equipped=product!=0});
                await MatchEquipmentRuntime.RefreshLocalAsync();
                deadline=Time.realtimeSinceStartupAsDouble+40;
                while((physics&&physics.inMove||shot&&shot.IsShotAnimating)&&scene==SceneManager.GetActiveScene()&&Time.realtimeSinceStartupAsDouble<deadline)await Task.Delay(50);
                if(physics&&physics.inMove||shot&&shot.IsShotAnimating)throw new InvalidOperationException("다음 샷 준비 중 다시 선택해 주세요.");
                if(scene==SceneManager.GetActiveScene()&&owner==GameApiClient.UserId)MatchEquipmentRuntime.ApplyPracticeCue();
            }finally{Saving=false;}
        }
    }
}
