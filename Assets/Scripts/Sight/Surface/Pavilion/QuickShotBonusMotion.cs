using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Pavilion
{
    // Bonus label only; the regular score coin animation already includes this bonus.
    // No separate coin flight, scoring, wallet mutation, input or colliders.
    public sealed class QuickShotBonusMotion : MonoBehaviour
    {
        RectTransform titleRect;
        CanvasGroup titleAlpha;
        TMP_Text amount;
        MatchHudView owner;
        Vector2 origin;
        float elapsed=3;
        public long Bonus {get;private set;}
        public bool IsShowing=>elapsed<2;
        public static QuickShotBonusMotion Install(RectTransform hud,MatchHudView view)
        {
            var go=new GameObject("Quick Shot Bonus",typeof(RectTransform),typeof(QuickShotBonusMotion));
            go.layer=hud.gameObject.layer;go.transform.SetParent(hud,false);
            var r=(RectTransform)go.transform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
            var v=go.GetComponent<QuickShotBonusMotion>();v.owner=view;
            v.titleRect=Child("Bonus Title",go.transform,new Vector2(460,120));
            v.titleAlpha=v.titleRect.gameObject.AddComponent<CanvasGroup>();v.titleAlpha.alpha=0;v.titleAlpha.blocksRaycasts=false;v.titleAlpha.interactable=false;
            var art=Child("Quick Shot Artwork",v.titleRect,new Vector2(255,85));art.anchorMin=art.anchorMax=Vector2.one*.5f;art.anchoredPosition=new Vector2(-95,5);
            var image=art.gameObject.AddComponent<RawImage>();image.texture=Resources.Load<Texture2D>("Gameplay/MatchHud/QuickShot");image.raycastTarget=false;
            v.amount=Text("Extra Coins",v.titleRect,new Vector2(145,14),new Vector2(240,80),56);
            var sub=Text("Bonus Rate",v.titleRect,new Vector2(100,-42),new Vector2(250,30),21);sub.text="+20% 보너스";
            return v;
        }
        static RectTransform Child(string name,Transform parent,Vector2 size)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;r.gameObject.layer=parent.gameObject.layer;
            r.SetParent(parent,false);r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=Vector2.one*.5f;r.sizeDelta=size;return r;
        }
        static TMP_Text Text(string name,Transform parent,Vector2 position,Vector2 size,float fontSize)
        {
            var r=Child(name,parent,size);r.anchorMin=r.anchorMax=Vector2.one*.5f;r.anchoredPosition=position;
            var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=Resources.Load<TMP_FontAsset>("Common/Fonts/Asset/NanumBarunGothic SDF");
            t.fontSize=fontSize;t.fontSizeMax=fontSize;t.fontSizeMin=18;t.enableAutoSizing=true;t.fontStyle=FontStyles.Bold|FontStyles.Italic;
            t.color=new Color32(255,213,91,255);t.enableVertexGradient=true;
            t.colorGradient=new VertexGradient(new Color(1,.98f,.77f),new Color(1,.98f,.77f),new Color(1,.58f,.08f),new Color(1,.58f,.08f));
            t.alignment=TextAlignmentOptions.Center;t.textWrappingMode=TextWrappingModes.NoWrap;t.raycastTarget=false;
            var shadow=r.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(.08f,.015f,0,.95f);shadow.effectDistance=new Vector2(2,-3);
            return t;
        }
        public void Show(int side,long bonus)
        {
            if(bonus<=0)return;
            Bonus=bonus;amount.text="+"+bonus.ToString("N0",CultureInfo.InvariantCulture);
            origin=new Vector2(side==0?440:1120,250);
            elapsed=0;titleAlpha.alpha=0;titleRect.localScale=Vector3.one*1.55f;
            titleRect.anchoredPosition=new Vector2(origin.x,-origin.y);
            transform.SetAsLastSibling();
        }
        void Update()
        {
            if(!owner || !owner.isActiveAndEnabled){Hide();return;}
            if(elapsed>=2)return;
            Sample(elapsed+Time.unscaledDeltaTime);
        }
        public void Sample(float time)
        {
            elapsed=Mathf.Clamp(time,0,2);
            float enter=1-Mathf.Pow(1-Mathf.Clamp01(elapsed/.18f),3);
            titleRect.localScale=Vector3.one*Mathf.Lerp(1.55f,1,enter);
            titleRect.anchoredPosition=new Vector2(origin.x,-origin.y+Mathf.SmoothStep(0,18,Mathf.Clamp01((elapsed-.85f)/.8f)));
            titleAlpha.alpha=Mathf.Clamp01(elapsed/.09f)*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01((elapsed-1.3f)/.5f)));
        }
        public void Hide(){elapsed=3;if(titleAlpha)titleAlpha.alpha=0;}
        void OnDisable(){Hide();}
    }

}
