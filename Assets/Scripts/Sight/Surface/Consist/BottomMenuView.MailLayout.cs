using System;
using System.Globalization;
using Assets.Scripts.Often;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        // Both owners keep their own request/close lifecycle, but use the same design coordinates.
        internal sealed class MailboxLayout
        {
            internal const int RowHeight = 64, ListWidth = 1250, ListHeight = RowHeight * 8;
            internal static readonly Color Pale = new Color32(204,217,244,255);
            internal static readonly Color Tile = new Color32(23,41,82,255), Rim = new Color32(82,115,186,255);
            internal readonly RectTransform Panel;
            readonly TMP_FontAsset font;
            readonly TMP_Text rewards, messages;
            readonly Texture2D avatar = Resources.Load<Texture2D>("Menu/Mail/Operator");
            readonly Texture2D badge = Resources.Load<Texture2D>("Menu/Mail/Badge");
            readonly Texture2D coin = Resources.Load<Texture2D>("Gameplay/level-up-Coin");
            readonly Texture2D jem = Resources.Load<Texture2D>("Gameplay/level-up-Jem");
            ScrollRect scroll;
            internal RectTransform Content => scroll ? scroll.content : null;
            internal float Offset => Content ? Content.anchoredPosition.y : 0;

            internal MailboxLayout(RectTransform layer, TMP_FontAsset font, bool inbox, Action switchTab, Action back, Action returnToList = null)
            {
                this.font = font;
                var shade = Box("Shade",layer,0,0,Width,Height,Color.black);
                Panel = Node("MailPanel",layer,(Width-1340)/2,60,1340,816);
                ModalBackdrop.Attach(shade,Panel,back);
                AttendancePaper("Paper",Panel,0,0,1340,816,new Color32(6,14,41,255),new Color32(102,120,242,255),32,4);
                AttendancePaper("Header",Panel,5,5,1330,130,new Color32(18,36,82,255),new Color32(74,102,181,255),28);
                Art("Envelope",Panel,Resources.Load<Texture2D>("Menu/Mail/Envelope"),24,-3,145,145);
                Label(Panel,"Title","우편함",175,29,225,72,53,Color.white,true);
                rewards = Label(Panel,"Rewards","보상함",400,30,270,72,34,inbox?Color.white:Yellow);
                messages = Label(Panel,"Messages","메시지",692,30,284,72,34,inbox?Yellow:Color.white);
                Box("Underline",Panel,inbox?704:405,108,260,6,Yellow);
                Tap(Panel,inbox?"RewardsTab":"MessagesTab",inbox?390:689,15,290,100,switchTab);
                if(returnToList!=null) Tap(Panel,"MessagesTab",689,15,290,100,returnToList);
                Label(Panel,"Back","<  이전",1113,29,180,75,31,Yellow);
                Tap(Panel,"BackButton",1110,20,190,94,back);
                Box("FooterLine",Panel,45,672,1250,1,new Color32(201,184,140,255));
            }

            internal void Counts(int rewardCount,int messageCount)
            {
                if(!Panel) return;
                rewards.text="보상함  "+rewardCount;
                messages.text="메시지  "+messageCount;
            }

            internal TMP_Text Label(Transform parent,string name,string value,float x,float y,float w,float h,float size,Color color,bool left=false)
            {
                var t=Node(name,parent,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
                t.font=font; t.richText=false; t.text=value; t.color=color; t.raycastTarget=false;
                t.alignment=left?TextAlignmentOptions.MidlineLeft:TextAlignmentOptions.Center;
                t.textWrappingMode=TextWrappingModes.NoWrap;
                t.enableAutoSizing=true; t.fontSizeMin=Mathf.Min(18,size); t.fontSizeMax=t.fontSize=size;
                t.overflowMode=TextOverflowModes.Ellipsis;
                return t;
            }

            internal void Rows(int count,float offset)
            {
                if(!scroll)
                {
                    var area=Box("MailViewport",Panel,45,140,ListWidth,ListHeight,Color.clear);
                    area.raycastTarget=true;
                    area.gameObject.AddComponent<RectMask2D>();
                    scroll=area.gameObject.AddComponent<ScrollRect>();
                    scroll.viewport=area.rectTransform;
                    scroll.content=Node("MailRows",scroll.viewport,0,0,ListWidth,ListHeight);
                    scroll.horizontal=false; scroll.scrollSensitivity=45;
                    scroll.movementType=ScrollRect.MovementType.Clamped;
                }
                scroll.StopMovement();
                Clear(Content);
                int height=Mathf.Max(ListHeight,count*RowHeight);
                scroll.vertical=height>ListHeight;
                Content.sizeDelta=new Vector2(ListWidth,height);
                Content.anchoredPosition=new Vector2(0,Mathf.Clamp(offset,0,height-ListHeight));
            }

            internal RectTransform Row(string name,int index,string subject,string time,bool muted,bool unread,out TMP_Text date)
            {
                var row=Node(name,Content,0,index*RowHeight,ListWidth,60);
                AttendancePaper("Tile",row,0,0,ListWidth,60,Tile,Rim,12);
                var ink=muted?Pale:Color.white;
                var portrait=Art("Operator",row,avatar,12,7,46,46);
                if(muted) portrait.color=new Color(1,1,1,.64f);
                if(unread) Art("Unread",row,badge,42,3,20,20);
                Label(row,"Sender","운영자",67,0,84,60,21,ink);
                foreach(float x in new[]{162f,711f,905f,1082f})
                    Box("Divider",row,x,16,1,28,new Color(.76f,.71f,.56f,.65f));
                Label(row,"Subject",subject,179,0,518,60,25,ink,true);
                date=Label(row,"Time",time,718,0,180,60,21,ink);
                return row;
            }

            internal void Amount(Transform row,string currency,long amount,bool muted)
            {
                var icon=Currency(currency,row,919,14,33,32);
                if(muted) icon.gameObject.AddComponent<CanvasGroup>().alpha=.6f;
                Label(row,"Amount","× "+amount.ToString("N0",CultureInfo.InvariantCulture),959,0,116,60,21,muted?Pale:Color.white,true);
            }

            internal RectTransform Currency(string currency,Transform parent,float x,float y,float w,float h)
            {
                var root=Node("CurrencyIcon",parent,x,y,w,h);
                var texture=currency=="Coin"?coin:currency=="Jem"?jem:null;
                if(texture)
                {
                    float scale=Mathf.Min(w/texture.width,h/texture.height);
                    Art("Currency",root,texture,(w-texture.width*scale)/2,(h-texture.height*scale)/2,texture.width*scale,texture.height*scale);
                }
                else
                {
                    bool gold=currency=="Gold";
                    AttendancePaper("CurrencyBadge",root,0,0,w,h,gold?new Color(1,.79f,.24f):new Color(.29f,.67f,.47f),gold?new Color(.78f,.54f,.13f):new Color(.16f,.45f,.29f),gold?Mathf.Min(w,h)/2:8,2);
                    Label(root,"Symbol",gold?"G":currency=="Cash"?"C":currency,0,0,w,h,h*.52f,Color.white);
                }
                return root;
            }

            static Button Tap(Transform parent,string name,float x,float y,float w,float h,Action click)
            {
                var hit=Box(name,parent,x,y,w,h,Color.clear);
                hit.raycastTarget=true;
                var button=hit.gameObject.AddComponent<Button>();
                button.targetGraphic=hit;
                button.onClick.AddListener(()=>click());
                return button;
            }

            internal Button RowAction(Transform row,string name,string title,Action click,bool wholeRow,bool secondary=false)
            {
                var button=Tap(row,name,wholeRow?0:1083,0,wholeRow?ListWidth:167,60,click);
                Style(button,title,wholeRow?1097:14,9,137,42,22,secondary,MailActionGraphic.Icon.None);
                return button;
            }

            internal Button Footer(string name,string title,Action click,MailActionGraphic.Icon icon=MailActionGraphic.Icon.None,
                float x=520,bool secondary=false)
            {
                var button=Tap(Panel,name,x,687,300,64,click);
                Style(button,title,0,0,300,64,29,secondary,icon);
                return button;
            }

            void Style(Button button,string title,float x,float y,float w,float h,float size,bool secondary,MailActionGraphic.Icon icon)
            {
                var face=Node("Face",button.transform,x,y,w,h).gameObject.AddComponent<MailActionGraphic>();
                face.raycastTarget=false;
                face.Symbol=icon;
                var label=Label(face.transform,"Label",title,5,0,w-10,h-4,size,Color.white);
                if(icon!=MailActionGraphic.Icon.None)
                {
                    float textWidth=Mathf.Min(w-76,label.GetPreferredValues(title).x+6);
                    face.IconX=(w-textWidth-48)/2;
                    Place(label.rectTransform,face.IconX+48,0,textWidth,h-4);
                }
                face.Configure(label,secondary,true);
                button.targetGraphic=face;
                var colors=button.colors;
                colors.highlightedColor=colors.selectedColor=colors.disabledColor=Color.white;
                colors.pressedColor=new Color(.82f,.82f,.82f);
                colors.fadeDuration=.06f;
                button.colors=colors;
            }

            internal static void SetEnabled(Button button,bool enabled,string title=null)
            {
                button.interactable=enabled;
                var face=(MailActionGraphic)button.targetGraphic;
                var label=face.GetComponentInChildren<TMP_Text>();
                if(title!=null) label.text=title;
                face.Configure(label,false,enabled);
            }
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MailActionGraphic : MaskableGraphic
    {
        internal enum Icon { None, Gift, Read, Envelope, Question }
        internal Icon Symbol;
        internal float IconX;
        Color edge, ink;

        internal void Configure(TMP_Text label,bool secondary,bool enabledButton)
        {
            color=!enabledButton?new Color32(43,58,88,255):secondary?new Color32(50,83,148,255):new Color32(255,224,41,255);
            edge=!enabledButton?new Color32(36,49,77,255):secondary?new Color32(26,52,114,255):new Color32(212,150,11,255);
            label.color=ink=!enabledButton?new Color32(183,195,220,255):secondary?new Color32(243,247,255,255):new Color32(16,27,58,255);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r=rectTransform.rect;
            float cut=r.height*.24f;
            void Face(float lift,Color tint)
            {
                int n=vh.currentVertCount;
                void V(float x,float y)=>vh.AddVert(new Vector2(x,y),tint,Vector2.zero);
                V(r.xMin,r.yMin+lift); V(r.xMin,r.yMax-cut); V(r.xMin+cut,r.yMax);
                V(r.xMax,r.yMax); V(r.xMax,r.yMin+cut+lift); V(r.xMax-cut,r.yMin+lift);
                for(int i=1;i<5;i++) vh.AddTriangle(n,n+i,n+i+1);
            }
            Face(0,edge); Face(r.height*.08f,color);
            if(Symbol==Icon.None) return;
            // The icon is part of the button mesh so its color and press state stay in sync.
            var origin=new Vector2(r.xMin+IconX,r.center.y+19);
            void Line(float x1,float y1,float x2,float y2)
            {
                var a=origin+new Vector2(x1,-y1)*1.45f;
                var b=origin+new Vector2(x2,-y2)*1.45f;
                var along=(b-a).normalized*1.5f;
                var normal=new Vector2(-along.y,along.x);
                int n=vh.currentVertCount;
                vh.AddVert(a-along-normal,ink,Vector2.zero); vh.AddVert(a-along+normal,ink,Vector2.zero);
                vh.AddVert(b+along+normal,ink,Vector2.zero); vh.AddVert(b+along-normal,ink,Vector2.zero);
                vh.AddTriangle(n,n+1,n+2); vh.AddTriangle(n,n+2,n+3);
            }
            void Outline(int x,int y,int w,int h)
            {
                Line(x,y,x+w,y); Line(x+w,y,x+w,y+h);
                Line(x+w,y+h,x,y+h); Line(x,y+h,x,y);
            }
            switch(Symbol)
            {
                case Icon.Read:
                    Line(2,12,7,17); Line(7,17,17,7); Line(11,16,13,18); Line(13,18,22,9); break;
                case Icon.Gift:
                    Outline(2,7,20,4); Outline(4,11,16,10); Line(12,7,12,21);
                    Line(6,7,6,3); Line(6,3,9,3); Line(9,3,12,7);
                    Line(18,7,18,3); Line(18,3,15,3); Line(15,3,12,7); break;
                case Icon.Envelope:
                    Outline(2,5,20,14); Line(2,5,12,13); Line(12,13,22,5); break;
                case Icon.Question:
                    Line(3,4,21,4); Line(21,4,21,17); Line(21,17,11,17); Line(11,17,6,21);
                    Line(6,21,6,17); Line(6,17,3,17); Line(3,17,3,4); Line(8,9,16,9); Line(8,13,13,13); break;
            }
        }
    }
}
