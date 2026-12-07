using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        static Sprite playerCuePanelSprite;
        static readonly Sprite[] playerCueIconSprites=new Sprite[5];
        static readonly Sprite[] playerCueActionSprites=new Sprite[2];

        Image PlayerCuePlate(string name,Transform parent,float x,float y,float width,float height)
        {
            if(!playerCuePanelSprite){
                var texture=Resources.Load<Texture2D>("Menu/PlayerInfo/CuePanel");
                if(texture)playerCuePanelSprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f));
            }
            float insetX=width*.022f,insetY=height*.032f;
            AttendancePaper(name+"OpaqueBacking",parent,x+insetX,y+insetY,width-insetX*2,height-insetY*2,new Color(.006f,.075f,.04f,1),Color.clear,Mathf.Min(width,height)*.045f,0);
            var image=Box(name,parent,x,y,width,height,Color.white);image.sprite=playerCuePanelSprite;return image;
        }
        Image PlayerCueIcon(string name,Transform parent,int index,float x,float y,float size)
        {
            if(!playerCueIconSprites[index]){
                var texture=Resources.Load<Texture2D>("Menu/PlayerInfo/CueIcons");
                if(texture){
                    float width=texture.width/3f,height=texture.height/2f;
                    playerCueIconSprites[index]=Sprite.Create(texture,new Rect(index%3*width,(1-index/3)*height,width,height),new Vector2(.5f,.5f));
                }
            }
            var image=Box(name,parent,x,y,size,size,Color.white);image.sprite=playerCueIconSprites[index];image.preserveAspect=true;return image;
        }
        void PlayerCueGrade(Transform parent,string grade,float x,float y,float size,string label="CueGrade")
        {
            PlayerCueIcon("GradeWreath",parent,0,x,y,size);
            Text(label,parent,grade,x+size*.15f,y+size*.15f,size*.7f,size*.7f,size*.48f,Yellow);
        }
        static Sprite PlayerCueActionSprite(bool enabled)
        {
            int index=enabled?0:1;
            if(!playerCueActionSprites[index]){
                var texture=Resources.Load<Texture2D>("Menu/PlayerInfo/CueButtons");
                if(texture){
                    float sx=texture.width/1619f,sy=texture.height/972f;
                    playerCueActionSprites[index]=Sprite.Create(texture,new Rect(22*sx,(enabled?582:98)*sy,1576*sx,272*sy),new Vector2(.5f,.5f));
                }
            }
            return playerCueActionSprites[index];
        }
    }
}
