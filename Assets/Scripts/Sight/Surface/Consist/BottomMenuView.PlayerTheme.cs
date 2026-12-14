using UnityEngine;
using UnityEngine.UI;
namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        static Sprite playerStagePanel;
        static readonly Sprite[] playerStageButtons=new Sprite[2];
        static readonly Color PlayerInk=new Color(.9f,.96f,1),PlayerNavy=new Color(.015f,.055f,.10f),PlayerCyan=new Color(.18f,.82f,1);
        Image PlayerPanel(string name,Transform parent,float x,float y,float w,float h)
        {
            AttendancePaper(name+"Solid",parent,x+6,y+6,w-12,h-12,PlayerNavy,Color.clear,20,0);
            if(!playerStagePanel){
                var t=Resources.Load<Texture2D>("Menu/PlayerInfo/StagePanel");
                if(t)playerStagePanel=Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(76,76,76,76));
            }
            var image=Box(name,parent,x,y,w,h,Color.white);image.sprite=playerStagePanel;
            image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=3;image.raycastTarget=false;return image;
        }
        void PlayerActionFace(string name,Transform parent,float x,float y,float w,float h,bool selected)
        {
            int index=selected?0:1;
            if(!playerStageButtons[index]){
                var t=Resources.Load<Texture2D>("Menu/PlayerInfo/StageButtons");
                if(t)playerStageButtons[index]=Sprite.Create(t,new Rect(61,1024-(selected?416:871),1415,263),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect,new Vector4(65,30,65,30));
            }
            var root=Node(name,parent,x,y,w,h);
            root.gameObject.AddComponent<PlayerChamferMask>().raycastTarget=false;
            root.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            var face=Box("Artwork",root,0,0,w,h,Color.white);face.sprite=playerStageButtons[index];face.type=Image.Type.Sliced;
            face.pixelsPerUnitMultiplier=4;face.raycastTarget=false;
        }
    }
}
