using Assets.Scripts.Often;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        Texture2D stageArt;
        Texture2D StageArt => stageArt ? stageArt : (stageArt=Resources.Load<Texture2D>("StageMissions/StageListAtlas"));
        RawImage StageSlice(string name,Transform parent,Rect area,Rect source)
        {
            var image=Node(name,parent,area.x,area.y,area.width,area.height).gameObject.AddComponent<StageCardArt>();
            image.texture=StageArt;image.raycastTarget=false;
            image.uvRect=UV(source);
            return image;
        }
        void OpenStageSelection()
        {
            CloseModal();GameAudio.Play(SoundCue.Open,.4f);
            modal=Node("Stage Course Selection",design,0,0,Width,Height);
            var shade=Box("Shade",modal,0,0,Width,Height,new Color(0,0,0,.9f));shade.raycastTarget=true;
            // Keep the approved artwork's aspect ratio; all tap regions share its coordinates.
            const float zoom=.80f,cropX=150,cropY=40,cropW=1220,cropH=910;
            var panel=Node("Stage Course Panel",modal,(Width-cropW*zoom)/2,23,cropW*zoom,cropH*zoom);
            var art=Art("Stage course artwork",panel,Resources.Load<Texture2D>("PracticeMenu/StageCourseSelection"),0,0,cropW*zoom,cropH*zoom);
            art.uvRect=new Rect(cropX/1536,1-(cropY+cropH)/1024,cropW/1536,cropH/1024);
            Rect[] choices={new Rect(240,337,510,480),new Rect(779,337,510,480)};
            for(int i=0;i<2;i++) {
                var course=i==0?StageMissions.Course.Training:StageMissions.Course.Normal;
                var r=choices[i];
                Hit(i==0?"훈련":"일반",panel,(r.x-cropX)*zoom,(r.y-cropY)*zoom,r.width*zoom,r.height*zoom,()=>{
                    GameAudio.Play(SoundCue.Click,.45f);StageMissions.Select(course);OpenStages();
                });
            }
            SeriesButton(modal,"유저 미션   ›",482,765,708,98,true,()=>SeriesHub(false));
            ModalBackdrop.Attach(shade,panel,CloseModal);
            shade.color=new Color(0,0,0,.9f);
            Text("Dismiss hint",modal,"바깥 영역을 누르면 닫힙니다",400,Height-40,872,32,23,Color.white);
        }
        void OpenStages()
        {
            CloseModal();
            modal=Node("StageList",design,0,0,Width,Height);
            Box("Background",modal,0,0,Width,Height,Color.black).raycastTarget=true;
            Art("Stage background",modal,Resources.Load<Texture2D>("StageMissions/StageListBackground"),0,0,Width,Height);
            int done=0;
            for(int i=1;i<=StageMissions.Count;i++)if(StageMissions.Best(i)>0)done++;
            var title=Text("Course title",modal,StageMissions.CourseName+" 스테이지",195,25,820,95,66,Color.white);
            title.alignment=TMPro.TextAlignmentOptions.MidlineLeft;title.fontStyle|=TMPro.FontStyles.Italic;
            Text("Count",modal,$"완료 {done} / {StageMissions.Count}",1260,49,347,71,42,Color.white);
            if(StageMissions.IsUser){title.text=StageMissions.CourseName;title.richText=false;title.enableAutoSizing=true;title.fontSizeMax=62;title.fontSizeMin=21;}
            Hit("Back",modal,38,25,140,110,()=>{
                if(StageMissions.IsUser){StageMissions.Select(StageMissions.Course.Normal);SeriesHub(false);}
                else OpenStageSelection();
            });
            var viewport=Node("Viewport",modal,0,170,Width,650);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color=Color.clear;
            var scroll=viewport.gameObject.AddComponent<ScrollRect>();
            const int pitch=355;
            var content=Node("Cards",viewport,0,0,pitch*StageMissions.Count+100,650);
            scroll.viewport=viewport;scroll.content=content;scroll.vertical=false;
            scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=48;
            var cards=new RectTransform[StageMissions.Count];
            for(int i=0;i<cards.Length;i++)cards[i]=Node("Stage"+(i+1),content,50+i*pitch,10,350,630);
            // Only visible cards and one neighbouring card need geometry.
            int previousFirst=-1;
            void ShowWindow(Vector2 ignored)
            {
                if(cards.Length==0)return;
                int first=Mathf.Clamp(Mathf.FloorToInt(-content.anchoredPosition.x/pitch)-1,0,cards.Length-1);
                if(first==previousFirst)return;
                const int window=8;
                if(previousFirst>=0)
                    for(int i=previousFirst;i<Mathf.Min(previousFirst+window,cards.Length);i++)
                        if(i<first||i>=first+window)Clear(cards[i]);
                for(int i=first;i<Mathf.Min(first+window,cards.Length);i++)
                    if(previousFirst<0||i<previousFirst||i>=previousFirst+window)StageCard(cards[i],i+1);
                previousFirst=first;
            }
            scroll.onValueChanged.AddListener(ShowWindow);
            var track=Box("ScrollTrack",modal,270,866,1131,15,Color.clear);track.raycastTarget=true;
            var handle=Node("ScrollHandle",track.transform,0,0,65,15);Stretch(handle);
            var thumb=handle.gameObject.AddComponent<StageCardGraphic>();thumb.Kind=StageCardGraphic.Element.Thumb;thumb.raycastTarget=false;
            var bar=track.gameObject.AddComponent<Scrollbar>();bar.handleRect=handle;bar.targetGraphic=thumb;
            scroll.horizontalScrollbar=bar;
            void Step(int direction){scroll.horizontalNormalizedPosition=Mathf.Clamp01(scroll.horizontalNormalizedPosition+direction*pitch/Mathf.Max(1,content.rect.width-Width));}
            Hit("Previous stages",modal,188,840,65,65,()=>Step(-1));
            Hit("Next stages",modal,1415,840,65,65,()=>Step(1));
            Canvas.ForceUpdateCanvases();
            scroll.Rebuild(CanvasUpdate.PostLayout);
            int next=1;while(next<StageMissions.Count&&StageMissions.Best(next)>0)next++;
            int focus=PracticeSceneFlow.ReturnToPracticeMenu?StageMissions.Current:next;
            float position=Mathf.Clamp01(((focus-1)*pitch-Width*.35f)/Mathf.Max(1,content.rect.width-Width));
            scroll.horizontalNormalizedPosition=position;
            content.anchoredPosition=new Vector2(-position*Mathf.Max(0,content.rect.width-Width),0);
            bar.size=Mathf.Clamp01(Width/content.rect.width);bar.SetValueWithoutNotify(position);
            ShowWindow(Vector2.zero);
        }
        void StageCard(RectTransform card,int id)
        {
            bool open=StageMissions.Open(id);int best=StageMissions.Best(id);
            bool challenge=open&&best==0;
            // Each source has a matching felt/footer rectangle, measured in atlas coordinates.
            Rect source=!open?new Rect(1110,180,340,630):challenge?new Rect(745,180,360,630):new Rect(50,180,350,630);
            StageSlice("Card artwork",card,new Rect(0,0,350,630),source);
            float sx=350/source.width;
            Rect Local(Rect r)=>new Rect((r.x-source.x)*sx,r.y-source.y,r.width*sx,r.height);
            var label=Text("Stage label",card,"STAGE",45,26,150,29,25,Color.white);
            label.alignment=TMPro.TextAlignmentOptions.MidlineLeft;label.fontStyle|=TMPro.FontStyles.Italic;
            if(StageMissions.IsUser) {
                label.text="MISSION";
                var name=Text("Mission title",card,StageMissions.Get(id).reference,43,109,264,32,24,Color.white,TMPro.TextAlignmentOptions.Center,true);
                name.richText=false;
            }
            var number=Text("Number",card,id.ToString("00"),53,46,240,100,66,Color.white);
            var digits=Resources.Load<TMPro.TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if(digits){number.font=digits;number.fontSharedMaterial=digits.material;number.fontSize=82;}
            if(StageMissions.IsUser){
                Place(number.rectTransform,53,34,240,88);
                number.fontSize=60;
                number.overflowMode=TMPro.TextOverflowModes.Overflow;
            }
            number.fontStyle|=TMPro.FontStyles.Italic;
            if(challenge)Text("Available",card,"도전 가능",199*sx,16,129*sx,35,24,Color.black);
            Rect felt=Local(!open?new Rect(1176,369,206,259):challenge?new Rect(817,369,211,259):new Rect(124,369,205,259));
            var previewRoot=Node("Mission preview",card,felt.x,felt.y,felt.width,felt.height);
            RawImage Icon(string name,Transform parent,int column,int row,float x,float y,float w,float h) {
                var icon=Art(name,parent,Resources.Load<Texture2D>("StageMissions/StageListIcons"),x,y,w,h);
                icon.uvRect=new Rect((column*512+64)/1536f,1-(row*512+456)/1024f,384/1536f,392/1024f);return icon;
            }
            if(open){
                var mission=StageMissions.Get(id);
                var preview=previewRoot.gameObject.AddComponent<StageCardGraphic>();preview.Kind=StageCardGraphic.Element.Preview;preview.Mission=mission;preview.raycastTarget=false;
                for(int i=0;i<mission.layout.Length;i++){
                    var p=mission.layout[i];float x=16+Mathf.Clamp01(p.y)*(felt.width-32),y=16+(1-Mathf.Clamp01(p.x))*(felt.height-32);
                    Icon("Ball "+i,previewRoot,Mathf.Min(i,2),1,x-16,y-16,32,32);
                }
            }else Icon("Lock",previewRoot,0,0,(felt.width-110)/2,(felt.height-110)/2,110,110);
            if(!open)Text("Locked",card,"잠김",35,510,280,85,44,new Color(.78f,.85f,.9f));
            else if(challenge)Text("Challenge label",card,"도전  ›",35,510,280,85,48,Color.black);
            else {
                for(int i=0;i<3;i++){
                    int fill=Mathf.Clamp(best-i*2,0,2);
                    var star=Icon("Star "+i,card,fill==1?2:1,0,61+i*76,512,72,76);
                    if(fill==0)star.color=new Color(.18f,.24f,.3f);
                }
            }
            if(open)Hit("Challenge"+id,card,0,0,350,630,()=>StageMissions.Enter(id));
        }
    }
}
