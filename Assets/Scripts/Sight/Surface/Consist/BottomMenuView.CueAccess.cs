using Assets.Scripts.Often;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        void CueShopImageButton(string label, Transform parent, float x, float y, float w, float h,
            UnityAction action, bool selected=false, bool enabled=true, string name=null)
        {
            var image=Box(name??label,parent,x,y,w,h,Color.white);
            image.sprite=CueShopPresentation.ButtonSprite(selected);
            image.raycastTarget=true;
            var button=image.gameObject.AddComponent<Button>();button.targetGraphic=image;button.interactable=enabled;
            var colors=ColorBlock.defaultColorBlock;
            colors.normalColor=colors.highlightedColor=colors.selectedColor=Color.white;
            colors.pressedColor=new Color(.78f,.78f,.78f);colors.disabledColor=new Color(.55f,.55f,.55f);
            button.colors=colors;button.onClick.AddListener(action);
            bool gemPrice=label.StartsWith("◆ ",System.StringComparison.Ordinal);
            Text("Label",image.transform,gemPrice?label.Substring(2):label,gemPrice?52:12,0,gemPrice?w-76:w-24,h,Mathf.Min(29,h*.53f),selected?Color.black:Color.white);
            if(gemPrice) {
                var gem=Art("GemPriceIcon",image.transform,Resources.Load<Texture2D>("Gameplay/level-up-Jem"),(w-150)/2,(h-28)/2,35,28);
                gem.raycastTarget=false;
            }
        }
        void DrawCueAccessTabs(bool allOwned)
        {
            void Select(bool period){shopCuePeriod=period;shopCuePosition=0;DrawShopCards();}
            CueShopImageButton("기간",shopCards,516,245,320,48,()=>Select(true),shopCuePeriod);
            CueShopImageButton("무제한",shopCards,836,245,320,48,()=>Select(false),!shopCuePeriod);
            if(shopCuePeriod)
            {
                Text("MembershipPrice",shopCards,allOwned ? "선수정보의 사물함에서 장착하세요" : "월 33,000원 · S급 10종 전체 이용",340,696,992,38,30,Color.white);
                CueShopImageButton(allOwned ? "S급 전체 이용 중" : "S급 전체 사용",shopCards,456,744,760,65,ShowCueMembershipNotice,true,!allOwned);
            }
            else Text("PermanentNotice",shopCards,"한 번 구매하면 영구 보유",340,735,992,50,30,Color.white);
        }
        void ShowCueMembershipNotice() => ShowShopPurchaseNotice("S급 전체 사용",
            "월 33,000원으로 S급 전체를 이용하는 상품입니다.\n결제 서비스 연결을 준비 중입니다.",true);
    }
}
