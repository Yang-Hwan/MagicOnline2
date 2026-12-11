using System;
using System.IO;
using Assets.Scripts.Often;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.TutorialInfo.Scripts.TableSet06.Sight.Vital
{
    public partial class PhysicsMng
    {
        Button replayDelete;
        GameObject replayDeleteDialog;
        TMP_Text replayDeletePrompt;
        int replayDeleteSlot=-1;
        string replayDeleteDirectory;
        bool HasReplaySlotData(int slot)=>slot>=0&&slot<ActiveReplaySlotCount&&(File.Exists(ReplaySlotPath(slot))||File.Exists(ReplayTitlePath(slot)));
        void UpdateReplayDeleteControl()
        {
            if(!replayDelete)replayDelete=ReplayButton("Replay Delete Slot","기록 삭제",0,ShowReplayDeleteDialog);
            replayDelete.gameObject.SetActive(IsReplayBrowser);
            if(!IsReplayBrowser)return;
            var parent=matchReplayList?matchReplayList:replayPanel;
            float deleteX=IsMatchReplayBrowser ? 270 : parent.rect.width*.5f-35-62;
            SizeReplayControl(replayDelete,parent,new Vector2(deleteX,-80),new Vector2(124,36));
            ReplayChrome.Apply(replayDelete.gameObject);
            replayDelete.interactable=ReplaySlotReady&&HasReplaySlotData(selectedReplaySlot);
        }
        void CloseReplayDeleteDialog(){if(replayDeleteDialog)replayDeleteDialog.SetActive(false);replayDeleteSlot=-1;replayDeleteDirectory=null;}
        void ShowReplayDeleteDialog()
        {
            if(!ReplaySlotReady||!HasReplaySlotData(selectedReplaySlot))return;
            CommitReplayTitle();
            replayDeleteSlot=selectedReplaySlot;replayDeleteDirectory=ReplaySlotDirectory;
            if(!replayDeleteDialog){
                replayDeleteDialog=new GameObject("Replay Delete Confirmation",typeof(RectTransform),typeof(Image));
                var rect=(RectTransform)replayDeleteDialog.transform;rect.SetParent(matchReplayList?matchReplayList:replayPanel,false);
                rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
                replayDeleteDialog.GetComponent<Image>().color=new Color(.025f,.07f,.085f,.99f);
                ModalBackdrop.Create(rect,CloseReplayDeleteDialog);
                replayDeletePrompt=CreateReplayTitleText(rect,"Delete Prompt");
                replayDeletePrompt.rectTransform.anchorMin=replayDeletePrompt.rectTransform.anchorMax=new Vector2(.5f,.5f);
                replayDeletePrompt.rectTransform.sizeDelta=new Vector2(610,90);replayDeletePrompt.rectTransform.anchoredPosition=new Vector2(0,35);
                replayDeletePrompt.alignment=TextAlignmentOptions.Center;
                var cancel=ReplayButton("Replay Delete Cancel","취소",0,CloseReplayDeleteDialog);
                var confirm=ReplayButton("Replay Delete Confirm","삭제",0,ConfirmReplaySlotDeletion);
                SizeReplayControl(cancel,rect,new Vector2(-85,-60),new Vector2(140,38));
                SizeReplayControl(confirm,rect,new Vector2(85,-60),new Vector2(140,38));
                ReplayChrome.Apply(cancel.gameObject);ReplayChrome.Apply(confirm.gameObject,ReplayChromeGraphic.Finish.Amber);
            }
            replayDeleteDialog.SetActive(true);replayDeleteDialog.transform.SetAsLastSibling();
            string title=GetReplaySlotTitle(selectedReplaySlot);
            replayDeletePrompt.text=$"{selectedReplaySlot+1:00}번 기록을 삭제할까요?\n"+(string.IsNullOrEmpty(title)?"기록과 제목이 함께 삭제됩니다.":title+"\n기록과 제목이 함께 삭제됩니다.");
        }
        void ConfirmReplaySlotDeletion()
        {
            int slot=replayDeleteSlot;
            if(!ReplaySlotReady||slot!=selectedReplaySlot||replayDeleteDirectory!=ReplaySlotDirectory||!HasReplaySlotData(slot)){CloseReplayDeleteDialog();return;}
            try{
                StopReplayView();
                if(ReplaySlotDeletion.Delete(ReplaySlotDirectory,slot,ActiveReplaySlotCount)==null){CloseReplayDeleteDialog();return;}
                // Clear title ownership before the input's next end-edit callback can save it again.
                selectedReplaySlot=-1;replayTitleSlot=-1;replayTitleSaved="";
                if(replayTitle)replayTitle.SetTextWithoutNotify("");
                if(replayLoadMode){replayFrames.Clear();replayStroke=default;replayCueEquipment=null;replayPresentation=null;parsedPresentation=null;ReplayFrameIndex=0;replayPlaying=false;}
                CloseReplayDeleteDialog();RefreshReplaySlots();UpdateReplayTitle();UpdateReplayDeleteControl();
                replaySlotMessage=$"{slot+1:00}번 기록과 제목을 삭제했습니다";
            }catch(Exception e) when(e is IOException||e is UnauthorizedAccessException){
                replayDeletePrompt.text="삭제하지 못했습니다. 파일 사용 여부와 저장 권한을 확인해 주세요.";Debug.LogException(e);
            }
        }
    }
}
