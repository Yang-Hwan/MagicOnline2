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
            Button login, Button register, TextMeshProUGUI message)
        {
            var texture = Resources.Load<Texture2D>("Login/SocialLoginBackplate");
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

            Input(id, 330, 406, 465, 69, "아이디");
            Input(password, 330, 494, 465, 69, "비밀번호");
            password.contentType = TMP_InputField.ContentType.Password;
            id.characterLimit = 32; password.characterLimit = 128;
            Action(login, 330, 591, 465, 78, "로그인", new Color(.03f, .04f, .08f), 37);
            Action(register, 330, 685, 465, 44, "<u>회원가입</u>", new Color(.86f, .89f, 1), 27);
            var guest = root.Find("BtnGuest").GetComponent<Button>();
            Action(guest, 878, 603, 470, 68, "게스트로 시작하기", Color.white, 29);
            Label(root, id.fontAsset, "GuestNotice", "게스트 기록은 계정 연동으로 보관하세요", 878, 686, 470, 38, 21, new Color(.78f,.82f,.94f));
            view.NaverButton = SocialButton(root, id.fontAsset, "Naver Login", 406, "네이버로 시작하기", Color.white);
            view.GoogleButton = SocialButton(root, id.fontAsset, "Google Login", 500, "Google로 시작하기", new Color(.04f,.05f,.1f));
            view.SetSocialAvailability(false, false);
            root.Find("BtnLoginTemp").gameObject.SetActive(false);
            root.Find("BtnLoginTemp2").gameObject.SetActive(false);
            Label(root, id.fontAsset, "LoginHeading", "아이디 로그인", 450, 327, 235, 54, 35, Color.white);
            Label(root, id.fontAsset, "SocialHeading", "간편 로그인", 1010, 327, 205, 54, 35, Color.white);
            message.transform.SetParent(root, false);
            Place(message.rectTransform, 310, 785, 1052, 68);
            message.text = ""; message.fontSize = 24; message.enableAutoSizing = true;
            message.fontSizeMin = 18; message.fontSizeMax = 24;
            message.alignment = TextAlignmentOptions.Center; message.color = new Color(1, .85f, .55f);
            message.raycastTarget = false;
            var navigation = new Navigation { mode = Navigation.Mode.Explicit };
            navigation.selectOnDown = password; id.navigation = navigation;
            navigation.selectOnUp = id; navigation.selectOnDown = login; password.navigation = navigation;
            navigation.selectOnUp = password; navigation.selectOnDown = register; login.navigation = navigation;
            navigation.selectOnUp = login; navigation.selectOnDown = guest; register.navigation = navigation;
            navigation.selectOnUp = register; navigation.selectOnDown = id; guest.navigation = navigation;
            view.Resize();
            return true;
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

        static Button SocialButton(Transform parent, TMP_FontAsset font, string name, float y, string text, Color color)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            obj.transform.SetParent(parent, false);
            Label(obj.transform, font, "Label", text, 0, 0, 470, 78, 29, color);
            var button = obj.GetComponent<Button>();
            Action(button, 878, y, 470, 78, text, color, 29);
            var label = button.GetComponentInChildren<TMP_Text>();
            Stretch(label.rectTransform, 130, 14);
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
            if (NaverButton) NaverButton.interactable = idle && naverAvailable;
            if (GoogleButton) GoogleButton.interactable = idle && googleAvailable;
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
            Stretch(field.textViewport, 96, 18);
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
            if (busy || !InputKeyTab()) return;
            var order = new Selectable[] { id, password, login, register, NaverButton, GoogleButton, root.Find("BtnGuest").GetComponent<Button>() };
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
