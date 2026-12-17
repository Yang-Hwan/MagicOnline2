using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Often;
using Assets.Scripts.Sight.Surface.Consist;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Come
{
    // Positions are measured in the approved 1672 x 941 artwork. The entire view
    // scales together so hit targets and native text stay aligned at every aspect ratio.
    public sealed class StarryLoginView : MonoBehaviour
    {
        const float Width = 1672, Height = 941;
        RectTransform root;
        TMP_InputField id, password;
        Button login, register;
        public Button NaverButton { get; private set; }
        public Button GoogleButton { get; private set; }
        bool naverAvailable, googleAvailable, idle = true;
        CanvasGroup inputGroup;
        RectTransform busyOverlay, busyPulse;
        TMP_Text busyMessage;
        bool busy;

        public static bool Apply(PnlLogin owner, TMP_InputField id, TMP_InputField password,
            Button login, Button register, TextMeshProUGUI message, string previewMethod = null)
        {
            var texture = Resources.Load<Texture2D>("Login/StarrySky");
            if (!texture) { Debug.LogError("Login background is missing."); return false; }
            var root = (RectTransform)owner.transform;
            var view = owner.gameObject.AddComponent<StarryLoginView>();
            view.root = root; view.id = id; view.password = password;
            view.login = login; view.register = register;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f, .5f);
            root.anchoredPosition = Vector2.zero;
            root.sizeDelta = new Vector2(Width, Height);
            var plate = new GameObject("StarryNightBackplate", typeof(RectTransform), typeof(RawImage));
            plate.transform.SetParent(root, false); plate.transform.SetAsFirstSibling();
            var art = plate.GetComponent<RawImage>(); art.texture = texture; art.raycastTarget = false;
            Place(plate.GetComponent<RectTransform>(), 0, 0, Width, Height);

            var atlas = Resources.Load<Texture2D>("Login/SocialLoginBackplate");
            var font = id.fontAsset;
            view.guest = root.Find("BtnGuest").GetComponent<Button>();
            view.GoogleButton = NewButton(root,font,"Google Login",558,327,556,80,"Google로 시작하기",Ink,35);
            view.NaverButton = NewButton(root,font,"Naver Login",558,422,556,80,"네이버로 시작하기",Color.white,35);
            Skin(view.GoogleButton,atlas,877,498,473,81,125);
            Skin(view.NaverButton,atlas,877,404,473,80,125);
            foreach(var button in new[]{view.GoogleButton,view.NaverButton})
                Stretch(button.GetComponentInChildren<TMP_Text>().rectTransform,128,28);
            Action(view.guest,558,527,556,81,"바로 시작하기  >>",Ink,38);
            Skin(view.guest,atlas,326,588,473,81);
            Action(register,598,620,476,66,"<u>기존 계정 로그인</u>",Color.white,30);
            register.onClick.AddListener(()=>view.ShowCredentials(true));
            view.SetSocialAvailability(false,false);
            root.Find("BtnLoginTemp").gameObject.SetActive(false);
            root.Find("BtnLoginTemp2").gameObject.SetActive(false);
            var last = previewMethod ?? PlayerPrefs.GetString(RecentKey);
            Button recent = last=="google" ? view.GoogleButton : last=="naver" ? view.NaverButton :
                last=="guest" ? view.guest : last=="password" ? register : null;
            if(recent)
            {
                var badge = Capsule(recent.transform,"Recent",recent==register?357:431,recent==register?13:-16,132,38,Color.white);
                var fill = Capsule(badge,"Blue",2,2,128,34,new Color(.03f,.33f,.85f));
                Label(fill,font,"Caption","최근 로그인",0,0,128,34,21,Color.white);
            }
            view.message = message;
            message.transform.SetParent(root, false);
            Place(message.rectTransform, 310, 701, 1052, 68);
            message.text = ""; message.enableAutoSizing = true;
            message.fontSizeMin = 18; message.fontSizeMax = 24;
            message.alignment = TextAlignmentOptions.Center; message.color = new Color(1, .85f, .55f);
            message.raycastTarget = false;
            view.BuildCredentials(atlas);
            view.Resize();
            return true;
        }

        static readonly Color Ink = new Color(.025f,.03f,.07f);
        static string RecentKey => "MagicCushion.RecentLogin."+GameApiClient.BaseUrl;
        public static void Remember(string method)
        {
            PlayerPrefs.SetString(RecentKey,method);
            PlayerPrefs.Save();
        }
        RectTransform popup, card;
        TMP_Text message;
        Button guest, reveal, remember;
        public bool AutoLogin {get; private set;}

        static RectTransform Capsule(Transform parent,string name,float x,float y,float w,float h,Color color)
        {
            var shape=new GameObject(name,typeof(RectTransform),typeof(ArenaRoundedGraphic)).GetComponent<ArenaRoundedGraphic>();
            shape.transform.SetParent(parent,false);
            Place(shape.rectTransform,x,y,w,h);
            shape.Radius=h*.5f;
            shape.color=color;
            shape.raycastTarget=false;
            return shape.rectTransform;
        }

        static RectTransform Box(Transform parent,string name,float x,float y,float w,float h,Color color)
        {
            var rect = new GameObject(name,typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            Place(rect,x,y,w,h);
            var image=rect.GetComponent<Image>();
            image.color=color; image.raycastTarget=false;
            return rect;
        }

        // Reuse the original button and field artwork without its surrounding two-column panel.
        static void Skin(Selectable control,Texture2D atlas,float x,float y,float width,float height,float iconWidth=0)
        {
            var rect=(RectTransform)control.transform;
            float icon=iconWidth*rect.sizeDelta.y/height;
            if(icon>0) Slice(x,iconWidth,0,icon);
            Slice(x+iconWidth,width-iconWidth,icon,rect.sizeDelta.x-icon);
            void Slice(float source,float span,float offset,float size)
            {
                var art=new GameObject(control.name+" Art",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                art.transform.SetParent(rect.parent,false);
                art.transform.SetSiblingIndex(rect.GetSiblingIndex());
                Place(art.rectTransform,rect.anchoredPosition.x+offset,-rect.anchoredPosition.y,size,rect.sizeDelta.y);
                art.texture=atlas; art.raycastTarget=false;
                art.uvRect=new Rect(source/Width,1-(y+height)/Height,span/Width,height/Height);
            }
        }

        void BuildCredentials(Texture2D atlas)
        {
            var font=id.fontAsset;
            popup=new GameObject("Credentials",typeof(RectTransform)).GetComponent<RectTransform>();
            popup.SetParent(root,false); Stretch(popup);
            var shade=Box(popup,"Shade",0,0,Width,Height,Color.black);
            card=Box(popup,"Card",503,187,666,567,new Color(.39f,.46f,.97f));
            Box(card,"Surface",3,3,660,561,new Color(.025f,.05f,.14f));
            ModalBackdrop.Attach(shade.GetComponent<Image>(),card,()=>ShowCredentials(false));
            Stretch(shade);
            Label(card,font,"Title","기존 계정 로그인",30,24,606,62,39,Color.white);
            id.transform.SetParent(card,false); password.transform.SetParent(card,false);
            Input(id,55,108,556,79,"아이디");
            Input(password,55,207,556,79,"비밀번호");
            Skin(id,atlas,329,404,469,73);
            Skin(password,atlas,329,492,469,73);
            id.characterLimit=32; password.characterLimit=128;
            password.contentType=TMP_InputField.ContentType.Password;
            Stretch(password.textViewport,113,108);
            reveal=NewButton(card,font,"Reveal",505,208,105,77,"보기",Color.white,24);
            reveal.onClick.AddListener(()=>Mask(password.inputType!=TMP_InputField.InputType.Password));
            remember=NewButton(card,font,"Remember",49,300,254,64,"",Color.white,26);
            remember.onClick.AddListener(()=>SetRemember(!AutoLogin));
            login.transform.SetParent(card,false);
            Action(login,55,389,556,85,"로그인",Ink,37);
            Skin(login,atlas,326,588,473,81);
            popup.gameObject.SetActive(false);
        }

        void SetRemember(bool value)
        {
            AutoLogin=value;
            remember.GetComponentInChildren<TMP_Text>(true).text=value ? "자동 로그인  <color=#FFDF36>ON</color>" : "자동 로그인  OFF";
        }

        void Mask(bool mask)
        {
            password.inputType=mask ? TMP_InputField.InputType.Password : TMP_InputField.InputType.Standard;
            password.ForceLabelUpdate();
            reveal.GetComponentInChildren<TMP_Text>(true).text=mask?"보기":"숨김";
        }

        void ShowCredentials(bool open)
        {
            if(busy || root.Find("SocialVerification")) return;
            popup.gameObject.SetActive(open);
            SetSocialInteractable(idle);
            message.text="";
            message.transform.SetParent(open?card:root,false);
            if(open) Place(message.rectTransform,30,481,606,72);
            else Place(message.rectTransform,310,701,1052,68);
            password.text="";
            Mask(true);
            SetRemember(GameApiClient.AutoLoginPreferred);
            if(Application.isPlaying && UnityEngine.EventSystems.EventSystem.current)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }

        static TMP_Text Label(Transform parent, TMP_FontAsset font, string name, string text,
            float x, float y, float w, float h, float size, Color color)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            var label = obj.GetComponent<TextMeshProUGUI>(); label.font = font; label.text = text;
            label.fontSize = size; label.fontStyle = FontStyles.Bold; label.color = color;
            label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
            Place(label.rectTransform, x, y, w, h);
            return label;
        }

        static Button NewButton(Transform parent,TMP_FontAsset font,string name,float x,float y,float w,float h,string text,Color color,float size)
        {
            var obj=new GameObject(name,typeof(RectTransform),typeof(Image),typeof(Button));
            obj.transform.SetParent(parent,false);
            Label(obj.transform,font,"Label",text,0,0,w,h,size,color);
            var button=obj.GetComponent<Button>();
            Action(button,x,y,w,h,text,color,size);
            return button;
        }

        public void SetSocialAvailability(bool naver, bool google)
        {
            naverAvailable = naver; googleAvailable = google;
            SetSocialInteractable(idle);
        }
        public void SetSocialInteractable(bool interactable)
        {
            idle = interactable;
            bool available = idle && (!popup || !popup.gameObject.activeSelf);
            guest.interactable=register.interactable=available;
            if (NaverButton) NaverButton.interactable = available && naverAvailable;
            if (GoogleButton) GoogleButton.interactable = available && googleAvailable;
        }
        public void SetBusy(bool value)
        {
            busy=value;
            if(!inputGroup)
            {
                inputGroup=root.GetComponent<CanvasGroup>();
                if(!inputGroup)inputGroup=root.gameObject.AddComponent<CanvasGroup>();
            }
            inputGroup.interactable=!value;inputGroup.blocksRaycasts=true;
            if(value)
            {
                id.DeactivateInputField();password.DeactivateInputField();
                UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
                if(!busyOverlay)
                {
                    busyOverlay=new GameObject("LoginBusyOverlay",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster),typeof(Image)).GetComponent<RectTransform>();
                    busyOverlay.SetParent(root,false);Place(busyOverlay,0,0,Width,Height);
                    var overlayCanvas=busyOverlay.GetComponent<Canvas>();overlayCanvas.overrideSorting=true;overlayCanvas.sortingOrder=32760;
                    var shade=busyOverlay.GetComponent<Image>();shade.color=new Color(0,0,0,.65f);shade.raycastTarget=true;
                    var card=new GameObject("ProgressCard",typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>();
                    card.SetParent(busyOverlay,false);Place(card,506,360,660,216);
                    card.GetComponent<Image>().color=new Color(.035f,.055f,.14f,1);
                    Label(card,id.fontAsset,"ProgressTitle","로그인 중입니다",30,22,600,55,35,Color.white);
                    busyMessage=Label(card,id.fontAsset,"ProgressMessage","잠시만 기다려 주세요.",30,89,600,54,24,new Color(.82f,.86f,1));
                    busyMessage.fontStyle=FontStyles.Normal;
                    var track=new GameObject("ProgressTrack",typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>();
                    track.SetParent(card,false);Place(track,80,179,500,5);track.GetComponent<Image>().color=new Color(.25f,.3f,.47f);
                    busyPulse=new GameObject("ProgressPulse",typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>();
                    busyPulse.SetParent(track,false);Place(busyPulse,0,0,120,5);busyPulse.GetComponent<Image>().color=new Color(1,.88f,.15f);
                }
                busyOverlay.SetAsLastSibling();
                busyOverlay.gameObject.SetActive(true);
            }
            else if(busyOverlay)busyOverlay.gameObject.SetActive(false);
        }
        public void SetBusyMessage(string message)
        {
            if(busyMessage)busyMessage.text=message+"\n잠시만 기다려 주세요.";
        }

        static void Place(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h); rect.localScale = Vector3.one;
        }
        static void Stretch(RectTransform rect, float left = 0, float right = 0)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, 0); rect.offsetMax = new Vector2(-right, 0);
            rect.localScale = Vector3.one;
        }
        static void Input(TMP_InputField field, float x, float y, float w, float h, string placeholder)
        {
            Place((RectTransform)field.transform, x, y, w, h);
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.transition = Selectable.Transition.None;
            var image = field.GetComponent<Image>(); image.sprite = null; image.color = Color.clear;
            image.raycastTarget = true;
            Stretch(field.textViewport, 113, 18);
            Stretch(field.textComponent.rectTransform);
            field.textComponent.fontSize = 27; field.textComponent.enableAutoSizing = false;
            field.textComponent.color = Color.white; field.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
            field.textComponent.fontStyle = FontStyles.Normal;
            field.caretColor = Color.white; field.customCaretColor = true;
            field.selectionColor = new Color(.35f, .5f, 1, .45f);
            if (field.placeholder is TMP_Text hint)
            {
                Stretch(hint.rectTransform); hint.text = placeholder;
                hint.fontSize = 27; hint.enableAutoSizing = false; hint.fontStyle = FontStyles.Normal;
                hint.color = new Color(.7f, .75f, .88f); hint.alignment = TextAlignmentOptions.MidlineLeft;
            }
        }
        static void Action(Button button, float x, float y, float w, float h, string label, Color color, float size)
        {
            Place((RectTransform)button.transform, x, y, w, h);
            var image = button.GetComponent<Image>(); image.sprite = null; image.color = Color.white;
            button.transition = Selectable.Transition.ColorTint;
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = Color.clear; colors.highlightedColor = new Color(1, 1, 1, .12f);
            colors.selectedColor = new Color(1, 1, 1, .18f); colors.pressedColor = new Color(0, 0, 0, .3f);
            colors.disabledColor = new Color(0, 0, 0, .5f); colors.fadeDuration = .1f; button.colors = colors;
            var text = button.GetComponentInChildren<TMP_Text>(true);
            Stretch(text.rectTransform, 12, 12); text.text = label;
            text.fontSize = size; text.enableAutoSizing = false; text.fontStyle = FontStyles.Bold;
            text.color = color; text.alignment = TextAlignmentOptions.Center; text.raycastTarget = false;
        }
        void Resize()
        {
            if (!root || !(root.parent is RectTransform parent)) return;
            float scale = Mathf.Min(parent.rect.width / Width, parent.rect.height / Height);
            root.localScale = Vector3.one * scale;
        }
        void LateUpdate()
        {
            Resize();
            if(busy&&busyPulse)busyPulse.anchoredPosition=new Vector2(Mathf.PingPong(Time.unscaledTime*220,380),0);
        }
        void Update()
        {
            if (busy || root.Find("SocialVerification")) return;
            if (popup.gameObject.activeSelf && UnityEngine.Input.GetKeyDown(KeyCode.Escape)) { ShowCredentials(false); return; }
            if (!InputKeyTab()) return;
            var order = popup.gameObject.activeSelf ? new Selectable[]{id,password,reveal,remember,login}
                : new Selectable[]{GoogleButton,NaverButton,guest,register};
            var selected = UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
            int index = System.Array.FindIndex(order, item => item && item.gameObject == selected);
            int direction = UnityEngine.Input.GetKey(KeyCode.LeftShift) || UnityEngine.Input.GetKey(KeyCode.RightShift) ? -1 : 1;
            for (int i = 0; i < order.Length; i++)
            {
                index = (index + direction + order.Length) % order.Length;
                if (order[index] && order[index].IsActive() && order[index].IsInteractable()) { order[index].Select(); break; }
            }
        }
        static bool InputKeyTab() => UnityEngine.Input.GetKeyDown(KeyCode.Tab);
    }
}
