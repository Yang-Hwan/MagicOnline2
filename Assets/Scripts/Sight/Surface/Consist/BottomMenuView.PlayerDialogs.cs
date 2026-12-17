using System;
using System.Linq;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Prack.BackSys;
using Assets.Scripts.Often;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        long playerCueDialogId;
        void ClosePlayerDialog(){playerCueDialogId=0;if(playerDialog){playerDialog.gameObject.SetActive(false);Dispose(playerDialog.gameObject);playerDialog=null;}}
        RectTransform PlayerDialog(string title,float width,float height)
        {
            ClosePlayerDialog();
            playerDialog=Node("PlayerDialog",playerPage,0,0,Width,Height);
            var shade=Box("Shade",playerDialog,0,0,Width,Height,new Color(0,0,0,.85f));
            var card=Node("PlayerDialogCard",playerDialog,(Width-width)/2,(Height-height)/2,width,height);
            PlayerPanel("DialogFrame",card,0,0,width,height);
            ModalBackdrop.Attach(shade,card,ClosePlayerDialog);shade.color=new Color(0,0,0,.85f);
            Text("DialogTitle",card,title,40,32,width-80,70,41,Color.white);
            Box("TitleRule",card,40,118,width-80,2,PlayerCyan);
            return card;
        }
        void OpenPlayerNickname()
        {
            if(!playerPage || playerSaving)return;
            var card=PlayerDialog("닉네임 변경",930,550);
            string current=playerInformation?.Nickname??UserInfo.DisplayName??"";
            var details=Node("NicknameDetails",card,0,0,930,550);
            Text("CurrentNicknameLabel",details,"현재 닉네임",70,196,230,48,27,PlayerInk,TextAlignmentOptions.MidlineLeft);
            Text("CurrentNickname",details,current,316,196,540,48,29,PlayerInk,TextAlignmentOptions.MidlineLeft,true);
            var label=Text("NewNicknameLabel",card,"새 닉네임",70,270,230,55,27,PlayerInk,TextAlignmentOptions.MidlineLeft);
            var field=Node("NicknameInput",card,309,270,545,58);
            AttendancePaper("InputFace",field,0,0,545,58,PlayerNavy,PlayerCyan,12,2);
            var target=field.gameObject.AddComponent<Image>();target.color=Color.clear;
            var input=field.gameObject.AddComponent<TMP_InputField>();input.targetGraphic=target;
            var viewport=Node("TextViewport",field,14,4,515,50);viewport.gameObject.AddComponent<RectMask2D>();
            var value=(TextMeshProUGUI)Text("Value",viewport,current,0,0,515,50,30,PlayerInk,TextAlignmentOptions.MidlineLeft);
            input.textViewport=viewport;input.textComponent=value;input.fontAsset=font;
            input.characterLimit=24;input.lineType=TMP_InputField.LineType.SingleLine;input.richText=false;input.text=current;
            input.caretColor=PlayerCyan;input.customCaretColor=true;input.selectionColor=new Color(.3f,.6f,.4f,.3f);
            Text("NicknameHint",details,"1~24자까지 입력할 수 있어요.",309,336,545,34,22,PlayerInk,TextAlignmentOptions.MidlineLeft);
            var status=Text("NicknameStatus",details,"",70,378,790,38,20,PlayerInk,TextAlignmentOptions.Center,true);
            PlayerButton("SaveNickname",details,"변경하기",264,433,405,57,()=>SavePlayerNickname(input,status));

            TMP_Text counter=null;
            MobileKeyboardLayout.Attach(input,compact=>{
                float height=compact?260:550;
                card.sizeDelta=new Vector2(930,height);
                ((RectTransform)card.Find("DialogFrame")).sizeDelta=card.sizeDelta;
                ((RectTransform)card.Find("DialogFrameSolid")).sizeDelta=card.sizeDelta-Vector2.one*12;
                details.gameObject.SetActive(!compact);
                label.rectTransform.anchoredPosition=compact?new Vector2(56,-158):new Vector2(70,-270);
                field.anchoredPosition=compact?new Vector2(211,-158):new Vector2(309,-270);
                if(compact && !counter)
                {
                    counter=Text("NicknameCount",card,"",764,158,120,58,24,PlayerCyan,TextAlignmentOptions.MidlineRight);
                    input.onValueChanged.AddListener(text=>counter.text=$"{text.Length}/{input.characterLimit}");
                }
                if(counter)
                {
                    counter.gameObject.SetActive(compact);
                    if(compact)counter.text=$"{input.text.Length}/{input.characterLimit}";
                }
            });
        }
        async void SavePlayerNickname(TMP_InputField input,TMP_Text status)
        {
            if(playerSaving || !input)return;
            string name=input.text.Trim();
            if(string.IsNullOrWhiteSpace(name) || name.Length>24 || name.Any(char.IsControl)){status.text="닉네임을 1~24자로 입력해 주세요.";return;}
            if(!Application.isPlaying || string.IsNullOrEmpty(playerOwner)){status.text="로그인 후 변경할 수 있습니다.";return;}
            string owner=playerOwner;int request=playerRequest;var dialog=playerDialog;
            playerSaving=true;input.interactable=false;status.text="변경 중…";
            try {
                await GameApiClient.Request<UserMainData>("/api/me/profile","PATCH",new ProfileEdit{NickName=name,AvatarIdx=Mathf.Clamp(BackendGame.Instance.UserMainData.AvatarIdx,1,100)});
                if(owner!=GameApiClient.UserId)return;
                await BackendGame.Instance.LoadAsync();
                var updated=await GameApiClient.Request<Assets.Scripts.Prack.BackSys.GameData.MatchPlayerInfo>("/api/me/player-information");
                if(!PlayerCurrent(request))return;
                playerInformation=updated;RefreshUser();DrawPlayerHeader();
                if(playerDialog==dialog)ClosePlayerDialog();
                playerStatus.text="닉네임을 변경했습니다.";
            } catch(Exception){if(PlayerCurrent(request) && status)status.text="저장 결과를 확인하지 못했습니다. 새로고침 후 다시 확인해 주세요.";}
            finally{playerSaving=false;if(input)input.interactable=true;if(this && playerPage && playerOwner==owner && request!=playerRequest)ReloadPlayerPage();}
        }
        void OpenPlayerCharacters()
        {
            if(!playerPage || playerSaving)return;
            playerCharacterPage=0;
            playerCharacterId=playerItems.FirstOrDefault(p=>p.Kind=="Character" && p.Equipped)?.Id??0;
            DrawPlayerCharacters();
        }
        void DrawPlayerCharacters()
        {
            var owned=PlayerOwned("Character");
            var basic=new ShopProductData{Id=0,Kind="Character",Name="기본 아바타",Owned=true,Equipped=!owned.Any(p=>p.Equipped),Emotions=Array.Empty<ShopEmotionData>()};
            var items=new[]{basic}.Concat(owned).ToArray();
            var selected=items.FirstOrDefault(p=>p.Id==playerCharacterId)??items[0];
            int pages=(items.Length+5)/6;playerCharacterPage=Mathf.Clamp(playerCharacterPage,0,pages-1);
            var card=PlayerDialog("아바타 변경",1230,710);
            Text("OwnedCharacters",card,$"보유 아바타 {owned.Length}개 · 기본 아바타 포함",52,152,580,35,23,PlayerInk,TextAlignmentOptions.MidlineLeft,true);
            for(int i=0;i<6 && playerCharacterPage*6+i<items.Length;i++){
                var item=items[playerCharacterPage*6+i];float x=65+i%3*170,y=201+i/3*184;
                AttendancePaper("CharacterSelection",card,x-9,y-9,146,172,PlayerNavy,item.Id==selected.Id?Yellow:PlayerCyan,14,2);
                PlayerPortrait("Character"+item.Id,card,item,x,y,128);
                Text("CharacterName",card,item.Equipped?"장착 중":item.Name,x-5,y+132,140,30,20,PlayerInk,TextAlignmentOptions.Center,true);
                Hit("SelectCharacter"+item.Id,card,x-10,y-10,150,172,()=>{playerCharacterId=item.Id;DrawPlayerCharacters();});
            }
            if(pages>1){PlayerButton("PreviousCharacters",card,"‹",60,634,100,36,()=>{playerCharacterPage--;DrawPlayerCharacters();},false).interactable=playerCharacterPage>0;Text("CharacterPage",card,$"{playerCharacterPage+1} / {pages}",190,634,150,36,21,PlayerInk);PlayerButton("NextCharacters",card,"›",400,634,100,36,()=>{playerCharacterPage++;DrawPlayerCharacters();},false).interactable=playerCharacterPage+1<pages;}
            PlayerPortrait("CharacterPreview",card,selected,790,178,205);
            Text("SelectedCharacterName",card,selected.Name,664,400,475,44,32,PlayerInk,TextAlignmentOptions.Center,true);
            string[] expressions={"기본","환희","좌절"};
            for(int i=0;i<3;i++){
                string emotion=expressions[i];float x=700+i*130;
                PlayerPortrait("Emotion"+i,card,selected,x,465,88,emotion);
                Text("EmotionLabel",card,emotion,x,558,88,29,21,PlayerInk);
            }
            PlayerButton("EquipCharacter",card,selected.Equipped?"장착 중":"장착하기",707,621,370,43,()=>SetPlayerEquipment(selected,true),!selected.Equipped).interactable=!selected.Equipped && !playerSaving;
        }
        static readonly int[] CueRowOrder={0,4,2,3};
        static readonly string[] CueRowNames={"파워","조준","스핀","시간"};
        static int[] CueLevels(ShopProductData cue)=>Assets.Scripts.Prack.BackSys.GameData.CueAbilitySettings.WithGuide(cue.CueAbility?.LevelsFromSteps(cue.CueSteps+cue.CuePending/Math.Max(1,cue.CueAbility.Reach)));
        static int CueDisplayLevel(ShopProductData cue,int index,int level)=>cue.CueAbility==null?level:index==4&&!cue.CueAbility.HasGuide()?100:cue.CueAbility.Percent(level);
        static float CueFraction(ShopProductData cue,int index,int level)
        {
            var a=cue.CueAbility;if(a==null)return 0;
            return Mathf.Clamp01(CueDisplayLevel(cue,index,level)/100f);
        }
        static string CueCurrentMaximum(ShopProductData cue,int index,int level)=>cue.CueAbility==null?"— / —":CueDisplayLevel(cue,index,level)+" / "+CueDisplayLevel(cue,index,Assets.Scripts.Prack.BackSys.GameData.CueAbilitySettings.WithGuide(cue.CueAbility.Maximum)[index]);
        static bool CueMaxed(ShopProductData cue,int index)=>cue.CueAbility!=null&&CueLevels(cue)[index]>=Assets.Scripts.Prack.BackSys.GameData.CueAbilitySettings.WithGuide(cue.CueAbility.Maximum)[index];
        const float CueProgressWidth=650, CueProgressHeight=24, CueAbilityBarWidth=350, CueAbilityBarHeight=18;
        void OpenPlayerCue(ShopProductData cue)
        {
            ClosePlayerDialog();playerCueDialogId=cue.Id;
            playerDialog=Node("PlayerDialog",playerPage,0,0,Width,Height);
            var shade=Box("Shade",playerDialog,0,0,Width,Height,new Color(0,0,0,.9f));
            var card=Node("CueDetailCard",playerDialog,(Width-1300)/2,(Height-840)/2,1300,840);
            PlayerCuePlate("Face",card,0,0,1300,840);
            PlayerCueGrade(card,CueShopPresentation.Grade(cue),530,17,86,"GradeLetter");
            Text("CueTitle",card,cue.Name,630,20,360,64,43,CueIvory,TextAlignmentOptions.MidlineLeft,true);
            var levels=CueLevels(cue);var ability=cue.CueAbility;
            ModalBackdrop.Attach(shade,card,ClosePlayerDialog);shade.color=new Color(0,0,0,.85f);
            Box("ShowcaseDivider",card,24,118,1252,1,new Color(.76f,.66f,.36f,.45f));
            PlayerCueArt(card,cue,90,108,1120,178);
            CueButton("EquipCue",card,cue.Equipped?"장착해제":"장착하기",1010,30,240,58,()=>SetPlayerEquipment(cue,!cue.Equipped),true,!playerSaving);
            var growth=Node("GrowthPanel",card,0,0,1300,840);
            PlayerPanel("GrowthFrame",growth,20,290,1260,530);
            CueChrome("GrowthTitleTab",growth,40,295,250,43,CueLockerGraphic.Finish.Blue);
            var growthHeading=Text("GrowthTitle",growth,"큐대 성장",40,295,250,43,29,PlayerInk,TextAlignmentOptions.Center,true);
            growthHeading.textWrappingMode=TextWrappingModes.NoWrap;growthHeading.overflowMode=TextOverflowModes.Overflow;
            long reach=Math.Max(1,ability?.Reach??1),progress=Math.Max(0,cue.CuePending)%reach;
            bool growthComplete=ability!=null&&CueRowOrder.All(i=>CueMaxed(cue,i));
            string progressText=ability==null?"진도 정보 없음":growthComplete?"진도 완료 · MAX":$"진도 {progress:N0} / {reach:N0}";
            Text("CueRoundProgress",growth,progressText,316,295,265,43,29,CueIvory,TextAlignmentOptions.MidlineLeft,true);
            CueChrome("CueRoundTrack",growth,590,304,656,30,CueLockerGraphic.Finish.Inset);
            float progressRatio=growthComplete?1:ability==null?0:(float)progress/reach;
            CueChrome("CueRoundFill",growth,593,307,CueProgressWidth*progressRatio,CueProgressHeight,CueLockerGraphic.Finish.Gold);
            CueChrome("GrowthTableHeader",growth,40,352,1220,44,CueLockerGraphic.Finish.Blue);
            Text("AbilityHeading",growth,"능력치",55,352,180,44,25,PlayerInk);
            Text("MaximumHeading",growth,"현재 / 최대",640,352,180,44,25,PlayerInk);
            Text("PointsHeading",growth,"성장 포인트",860,352,200,44,25,PlayerInk);
            var bowls=cue.CueBowls;
            for(int row=0;row<CueRowOrder.Length;row++){
                int index=CueRowOrder[row];float y=402+row*68;bool maxed=CueMaxed(cue,index);
                AttendancePaper("StatRow"+index,growth,40,y,1220,62,maxed?new Color(.04f,.08f,.14f,.7f):new Color(.02f,.10f,.18f,.85f),Color.clear,12,0);
                Box("StatDivider"+index,growth,52,y+64,1196,1,new Color(.72f,.65f,.32f,.24f));
                PlayerCueIcon("AbilityIcon"+index,growth,row+1,63,y+8,43);
                Text("StatLevel"+index,growth,CueRowNames[row],120,y+10,125,42,29,maxed?CueQuiet:CueIvory,TextAlignmentOptions.MidlineLeft);
                CueChrome("Track"+index,growth,267,y+17,356,26,CueLockerGraphic.Finish.Inset);
                if(ability!=null)CueChrome("MaximumRange"+index,growth,270,y+21,CueAbilityBarWidth*CueFraction(cue,index,Assets.Scripts.Prack.BackSys.GameData.CueAbilitySettings.WithGuide(ability.Maximum)[index]),CueAbilityBarHeight,CueLockerGraphic.Finish.Muted);
                float fraction=CueFraction(cue,index,levels[index]);
                var fill=CueChrome("Fill"+index,growth,270,y+21,CueAbilityBarWidth*fraction,CueAbilityBarHeight,CueLockerGraphic.Finish.Fill);
                if(!maxed&&ability!=null&&bowls!=null&&bowls.Ready(index)){
                    var next=Assets.Scripts.Prack.BackSys.GameData.CueAbilitySettings.WithGuide(ability.LevelsFromSteps(cue.CueSteps+(cue.CuePending+1)/Math.Max(1,ability.Reach)));
                    float gain=CueFraction(cue,index,next[index])-fraction;
                    if(gain>0)fill.GetComponent<CueLockerGraphic>().previewEndWidth=CueAbilityBarWidth*(fraction+gain);
                }
                var number=Text("StatCurrent"+index,growth,CueCurrentMaximum(cue,index,levels[index]),640,y+10,180,42,28,CueIvory,TextAlignmentOptions.Center,true);
                number.textWrappingMode=TextWrappingModes.NoWrap;
                bool done=maxed||(bowls!=null&&bowls.Drunk[index]);bool ready=!maxed&&bowls!=null&&bowls.Ready(index)&&!bowls.Auto;
                string value=maxed?"—":bowls==null?"—":$"{bowls.Filled[index]} / {bowls.Maximum[index]}";
                Text("BowlValue"+index,growth,value,860,y+10,200,40,28,CueIvory);
                CueButton("DrinkBowl"+index,growth,done?"완료":"성장",1080,y+7,176,47,()=>ChangeCueBowl(cue,index),true,ready&&!playerSaving);
            }
            if(bowls!=null&&bowls.Auto)Text("AutoPolicy",growth,"자동 성장 적용 중",55,680,755,31,20,CueQuiet,TextAlignmentOptions.MidlineLeft);
            CueButton("GrowAll",growth,playerSaving?"처리 중…":"모두성장",450,730,400,70,()=>ChangeCueBowl(cue,-1),true,!playerSaving&&CueCanGrow(cue));
        }
        [Serializable] sealed class BowlActionInput {public long CueId,Cycle;public string Operation;public int Index;}
        async void ChangeCueBowl(ShopProductData cue,int index)
        {
            if(playerSaving||!Application.isPlaying||string.IsNullOrEmpty(playerOwner)||cue.CueBowls==null||!playerDialog)return;
            var owner=playerOwner;int request=playerRequest;var dialog=playerDialog;playerSaving=true;
            var before=cue;long cueId=cue.Id;
            var indices=index<0?CueRowOrder.Where(i=>!CueMaxed(cue,i)&&cue.CueBowls.Ready(i)).ToArray():new[]{index};
            try {
                await GameApiClient.Request<Assets.Scripts.Prack.BackSys.GameData.CueBowlState>("/api/me/cue-bowls/drink","POST",new BowlActionInput{CueId=cueId,Cycle=cue.CueBowls.Cycle,Operation=Guid.NewGuid().ToString("D"),Index=index});
                var inventory=await GameApiClient.Request<ShopCatalogData>("/api/me/inventory");
                if(!PlayerCurrent(request)||playerOwner!=owner)return;
                playerItems=inventory.Products;cue=playerItems.FirstOrDefault(p=>p.Id==cueId);if(cue==null)return;
                DrawPlayerLocker();
                if(playerDialog==dialog){
                    OpenPlayerCue(cue);dialog=playerDialog;
                    await AnimateCueGrowthSequence(before,cue,indices,dialog);
                    await AnimateCueRoundProgress(before,cue,dialog);
                    if(dialog&&playerDialog==dialog&&CueLevelUpMotion.ShouldShow(before.CueSteps,cue.CueSteps,CueLevels(before),CueLevels(cue))){
                        var card=dialog.Find("CueDetailCard");
                        var celebration=CueLevelUpMotion.Play(dialog);
                        while(celebration&&dialog&&playerDialog==dialog&&!celebration.Finished)await System.Threading.Tasks.Task.Yield();
                        if(celebration)Dispose(celebration.gameObject);
                    }
                }else if(playerDialog&&playerCueDialogId==cueId){OpenPlayerCue(cue);dialog=playerDialog;}
                if(PlayerCurrent(request)){playerStatus.text="성장 처리를 완료했습니다.";playerSaving=false;if(playerDialog&&playerCueDialogId>0){var shown=playerItems.FirstOrDefault(p=>p.Id==playerCueDialogId);if(shown!=null)OpenPlayerCue(shown);}}
            }catch(Exception){if(PlayerCurrent(request)){playerStatus.text="성장 결과를 확인하지 못했습니다. 새로고침 후 확인해 주세요.";if(playerDialog==dialog)ClosePlayerDialog();}}
            finally{playerSaving=false;}
        }
        async System.Threading.Tasks.Task AnimateCueGrowthSequence(ShopProductData before,ShopProductData after,int[] indices,RectTransform dialog)
        {
            if(!dialog)return;var card=dialog.Find("CueDetailCard/GrowthPanel");if(!card)return;
            var levels=CueLevels(before);
            var progress=card.Find("CueRoundProgress")?.GetComponent<TMP_Text>();var progressFill=(RectTransform)card.Find("CueRoundFill");
            if(before.CueAbility!=null){long reach=Math.Max(1,before.CueAbility.Reach);if(progress)progress.text=$"진도 {before.CuePending:N0} / {reach:N0}";if(progressFill)progressFill.sizeDelta=new Vector2(CueProgressWidth*(float)before.CuePending/reach,CueProgressHeight);}
            // All data is already committed. Keep later rows visually waiting their turn.
            foreach(int stat in indices){
                var value=card.Find("BowlValue"+stat)?.GetComponent<TMP_Text>();if(value)value.text="+"+before.CueBowls.Filled[stat];
                var status=card.Find("DrinkBowl"+stat+"Label")?.GetComponent<TMP_Text>();if(status)status.text="대기";
                var fill=(RectTransform)card.Find("Fill"+stat);if(fill)fill.sizeDelta=new Vector2(CueAbilityBarWidth*CueFraction(before,stat,levels[stat]),CueAbilityBarHeight);
                var label=card.Find("StatLevel"+stat)?.GetComponent<TMP_Text>();int row=Array.IndexOf(CueRowOrder,stat);if(label)label.text=CueRowNames[row];
                var number=card.Find("StatCurrent"+stat)?.GetComponent<TMP_Text>();if(number)number.text=CueCurrentMaximum(before,stat,levels[stat]);
            }
            foreach(int stat in indices){
                if(!dialog||playerDialog!=dialog)break;
                var status=card.Find("DrinkBowl"+stat+"Label")?.GetComponent<TMP_Text>();if(status)status.text="성장 중";
                await AnimateCueGrowth(before,after,stat,dialog);
                if(!dialog||playerDialog!=dialog)break;
                if(status)status.text="완료";
            }
        }
        async System.Threading.Tasks.Task AnimateCueRoundProgress(ShopProductData before,ShopProductData after,RectTransform dialog)
        {
            if(!dialog||playerDialog!=dialog||before.CueAbility==null)return;
            if(before.CueSteps==after.CueSteps&&before.CuePending==after.CuePending)return;
            var card=dialog.Find("CueDetailCard/GrowthPanel");var fill=(RectTransform)card.Find("CueRoundFill");var label=card.Find("CueRoundProgress")?.GetComponent<TMP_Text>();
            long reach=Math.Max(1,before.CueAbility.Reach),target=after.CueSteps>before.CueSteps?reach:after.CuePending;float started=Time.unscaledTime;
            while(dialog&&playerDialog==dialog&&Time.unscaledTime-started<.42f){
                float t=Mathf.SmoothStep(0,1,(Time.unscaledTime-started)/.42f),value=Mathf.Lerp(before.CuePending,target,t);
                if(fill)fill.sizeDelta=new Vector2(CueProgressWidth*value/reach,CueProgressHeight);if(label)label.text=$"진도 {Mathf.RoundToInt(value):N0} / {reach:N0}";await System.Threading.Tasks.Task.Yield();
            }
            if(dialog&&playerDialog==dialog){if(fill)fill.sizeDelta=new Vector2(CueProgressWidth*(float)target/reach,CueProgressHeight);if(label)label.text=$"진도 {target:N0} / {reach:N0}";}
        }
        async System.Threading.Tasks.Task AnimateCueGrowth(ShopProductData before,ShopProductData after,int stat,RectTransform dialog)
        {
            if(!dialog)return;var card=dialog.Find("CueDetailCard/GrowthPanel");if(!card)return;
            int row=Array.IndexOf(CueRowOrder,stat);float y=402+row*68;
            int amount=before.CueBowls.Filled[stat];if(amount<1)return;
            var effects=Node("GrowthEffect"+stat,card,270,y+21,CueAbilityBarWidth,CueAbilityBarHeight);
            effects.gameObject.AddComponent<RectMask2D>();
            var group=effects.gameObject.AddComponent<CanvasGroup>();group.blocksRaycasts=false;
            Box("Glow",effects,0,0,CueAbilityBarWidth,CueAbilityBarHeight,new Color(1,.83f,.25f,.24f));
            var sweep=Box("Sweep",effects,CueAbilityBarWidth,0,36,CueAbilityBarHeight,new Color(1,1,.8f,.65f));
            var value=card.Find("BowlValue"+stat)?.GetComponent<TMP_Text>();
            var playback=effects.gameObject.AddComponent<CueGrowthPlayback>();playback.Configure(amount,(RectTransform)sweep.transform,group,value);
            var oldLevels=CueLevels(before);var newLevels=CueLevels(after);float start=Time.unscaledTime,duration=playback.Duration;
            while(dialog&&playerDialog==dialog&&Time.unscaledTime-start<duration){
                playback.Sample(Time.unscaledTime-start);float t=playback.Progress;
                var fill=(RectTransform)card.Find("Fill"+stat);if(fill)fill.sizeDelta=new Vector2(CueAbilityBarWidth*Mathf.Lerp(CueFraction(before,stat,oldLevels[stat]),CueFraction(after,stat,newLevels[stat]),t),CueAbilityBarHeight);
                var label=card.Find("StatLevel"+stat)?.GetComponent<TMP_Text>();int level=Mathf.RoundToInt(Mathf.Lerp(oldLevels[stat],newLevels[stat],t));if(label)label.text=CueRowNames[row];
                var number=card.Find("StatCurrent"+stat)?.GetComponent<TMP_Text>();if(number)number.text=CueCurrentMaximum(after,stat,level);
                await System.Threading.Tasks.Task.Yield();
            }
            if(value&&dialog&&playerDialog==dialog)value.text="0";
            if(effects)Dispose(effects.gameObject);
        }
    }
}
