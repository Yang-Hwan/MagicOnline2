using System;
using System.Linq;
using System.Threading.Tasks;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Exert.Network;
using Assets.Scripts.Often;
using TMPro;
using UnityEngine;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        void DrawPlayerLocker()
        {
            if(!playerLocker)return;Clear(playerLocker);
            PlayerHeading(playerLocker,"사물함",0,0,190,43);
            PlayerLockerTab("LockerCue",playerLocker,"큐대",225,0,180,43,()=>{playerTab=0;playerCuePage=0;DrawPlayerLocker();},playerTab==0);
            PlayerLockerTab("LockerMessages",playerLocker,"메시지",420,0,180,43,()=>{playerTab=1;playerCuePage=0;DrawPlayerLocker();},playerTab==1);
            if(playerTab==0)DrawPlayerCues();else DrawPlayerMessages();
        }
        ShopProductData[] PlayerOwned(string kind)=>playerItems.Where(p=>p.Owned && p.Kind==kind).OrderByDescending(p=>p.Equipped).ThenBy(p=>p.Name).ThenBy(p=>p.Id).ToArray();
        static readonly Color CueIvory=new Color(.99f,.97f,.87f),CueQuiet=new Color(.72f,.75f,.63f);
        RectTransform CueChrome(string name,Transform parent,float x,float y,float w,float h,CueLockerGraphic.Finish finish)
        {
            var node=Node(name,parent,x,y,w,h);var graphic=node.gameObject.AddComponent<CueLockerGraphic>();graphic.finish=finish;graphic.raycastTarget=false;return node;
        }
        UnityEngine.UI.Button CueButton(string id,Transform parent,string label,float x,float y,float w,float h,UnityEngine.Events.UnityAction action,bool gold,bool enabled=true)
        {
            var face=Box(id+"Face",parent,x,y,w,h,Color.white);
            face.sprite=PlayerCueActionSprite(enabled&&gold);
            Text(id+"Label",parent,label,x+10,y,w-20,h,h>60?33:26,enabled?(gold?new Color(.10f,.16f,.08f):CueIvory):CueQuiet);
            var button=Hit(id,parent,x,y,w,h,action);button.interactable=enabled;return button;
        }
        static Sprite playerLockerSelectedTab,playerLockerIdleTab;
        UnityEngine.UI.Button PlayerLockerTab(string id,Transform parent,string label,float x,float y,float w,float h,UnityEngine.Events.UnityAction action,bool selected)
        {
            if(!playerLockerSelectedTab||!playerLockerIdleTab){
                var atlas=Resources.Load<Texture2D>("Menu/PlayerInfo/LockerTabs");
                if(atlas){
                    float sx=atlas.width/1619f,sy=atlas.height/972f;
                    playerLockerSelectedTab=Sprite.Create(atlas,new Rect(25*sx,590*sy,1570*sx,260*sy),new Vector2(.5f,.5f));
                    playerLockerIdleTab=Sprite.Create(atlas,new Rect(25*sx,104*sy,1570*sx,260*sy),new Vector2(.5f,.5f));
                }
            }
            var face=Box(id+"Face",parent,x,y,w,h,Color.white);face.sprite=selected?playerLockerSelectedTab:playerLockerIdleTab;
            Text(id+"Label",parent,label,x+16,y,w-32,h,24,selected?PlayerCream:PlayerGreen);
            return Hit(id,parent,x,y,w,h,action);
        }
        float playerCueScroll;
        static bool CueCanGrow(ShopProductData cue)=>cue.CueBowls!=null&&!cue.CueBowls.Auto&&CueRowOrder.Any(i=>!CueMaxed(cue,i)&&cue.CueBowls.Ready(i));
        void DrawPlayerCues()
        {
            var items=PlayerOwned("Cue");
            if(items.Length==0){Text("EmptyCues",playerLocker,"보유한 큐대가 없습니다. 기본 큐대를 사용 중입니다.",50,105,1330,90,30,AttendanceInk);return;}
            Text("OwnedCueCount",playerLocker,"보유 큐대 "+items.Length,1110,0,320,43,25,PlayerGreen,TextAlignmentOptions.MidlineRight);
            const float cardWidth=442,spacing=18;
            CueChrome("CueListBackdrop",playerLocker,-8,51,1446,266,CueLockerGraphic.Finish.Background);
            var viewport=Node("CueViewport",playerLocker,0,61,1430,238);
            var surface=viewport.gameObject.AddComponent<UnityEngine.UI.Image>();surface.color=Color.clear;
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var content=Node("CueCards",viewport,0,0,Mathf.Max(1430,items.Length*(cardWidth+spacing)-spacing),238);
            var scroll=viewport.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();scroll.viewport=viewport;scroll.content=content;
            scroll.horizontal=true;scroll.vertical=false;scroll.scrollSensitivity=45;scroll.movementType=UnityEngine.UI.ScrollRect.MovementType.Clamped;
            for(int i=0;i<items.Length;i++){
                var cue=items[i];var card=Node("PlayerCue"+cue.Id,content,i*(cardWidth+spacing),0,cardWidth,230);
                PlayerCuePlate("CardFace",card,0,0,cardWidth,230);
                if(cue.Equipped)CueChrome("EquippedOutline",card,2,2,cardWidth-4,226,CueLockerGraphic.Finish.Outline);
                PlayerCueGrade(card,CueShopPresentation.Grade(cue),12,6,48);
                Text("CueName",card,cue.Name,66,9,cue.Equipped?260:355,40,26,CueIvory,TextAlignmentOptions.MidlineLeft,true);
                PlayerCueArt(card,cue,18,54,406,151);
                if(cue.Equipped){
                    AttendancePaper("EquippedBadge",card,335,13,95,31,new Color(.055f,.19f,.10f),Yellow,15,1);
                    Text("EquipState",card,"장착중",335,13,95,31,20,CueIvory);
                }
                if(CueCanGrow(cue)){
                    AttendancePaper("GrowthNotice",card,330,181,96,32,Yellow,Yellow,16,1);
                    Text("GrowthNoticeLabel",card,"성장!",330,181,96,32,22,PlayerGreen);
                }
                Hit("CueDetails",card,0,0,cardWidth,230,()=>{if(!playerSaving)OpenPlayerCue(cue);});
            }
            AttendancePaper("CueScrollTrack",playerLocker,460,306,510,6,new Color(.03f,.15f,.09f,.35f),Color.clear,3);
            float thumbWidth=510*Mathf.Min(1,1430/content.rect.width);
            var thumb=AttendancePaper("CueScrollThumb",playerLocker,460,306,thumbWidth,6,Yellow,Color.clear,3);
            void UpdateScroll(Vector2 value){
                if(!scroll||!scroll.isActiveAndEnabled||!thumb||!thumb.gameObject.activeInHierarchy)return;
                playerCueScroll=Mathf.Clamp01(value.x);thumb.anchoredPosition=new Vector2(460+(510-thumbWidth)*playerCueScroll,-306);
            }
            Canvas.ForceUpdateCanvases();scroll.horizontalNormalizedPosition=Mathf.Clamp01(playerCueScroll);
            UpdateScroll(new Vector2(scroll.horizontalNormalizedPosition,0));scroll.onValueChanged.AddListener(UpdateScroll);
        }
        string PlayerCueSummary(ShopProductData cue)
        {
            if(cue.CueAbility==null)return cue.CueDetail.Replace("\n"," · ");
            var a=cue.CueAbility;var l=a.LevelsFromSteps(cue.CueSteps+cue.CuePending/a.Reach);
            int seconds=(int)Math.Round(cue.CueTimeMin+(cue.CueTimeMax-cue.CueTimeMin)*a.Percent(l[3])/100.0,MidpointRounding.AwayFromZero);
            return $"파워 {a.Percent(l[0])}% · 팔로스루 {a.Percent(l[1])}% · 당점 {a.Percent(l[2])}% · 시간 {seconds}초 · 가이드 {a.GuidePercent(cue.CueSteps+cue.CuePending/a.Reach)}%";
        }
        string PlayerCueProgress(ShopProductData cue)
        {
            if(cue.CueAbility==null)return "성장 정보 없음";
            var a=cue.CueAbility;var levels=a.LevelsFromSteps(cue.CueSteps+cue.CuePending/a.Reach);
            return levels.SequenceEqual(a.Maximum)?"최고 레벨 MAX":$"진도 {cue.CuePending%a.Reach:N0} / {a.Reach:N0}";
        }
        void PlayerCueArt(Transform parent,ShopProductData cue,float x,float y,float w,float h)
        {
            var image=Art("CueSkin",parent,null,x,y,w,h);image.color=Color.clear;
            var loader=image.gameObject.AddComponent<PlayerPageArt>();
            loader.Load(CueShopPresentation.DisplayKey(string.IsNullOrWhiteSpace(cue.Visual)?cue.Thumbnail:cue.Visual));
        }
        void PlayerPager(Transform parent,int pages,int current,float y,UnityEngine.Events.UnityAction previous,UnityEngine.Events.UnityAction next)
        {
            PlayerButton("PreviousPage",parent,"‹ 이전",1030,y,120,33,previous,false).interactable=current>0;
            Text("PageCount",parent,$"{current+1} / {pages}",1155,y,125,33,21,AttendanceInk);
            PlayerButton("NextPage",parent,"다음 ›",1290,y,120,33,next,false).interactable=current+1<pages;
        }
        void DrawPlayerMessages()
        {
            var items=PlayerOwned("MessagePack");
            if(items.Length==0){Text("EmptyMessages",playerLocker,"보유한 메시지 묶음이 없습니다. 상점에서 확인해 주세요.",50,105,1330,90,29,AttendanceInk);return;}
            var selected=items.FirstOrDefault(p=>p.Id==playerMessageId)??items[0];playerMessageId=selected.Id;
            int pages=(items.Length+2)/3;playerCuePage=Mathf.Clamp(playerCuePage,0,pages-1);
            for(int i=0;i<3 && playerCuePage*3+i<items.Length;i++){
                var item=items[playerCuePage*3+i];float y=62+i*67;
                AttendancePaper("MessageRow",playerLocker,0,y,570,58,item.Id==selected.Id?new Color(.85f,.94f,.72f):PlayerCream,PlayerLine,12);
                AttendancePaper("SpeechIcon",playerLocker,17,y+17,31,25,PlayerGreen,Color.clear,7);
                Text("SpeechDots",playerLocker,"…",18,y+7,30,30,22,Color.white);
                Text("MessageName",playerLocker,item.Name,62,y,342,58,28,AttendanceInk,TextAlignmentOptions.MidlineLeft,true);
                Text("MessageState",playerLocker,item.Equipped?"장착 중":"미장착",410,y,145,58,21,PlayerGreen);
                Hit("PreviewMessage"+item.Id,playerLocker,0,y,570,58,()=>{playerMessageId=item.Id;DrawPlayerLocker();});
            }
            Text("MessagePreviewTitle",playerLocker,selected.Name+" · 메시지 미리보기",640,55,765,37,25,AttendanceInk,TextAlignmentOptions.MidlineLeft,true);
            var viewport=Node("MessagePreviewViewport",playerLocker,640,95,765,160);
            var mask=viewport.gameObject.AddComponent<UnityEngine.UI.Image>();mask.color=Color.clear;
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            var content=Node("Messages",viewport,0,0,765,Mathf.Max(160,selected.Messages.Length*34));
            var scroll=viewport.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.scrollSensitivity=28;scroll.movementType=UnityEngine.UI.ScrollRect.MovementType.Clamped;
            for(int i=0;i<selected.Messages.Length;i++){
                AttendancePaper("MessageLine",content,0,i*34,760,30,new Color(1,.99f,.94f),PlayerLine,9);
                Text("Phrase"+i,content,selected.Messages[i],18,i*34,724,30,22,AttendanceInk,TextAlignmentOptions.MidlineLeft,true);
            }
            if(selected.Messages.Length==0)Text("NoPhrases",content,"등록된 메시지가 없습니다.",12,0,730,50,22,AttendanceInk);
            PlayerButton("EquipMessage",playerLocker,playerSaving?"저장 중…":selected.Equipped?"장착 해제":"장착하기",814,274,370,44,()=>SetPlayerEquipment(selected,!selected.Equipped)).interactable=!playerSaving;
            if(pages>1){
                PlayerButton("PreviousMessages",playerLocker,"‹",0,276,90,39,()=>{playerCuePage--;DrawPlayerLocker();},false).interactable=playerCuePage>0;
                Text("MessagePages",playerLocker,$"{playerCuePage+1} / {pages}",100,276,120,39,21,AttendanceInk);
                PlayerButton("NextMessages",playerLocker,"›",230,276,90,39,()=>{playerCuePage++;DrawPlayerLocker();},false).interactable=playerCuePage+1<pages;
            }
        }
        async void SetPlayerEquipment(ShopProductData product,bool equipped)
        {
            if(product.Kind=="MessagePack"&&equipped&&!product.Equipped&&playerItems.Count(p=>p.Kind=="MessagePack"&&p.Equipped)>=Assets.Scripts.Prack.BackSys.GameData.MatchMessagePack.MaximumEquipped){
                playerStatus.text="메시지 묶음은 최대 5개까지 장착할 수 있습니다. 다른 묶음을 해제한 후 장착해 주세요.";return;
            }
            if(playerSaving || !Application.isPlaying || !playerPage || string.IsNullOrEmpty(playerOwner))return;
            string owner=playerOwner;int request=playerRequest;
            if(product.Id==0){product=playerItems.FirstOrDefault(p=>p.Kind=="Character" && p.Equipped);equipped=false;if(product==null)return;}
            playerSaving=true;playerStatus.text="장착 상태를 저장하고 있습니다…";
            try {
                await GameApiClient.Request<object>("/api/me/equipment","POST",new ShopEquipmentInput{Slot=product.Kind,ProductId=product.Id,Equipped=equipped});
                if(owner!=GameApiClient.UserId)return;
                // Server confirmation owns all visual state; do not optimistically equip an item.
                var inventory=await GameApiClient.Request<ShopCatalogData>("/api/me/inventory");
                await MatchEquipmentRuntime.RefreshLocalAsync();
                if(!PlayerCurrent(request))return;
                playerItems=inventory?.Products??Array.Empty<ShopProductData>();
                playerSaving=false;ClosePlayerDialog();DrawPlayerHeader();DrawPlayerLocker();
                headerRequest++;headerOwner=owner;ShowHeaderCharacter(playerItems.FirstOrDefault(p=>p.Kind=="Character" && p.Equipped));
                GameAudio.Play(SoundCue.Equip, .7f);
                playerStatus.text=equipped?"장착했습니다. 다음 경기·연습 입장부터 반영됩니다.":"장착을 해제했습니다.";
            } catch(GameApiException e) when(e.Message=="EquipmentMessagePackLimit"){
                if(PlayerCurrent(request))playerStatus.text="메시지 묶음은 최대 5개까지 장착할 수 있습니다. 다른 묶음을 해제한 후 장착해 주세요.";
            } catch(Exception){if(PlayerCurrent(request))playerStatus.text="장착 결과를 확인하지 못했습니다. 새로고침 후 다시 확인해 주세요.";}
            finally{playerSaving=false;if(this && playerPage && playerOwner==owner && request!=playerRequest)ReloadPlayerPage();}
        }
    }
}
