using Assets.Scripts.Sight.Surface.Pavilion;
using DG.Tweening;
using UnityEngine;

namespace Assets.Scripts.Often
{
    public static class HudCoinFlight
    {
        public static Vector3 Project(Camera camera,Vector2 screen,float depth)
            =>camera.ScreenToWorldPoint(new Vector3(screen.x,screen.y,depth));

        public static Tween Move(Transform coin,int side,Transform fallback,float duration,Camera view=null)
        {
            MatchHudView hud=null;
            foreach(var candidate in Object.FindObjectsByType<MatchHudView>(FindObjectsSortMode.None))
                if(candidate.gameObject.scene==coin.gameObject.scene&&candidate.isActiveAndEnabled){hud=candidate;break;}
            var camera=view?view:Camera.main;
            var start=coin.position;
            float depth=camera?camera.WorldToScreenPoint(start).z:0;
            return DOVirtual.Float(0,1,duration,progress=>{
                if(!coin)return;
                Vector3 destination=fallback?fallback.position:start;
                if(camera&&hud&&hud.TryGetScoreCoinScreenPoint(side,out var screen))
                    destination=Project(camera,screen,depth);
                coin.position=Vector3.LerpUnclamped(start,destination,progress);
            }).SetTarget(coin);
        }
    }
}
