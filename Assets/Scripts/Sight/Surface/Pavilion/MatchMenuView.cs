using System;
using System.Linq;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Exert.Network;
using Assets.Scripts.Often;
using Assets.Scripts.Sight.Surface.Consist;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Pavilion
{
    public sealed class MatchMenuView : MonoBehaviour
    {
        public const float CueRowHeight=144, CueGap=16, CueViewportHeight=552;
        public const string ForfeitTurnMessage="자신의 턴일 때만 경기를 포기할 수 있습니다.";
        public const double ForfeitNoticeSeconds=3;
        static readonly Color Cyan=new Color(.05f,.82f,.86f), Ink=new Color(.025f,.045f,.06f);
        RectTransform overlay, panel, design;
        Action surrender;
        Func<bool> canSurrender;
        RectTransform forfeitNotice;
        double forfeitNoticeUntil;
        TMP_FontAsset font;
        TMP_Text status;
        int generation;
        bool saving, leaving;
        ShopProductData[] cues=Array.Empty<ShopProductData>();
        public static MatchMenuView Open(Transform owner,Action leave,Func<bool> isOwnTurn)
        {
            var view=owner.GetComponent<MatchMenuView>()??owner.gameObject.AddComponent<MatchMenuView>();
            view.surrender=leave;view.canSurrender=isOwnTurn;view.leaving=false;view.ShowMenu();return view;
        }
        public void Close()
        {
            generation++;status=null;
            forfeitNotice=null;forfeitNoticeUntil=0;
            if(overlay){overlay.gameObject.SetActive(false);if(Application.isPlaying)Destroy(overlay.gameObject);else DestroyImmediate(overlay.gameObject);}
            overlay=panel=design=null;
        }
        void OnDisable(){Close();}
        void Update(){if(overlay && Input.GetKeyDown(KeyCode.Escape))Close();ExpireForfeitNotice(Time.unscaledTimeAsDouble);}
        void LateUpdate(){Resize();}
        void Resize()
        {
            if(!design||!overlay)return;
            var area=overlay.rect.size;
            float scale=Mathf.Min(area.x/1672f,area.y/941f);
            design.localScale=Vector3.one*Mathf.Max(.01f,scale);
        }
        RectTransform Begin(float w,float h)
        {
            Close();font=Resources.Load<TMP_FontAsset>("Common/Fonts/Asset/NanumBarunGothic SDF");
            overlay=Node("MatchMenuOverlay",transform,0,0,0,0);
            overlay.anchorMin=Vector2.zero;overlay.anchorMax=Vector2.one;overlay.offsetMin=overlay.offsetMax=Vector2.zero;
            var shade=Node("Shade",overlay,0,0,0,0).gameObject.AddComponent<Image>();
            design=Node("Design",overlay,0,0,1672,941);design.anchorMin=design.anchorMax=design.pivot=Vector2.one*.5f;
            panel=Plate("Panel",design,(1672-w)*.5f,(941-h)*.5f,w,h,MatchMenuGraphic.Style.Panel).rectTransform;
            ModalBackdrop.Attach(shade,panel,Close);shade.color=new Color(0,0,0,.48f);Resize();return panel;
        }
        public void ShowMenu()
        {
            var p=Begin(664,424);GameAudio.Play(SoundCue.Open,.4f);
            var settings=Button("Settings",p,"환경설정",46,42,572,100,ShowSettings);
            Icon(settings.transform,SettingsGraphic.Shape.Gear);
            var cue=Button("Cues",p,"큐대변경",46,162,572,100,ShowCues);
            var a=Plate("CueIconA",cue.transform,30,45,77,10,MatchMenuGraphic.Style.Cue);a.rectTransform.localRotation=Quaternion.Euler(0,0,32);
            var b=Plate("CueIconB",cue.transform,36,48,77,10,MatchMenuGraphic.Style.Cue);b.rectTransform.localRotation=Quaternion.Euler(0,0,-32);
            var end=Button("Forfeit",p,"경기포기",46,282,572,100,ShowForfeit,true);
            Plate("Flag",end.transform,39,20,66,62,MatchMenuGraphic.Style.Flag);
            foreach(var button in new[]{settings,cue,end}){var text=button.GetComponentInChildren<TMP_Text>();text.rectTransform.offsetMin=new Vector2(110,0);}
        }
        public void ShowForfeit()
        {
            if(canSurrender?.Invoke()!=true){ShowForfeitTurnNotice();return;}
            var p=Begin(640,350);
            Plate("Flag",p,286,22,68,64,MatchMenuGraphic.Style.Flag);
            Label("Question",p,"경기를 포기하시겠어요?",24,104,592,53,36);
            Label("Description",p,"현재 경기에서 나가게 됩니다.",24,164,592,36,25);
            Button("Cancel",p,"취소",38,239,272,75,Close);
            Button("ConfirmForfeit",p,"경기포기",330,239,272,75,()=>{
                if(leaving)return;
                // The match clock keeps running while the confirmation is open.
                if(canSurrender?.Invoke()!=true){ShowMenu();ShowForfeitTurnNotice();return;}
                leaving=true;Close();surrender?.Invoke();
            },true);
        }
        void ShowForfeitTurnNotice()
        {
            if(!design)ShowMenu();
            if(!forfeitNotice){
                float y=-panel.anchoredPosition.y+panel.rect.height+32;
                forfeitNotice=Plate("ForfeitTurnNotice",design,338,y,996,72,MatchMenuGraphic.Style.Notice).rectTransform;
                var text=Label("Message",forfeitNotice,ForfeitTurnMessage,28,0,940,72,32.4f);
                GameNoticeStyle.Apply(text,ForfeitTurnMessage,"자신의 턴");
            }
            // Repeat clicks reuse the same toast and restart its real-time lifetime.
            forfeitNoticeUntil=Time.unscaledTimeAsDouble+ForfeitNoticeSeconds;
        }
        void ExpireForfeitNotice(double now)
        {
            if(!forfeitNotice||now<forfeitNoticeUntil)return;
            forfeitNotice.gameObject.SetActive(false);
            if(Application.isPlaying)Destroy(forfeitNotice.gameObject);else DestroyImmediate(forfeitNotice.gameObject);
            forfeitNotice=null;
        }
        public void ShowSettings()
        {
            var p=Begin(680,438);
            Volume(p,"Music","배경음악",33,GameAudio.MusicVolume,SettingsGraphic.Shape.Music);
            var line=Node("Divider",p,30,178,620,1).gameObject.AddComponent<Image>();line.color=new Color(.5f,.45f,.33f,.3f);line.raycastTarget=false;
            Volume(p,"Game","효과음",205,GameAudio.GameVolume,SettingsGraphic.Shape.Speaker);
            MusicChoiceControl.Build(Node("MusicChoice",p,60,358,560,54),font);
        }
        void Volume(RectTransform parent,string channel,string label,float y,float value,SettingsGraphic.Shape icon)
        {
            var symbol=Node(channel+"Icon",parent,52,y+4,45,45).gameObject.AddComponent<SettingsGraphic>();symbol.Kind=icon;symbol.color=new Color(.83f,.84f,.81f);symbol.raycastTarget=false;
            Label(channel+"Label",parent,label,124,y,390,52,32,TextAlignmentOptions.MidlineLeft);
            var number=Label(channel+"Percent",parent,"",555,y+65,90,42,26);
            var root=Node(channel+"Volume",parent,60,y+60,482,48);
            var hit=root.gameObject.AddComponent<Image>();hit.color=Color.clear;
            Plate("Track",root,0,17,482,14,MatchMenuGraphic.Style.Row);
            var fillArea=Node("FillArea",root,0,20,482,8);
            var fill=Node("Fill",fillArea,0,0,482,8).gameObject.AddComponent<Image>();fill.color=Cyan;fill.raycastTarget=false;
            fill.rectTransform.anchorMin=Vector2.zero;fill.rectTransform.anchorMax=Vector2.one;fill.rectTransform.offsetMin=fill.rectTransform.offsetMax=Vector2.zero;
            var travel=Node("HandleArea",root,0,24,482,0);
            var handle=Plate("Handle",travel,0,0,28,28,MatchMenuGraphic.Style.Handle);handle.rectTransform.pivot=Vector2.one*.5f;handle.raycastTarget=true;
            var slider=root.gameObject.AddComponent<Slider>();slider.fillRect=fill.rectTransform;slider.handleRect=handle.rectTransform;slider.targetGraphic=handle;
            slider.SetValueWithoutNotify(value);number.text=Mathf.RoundToInt(value*100)+"%";
            slider.onValueChanged.AddListener(v=>{GameAudio.SetVolume(channel,v);number.text=Mathf.RoundToInt(v*100)+"%";});
        }
        public async void ShowCues()
        {
            Begin(948,600);int request=generation;string owner=GameApiClient.UserId;
            status=Label("Status",panel,"보유 큐대를 불러오는 중…",24,238,900,90,26);
            try{
                var inventory=await GameApiClient.Request<ShopCatalogData>("/api/me/inventory");
                if(!Current(request,owner))return;
                cues=(inventory?.Products??Array.Empty<ShopProductData>()).Where(p=>p.Owned&&p.Kind=="Cue").OrderBy(p=>p.Name).ThenBy(p=>p.Id).ToArray();
                DrawCues();
            }catch(Exception){if(Current(request,owner)){status.text="보유 큐대를 불러오지 못했습니다.";Button("Retry",panel,"다시 시도",330,350,288,64,ShowCues);}}
        }
        bool Current(int request,string owner)=>this&&isActiveAndEnabled&&panel&&generation==request&&GameApiClient.UserId==owner;
        public void PreviewCues(ShopProductData[] products){Begin(948,600);cues=products;DrawCues();}
        void DrawCues(float scrollPosition=1)
        {
            for(int i=panel.childCount-1;i>=0;i--){var child=panel.GetChild(i);child.gameObject.SetActive(false);if(Application.isPlaying)Destroy(child.gameObject);else DestroyImmediate(child.gameObject);}
            // 3 * (144 + 16) + 72 = exactly three rows and half the fourth.
            var viewport=Node("CueViewport",panel,28,24,888,CueViewportHeight);
            var hit=viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var items=new[]{new ShopProductData{Id=0,Name="기본 큐",Owned=true,Kind="Cue"}}.Concat(cues).ToArray();
            long equipped=MatchEquipmentRuntime.Local.CueId;
            var content=Node("CueContent",viewport,0,0,888,Mathf.Max(CueViewportHeight,items.Length*(CueRowHeight+CueGap)-CueGap));
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();scroll.viewport=viewport;scroll.content=content;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=44;
            for(int i=0;i<items.Length;i++){
                var item=items[i];bool active=item.Id==equipped;
                var row=Plate("CueRow_"+item.Id,content,0,i*(CueRowHeight+CueGap),884,CueRowHeight,MatchMenuGraphic.Style.Row).rectTransform;
                // Non-interactive graphics route drag gestures to ScrollRect.
                row.GetComponent<Graphic>().raycastTarget=true;
                Label("Name",row,item.Name,28,16,640,43,30,TextAlignmentOptions.MidlineLeft);
                Button("Equip_"+item.Id,row,active?"장착 중":saving?"변경 중…":"장착",708,17,148,43,()=>Equip(item,scroll.verticalNormalizedPosition)).interactable=!active&&!saving;
                if(active){var accent=Node("Active",row,0,16,4,CueRowHeight-32).gameObject.AddComponent<Image>();accent.color=Cyan;accent.raycastTarget=false;}
                if(item.Id==0)Plate("BasicCue",row,28,95,824,8,MatchMenuGraphic.Style.Cue);
                else{
                    var art=Node("CueSkin",row,28,68,824,62).gameObject.AddComponent<RawImage>();art.color=Color.clear;art.raycastTarget=false;
                    art.gameObject.AddComponent<PlayerPageArt>().Load(string.IsNullOrWhiteSpace(item.Visual)?item.Thumbnail:item.Visual);
                    PremiumCuePreview.Attach(art,item.Visual);
                }
            }
            if(content.rect.height>CueViewportHeight){
                var bar=Plate("Scrollbar",panel,923,24,8,CueViewportHeight,MatchMenuGraphic.Style.Row);
                var handle=Plate("Thumb",bar.transform,0,0,8,50,MatchMenuGraphic.Style.Handle);
                handle.rectTransform.anchorMin=Vector2.zero;handle.rectTransform.anchorMax=Vector2.one;
                handle.rectTransform.offsetMin=handle.rectTransform.offsetMax=Vector2.zero;
                var scrollbar=bar.gameObject.AddComponent<Scrollbar>();scrollbar.handleRect=handle.rectTransform;scrollbar.direction=Scrollbar.Direction.BottomToTop;scrollbar.targetGraphic=handle;
                scroll.verticalScrollbar=scrollbar;
            }
            scroll.verticalNormalizedPosition=scrollPosition;
        }
        async void Equip(ShopProductData item,float position)
        {
            if(saving)return;saving=true;int request=generation;string owner=GameApiClient.UserId;DrawCues(position);
            try{
                await MatchCueChange.EquipAsync(item.Id);
                if(Current(request,owner)){saving=false;DrawCues(position);GameAudio.Play(SoundCue.Equip,.7f);}
            }catch(Exception e){
                if(Current(request,owner)){
                    saving=false;DrawCues(position);
                    // Errors replace a small bottom strip, not a false equipped badge.
                    var error=Plate("Error",panel,28,524,888,52,MatchMenuGraphic.Style.Danger);
                    Label("ErrorText",error.transform,e is InvalidOperationException?e.Message:"큐대 변경에 실패했습니다. 다시 시도해 주세요.",12,0,864,52,20);
                }
                Debug.LogWarning("Match cue change: "+e.Message);
            }finally{
                saving=false;
                if(this&&panel&&generation!=request&&GameApiClient.UserId==owner){var list=panel.GetComponentInChildren<ScrollRect>();if(list)DrawCues(list.verticalNormalizedPosition);}
            }
        }
        void Icon(Transform parent,SettingsGraphic.Shape shape){var g=Node("Icon",parent,40,20,62,62).gameObject.AddComponent<SettingsGraphic>();g.Kind=shape;g.color=new Color(.82f,.84f,.83f);g.raycastTarget=false;}
        static RectTransform Node(string name,Transform parent,float x,float y,float w,float h){var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);return r;}
        static MatchMenuGraphic Plate(string name,Transform parent,float x,float y,float w,float h,MatchMenuGraphic.Style style){var g=Node(name,parent,x,y,w,h).gameObject.AddComponent<MatchMenuGraphic>();g.Kind=style;g.raycastTarget=false;return g;}
        TMP_Text Label(string name,Transform parent,string value,float x,float y,float w,float h,float size,TextAlignmentOptions alignment=TextAlignmentOptions.Center){var t=Node(name,parent,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.text=value;t.fontSize=size;t.fontSizeMax=size;t.fontSizeMin=16;t.enableAutoSizing=true;t.alignment=alignment;t.color=new Color(.94f,.94f,.91f);t.raycastTarget=false;return t;}
        Button Button(string name,Transform parent,string title,float x,float y,float w,float h,UnityEngine.Events.UnityAction action,bool danger=false){var g=Plate(name,parent,x,y,w,h,danger?MatchMenuGraphic.Style.Danger:MatchMenuGraphic.Style.Row);g.raycastTarget=true;var b=g.gameObject.AddComponent<Button>();b.targetGraphic=g;b.onClick.AddListener(action);var t=Label("Label",g.transform,title,0,0,w,h,h>80?42:28);t.rectTransform.anchorMin=Vector2.zero;t.rectTransform.anchorMax=Vector2.one;t.rectTransform.offsetMin=t.rectTransform.offsetMax=Vector2.zero;return b;}
    }
}
