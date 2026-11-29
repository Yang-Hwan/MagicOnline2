using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Often
{
    public sealed class OpponentArrivalNotice : MonoBehaviour
    {
        public const float Duration = 1.5f;
        RectTransform content, flare, trail;
        CanvasGroup group;
        Image shade;
        TMP_Text badge, headline, subtitle;
        bool? opponentPresent;

        public void Build()
        {
            var backdrop = Node("Practice dimmer", transform, Vector2.zero, Vector2.zero);
            backdrop.anchorMin = Vector2.zero; backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            shade = backdrop.gameObject.AddComponent<Image>();
            shade.color = Color.clear; shade.raycastTarget = true;
            content = Node("Arrival banner", transform, new Vector2(0,-30), new Vector2(1440,466));
            group = content.gameObject.AddComponent<CanvasGroup>();
            var plate = Node("Gold brush artwork", content, Vector2.zero, content.sizeDelta).gameObject.AddComponent<RawImage>();
            plate.texture = Resources.Load<Texture2D>("Menu/OpponentArrival/Banner"); plate.raycastTarget = false;
            badge = Label("Badge", new Vector2(0,110), new Vector2(370,66), 39);
            badge.fontStyle = FontStyles.Bold | FontStyles.Italic;
            headline = Label("Headline", new Vector2(0,0), new Vector2(1250,125), 88);
            headline.fontStyle = FontStyles.Bold | FontStyles.Italic;
            subtitle = Label("Return information", new Vector2(0,-90), new Vector2(1120,65), 36);
            subtitle.color = new Color(1,.97f,.87f);
            Light("Progress track", content, new Vector2(0,-140), new Vector2(620,2), false,
                new Color(1,.65f,.05f,.25f));
            trail = Light("Progress light trail", content, new Vector2(-310,-140), new Vector2(1,5), false,
                new Color(1,.72f,.08f,.9f)).rectTransform;
            flare = Light("Moving golden light", content, new Vector2(-310,-140), new Vector2(108,34), true,
                new Color(1,.69f,.08f,1)).rectTransform;
            Present(0,true);
        }

        public void Present(float elapsed, bool hasOpponent)
        {
            if (!group) return;
            if (opponentPresent != hasOpponent)
            {
                opponentPresent = hasOpponent;
                badge.text = hasOpponent ? "대전 상대 입장" : "상대 입장 취소";
                headline.text = hasOpponent ? "<color=#FFFDF3>상대가</color> <color=#FFD746>입장했습니다!</color>" :
                    "<color=#FFFDF3>상대가</color> <color=#FFD746>나갔습니다.</color>";
                subtitle.text = hasOpponent ? "잠시 후 대기방으로 이동합니다" : "대전 시작을 취소하고 대기방으로 돌아갑니다";
            }
            float entrance = Mathf.Clamp01(elapsed/.22f);
            float exit = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.38f,Duration,elapsed));
            group.alpha = Mathf.SmoothStep(0,1,entrance)*exit;
            shade.color = new Color(.008f,.012f,.018f,.55f*Mathf.SmoothStep(0,1,entrance));
            float scale = elapsed<.28f ? Mathf.Lerp(.94f,1.025f,1-Mathf.Pow(1-Mathf.Clamp01(elapsed/.28f),3)) :
                Mathf.Lerp(1.025f,1,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,.48f,elapsed)));
            content.localScale = Vector3.one*scale;
            float progress = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,1.32f,elapsed));
            flare.anchoredPosition = new Vector2(Mathf.Lerp(-310,310,progress),-140);
            trail.sizeDelta = new Vector2(Mathf.Max(1,620*progress),5);
            trail.anchoredPosition = new Vector2(-310+310*progress,-140);
            flare.localScale = Vector3.one*(1+.08f*Mathf.Sin(elapsed*16));
        }

        TMP_Text Label(string name, Vector2 position, Vector2 size, float fontSize)
        {
            var text = Node(name, content, position, size).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = Resources.Load<TMP_FontAsset>("Common/Fonts/Asset/NanumBarunGothic SDF");
            text.fontSize = fontSize; text.enableAutoSizing = true;
            text.fontSizeMin = fontSize*.75f; text.fontSizeMax = fontSize;
            text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return text;
        }
        static RectTransform Node(string name, Transform parent, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false); rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
            rect.anchoredPosition = position; rect.sizeDelta = size; return rect;
        }
        static ArrivalLightGraphic Light(string name, Transform parent, Vector2 position, Vector2 size, bool glow, Color color)
        {
            var rect = Node(name,parent,position,size);
            var light = rect.gameObject.AddComponent<ArrivalLightGraphic>();
            light.Glow = glow; light.color = color; light.raycastTarget = false; return light;
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ArrivalLightGraphic : MaskableGraphic
    {
        public bool Glow;
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear(); var r = rectTransform.rect;
            if (Glow)
            {
                Disc(mesh,r.center,r.size*.5f,new Color(color.r,color.g,color.b,.28f));
                Disc(mesh,r.center,new Vector2(22,5),color);
                Disc(mesh,r.center,new Vector2(6,6),new Color(1,1,.85f,1));
            }
            else
            {
                var clear = new Color(color.r,color.g,color.b,0);
                mesh.AddVert(new Vector3(r.xMin,r.yMin),clear,Vector2.zero);
                mesh.AddVert(new Vector3(r.xMin,r.yMax),clear,Vector2.zero);
                mesh.AddVert(new Vector3(r.center.x,r.yMin),color,Vector2.zero);
                mesh.AddVert(new Vector3(r.center.x,r.yMax),color,Vector2.zero);
                mesh.AddVert(new Vector3(r.xMax,r.yMin),clear,Vector2.zero);
                mesh.AddVert(new Vector3(r.xMax,r.yMax),clear,Vector2.zero);
                mesh.AddTriangle(0,1,2);mesh.AddTriangle(2,1,3);
                mesh.AddTriangle(2,3,4);mesh.AddTriangle(4,3,5);
            }
        }
        static void Disc(VertexHelper mesh, Vector2 centre, Vector2 radius, Color c)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(centre,c,Vector2.zero);
            for(int i=0;i<=40;i++)
            {
                float angle=i*Mathf.PI*2/40;
                mesh.AddVert(centre+new Vector2(Mathf.Cos(angle)*radius.x,Mathf.Sin(angle)*radius.y),
                    new Color(c.r,c.g,c.b,0),Vector2.zero);
                if(i>0)mesh.AddTriangle(first,first+i,first+i+1);
            }
        }
    }
}
