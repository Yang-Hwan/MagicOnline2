using Assets.Scripts.Often;
using System.Collections;
using System.Linq;
using Assets.Scripts.Exert.Network;
using Assets.Scripts.Prack.BackSys.GameData;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Pavilion
{
    public sealed class MatchEquipmentChat : MonoBehaviour
    {
        static readonly Color Ink = new Color32(12, 18, 26, 255);
        static readonly Color Gold = new Color32(255, 201, 45, 255);
        PunNetwork network;
        TMP_FontAsset font;
        Sprite rounded;
        Material chatTextMaterial;
        const float MenuScale = 1.4f;
        const float BubbleScale = 1.2f;
        RectTransform popup, ownAvatar, opponentAvatar;
        TMP_Text selfMessage, otherMessage, status;
        float selfUntil, otherUntil;
        Coroutine selection;
        Button avatarButton, opponentButton, ownTimeButton;
        MatchPlayerInfoWindow playerInfo;
        string displayedMatch;
        RectTransform Panel => (RectTransform)transform;

        public void Initialize(PunNetwork value)
        {
            network = value;
            displayedMatch = network.LegacyMatchId;
            font = Resources.Load<TMP_FontAsset>("Common/Fonts/Asset/NanumBarunGothic SDF");
            rounded = CreateRoundedSprite();
            ownAvatar = (RectTransform)transform.Find("PlayerBoxs/PlayerSelf/Avatar");
            opponentAvatar = (RectTransform)transform.Find("PlayerBoxs/PlayerOther/Avatar");
            playerInfo=gameObject.AddComponent<MatchPlayerInfoWindow>(); playerInfo.Initialize(network);
            avatarButton=Bind(ownAvatar,ShowSelfInformation);
            opponentButton=Bind(opponentAvatar,ShowOtherInformation);
            // Bind the fixed track, not the shrinking fill, so it stays clickable near timeout.
            ownTimeButton=Bind((RectTransform)transform.Find("PlayerBoxs/PlayerSelf/TimeInning"),Toggle);
            // Only our own countdown opens the equipped-message chooser.
            selfMessage = Bubble("SelfChat", true);
            otherMessage = Bubble("OtherChat", false);
            network.EquippedMessageReceived += Receive;
        }

        void Toggle()
        {
            playerInfo.Close();
            if (popup) Close();
            else Open();
        }
        void ShowSelfInformation() { Close(); playerInfo.Open(network.LegacyLocalSeat); }
        void ShowOtherInformation() { Close(); playerInfo.Open(1-network.LegacyLocalSeat); }
        static Button Bind(RectTransform rect,UnityEngine.Events.UnityAction action)
        {
            var image=rect.GetComponent<Image>();
            if(!image) { image=rect.gameObject.AddComponent<Image>(); image.color=Color.clear; }
            image.raycastTarget=true;
            var button=rect.GetComponent<Button>() ?? rect.gameObject.AddComponent<Button>();
            button.targetGraphic=image; button.transition=Selectable.Transition.None; button.onClick.AddListener(action);
            return button;
        }

        // Use avatar geometry in the HUD's local space, including Canvas scaling.
        void Place(RectTransform box, RectTransform avatar, bool left)
        {
            var bottom = Panel.InverseTransformPoint(avatar.TransformPoint(new Vector2(avatar.rect.center.x, avatar.rect.yMin)));
            float x = left ? bottom.x - 28 : bottom.x - box.rect.width + 28;
            box.anchorMin = box.anchorMax = Panel.pivot;
            box.pivot = new Vector2(0, 1);
            box.anchoredPosition = new Vector2(Mathf.Clamp(x, Panel.rect.xMin + 6, Panel.rect.xMax - box.rect.width - 6), bottom.y - 10);
        }

        TMP_Text Bubble(string name, bool self)
        {
            var root = Rect(name, transform, 0, 0, 200 * BubbleScale, 54 * BubbleScale);
            var tail = Rect("Tail", root, 0, 0, 18 * BubbleScale, 18 * BubbleScale);
            tail.anchorMin = tail.anchorMax = new Vector2(self ? 0 : 1, 1);
            tail.pivot = Vector2.one * .5f;
            tail.anchoredPosition = new Vector2(self ? 28 * BubbleScale : -28 * BubbleScale, -2);
            tail.localRotation = Quaternion.Euler(0, 0, 45);
            Fill(tail, Color.white, false, false);
            var face = Rect("Face", root, 0, 0, 0, 0);
            Stretch(face, 0); Fill(face, Color.white, false);
            var label = Label(Rect("Text", root, 0, 0, 0, 0), "", 30, Color.black);
            Stretch(label.rectTransform, 9 * BubbleScale);
            label.enableAutoSizing = false; label.fontSize = 30;
            root.gameObject.SetActive(false);
            return label;
        }

        void Open()
        {
            Close();
            if (!network || !network.HasLegacyMatch || network.MatchEquipment == null) return;
            var profile = network.MatchEquipment.Players[network.LegacyLocalSeat];
            DrawPacks(profile);
        }

        void DrawPacks(MatchEquipmentProfile profile)
        {
            var packs = profile.MessagePacks;
            if ((packs == null || packs.Length == 0) && profile.Messages.Length > 0)
                packs = new[] { new MatchMessagePack { Name = "보유 메시지", Indices = Enumerable.Range(0, profile.Messages.Length).ToArray() } };
            int count = Mathf.Min(MatchMessagePack.MaximumEquipped,packs?.Length ?? 0);
            int columns = Mathf.Max(1,count);
            const int rows = 6;
            float width = Mathf.Min(244 * MenuScale, (Panel.rect.width - 36) / columns - 8);
            float height = (52 + rows * 45) * MenuScale;
            float outerWidth = count == 0 ? 330 : 24 + count * (width + 8);
            popup = Rect("EquippedChatMenu", transform, 0, 0, outerWidth, height + 28);
            Fill(popup, Ink);
            Assets.Scripts.Often.ModalBackdrop.Create(popup,Close).gameObject.name="EquippedChatMenu Backdrop";
            Place(popup, ownAvatar, true);
            for (int i = 0; i < count; i++)
                Card(packs[i], profile.Messages, i, width, height);
            if (count == 0) Label(Rect("Empty", popup, 10, 10, outerWidth - 20, height), "장착한 메시지가 없습니다.", 23, Color.white);
        }

        void Card(MatchMessagePack pack, string[] messages, int column, float width, float height)
        {
            var card = Rect("Pack" + column, popup, 16 + column * (width + 8), 14, width, height);
            Fill(card, Color.white);
            var title = Label(Rect("Name", card, 14, 3, width - 28, 41 * MenuScale), pack.Name, 34, Color.black);
            title.fontStyle = FontStyles.Bold;
            title.alignment = TextAlignmentOptions.MidlineLeft;
            Fill(Rect("Divider", card, 14, 44 * MenuScale, width - 28, 2), new Color32(203, 205, 211, 255), false, false);
            var viewport = Rect("Rows", card, 6, 48 * MenuScale, width - 12, height - 52 * MenuScale);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Content", viewport, 0, 0, width - 12, pack.Indices.Length * 45 * MenuScale);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = content; scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30;
            for (int i = 0; i < pack.Indices.Length; i++)
            {
                int index = pack.Indices[i];
                var row = Rect("Entry" + index, content, 0, 45 * MenuScale * i, width - 12, 43 * MenuScale);
                var bg = Fill(row, Color.white);
                var label = Label(Rect("Label", row, 8, 0, width - 28, 43 * MenuScale), messages[index], 31, Color.black);
                label.alignment = TextAlignmentOptions.MidlineLeft;
                var button = row.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.onClick.AddListener(() => { if (selection == null) selection = StartCoroutine(Send(index, bg)); });
            }
        }

        IEnumerator Send(int index, Image row)
        {
            row.color = Gold;
            yield return new WaitForSecondsRealtime(.15f);
            selection = null;
            if (network && network.SendEquippedMessage(index)) Close();
            else
            {
                row.color = Color.white;
                if (!status)
                {
                    var strip = Rect("Status", popup, 0, popup.rect.height, popup.rect.width, 34);
                    Fill(strip, Ink);
                    status = Label(Rect("Text", strip, 0, 0, strip.rect.width, 34), "잠시 후 다시 보내 주세요.", 18, Color.white);
                }
            }
        }

        void Receive(int seat, string message)
        {
            if (!isActiveAndEnabled) return;
            bool self = seat == network.LegacyLocalSeat;
            var label = self ? selfMessage : otherMessage;
            var box = (RectTransform)label.transform.parent;
            label.text = message;
            GameAudio.Play(SoundCue.Chat, .5f);
            float width = Mathf.Clamp(label.GetPreferredValues(message).x + 40 * BubbleScale, 125 * BubbleScale, Mathf.Min(420 * BubbleScale, Panel.rect.width - 16));
            box.sizeDelta = new Vector2(width, Mathf.Max(54 * BubbleScale, label.GetPreferredValues(message, width - 18 * BubbleScale, Mathf.Infinity).y + 20 * BubbleScale));
            Place(box, self ? ownAvatar : opponentAvatar, self);
            box.gameObject.SetActive(true);
            if (self) selfUntil = Time.unscaledTime + 3; else otherUntil = Time.unscaledTime + 3;
        }

        void Update()
        {
            if (displayedMatch != network?.LegacyMatchId)
            {
                displayedMatch = network?.LegacyMatchId;
                Clear();
            }
            if (selfMessage && Time.unscaledTime > selfUntil) selfMessage.transform.parent.gameObject.SetActive(false);
            if (otherMessage && Time.unscaledTime > otherUntil) otherMessage.transform.parent.gameObject.SetActive(false);
            if (popup && (!network || !network.HasLegacyMatch)) Close();
        }

        void Close()
        {
            if (selection != null) { StopCoroutine(selection); selection = null; }
            if (popup) { popup.gameObject.SetActive(false); Destroy(popup.gameObject); popup = null; }
            status = null;
        }
        void Clear()
        {
            Close();
            if(playerInfo) playerInfo.Close();
            if (selfMessage) selfMessage.transform.parent.gameObject.SetActive(false);
            if (otherMessage) otherMessage.transform.parent.gameObject.SetActive(false);
        }
        void OnDisable() => Clear();
        static Sprite CreateRoundedSprite()
        {
            const int size = 32, radius = 12;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Abs(x + .5f - size / 2) - (size / 2 - radius));
                    float dy = Mathf.Max(0, Mathf.Abs(y + .5f - size / 2) - (size / 2 - radius));
                    byte alpha = (byte)(255 * Mathf.Clamp01(radius + .5f - Mathf.Sqrt(dx * dx + dy * dy)));
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            texture.SetPixels32(pixels); texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
        }
        Image Fill(RectTransform rect, Color color, bool raycast = true, bool curved = true)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color; image.raycastTarget = raycast;
            if (curved) { image.sprite = rounded; image.type = Image.Type.Sliced; }
            return image;
        }
        TMP_Text Label(RectTransform root, string value, int size, Color color)
        {
            var text = root.gameObject.AddComponent<TextMeshProUGUI>(); text.font = font;
            text.text = value; text.richText = false; text.alignment = TextAlignmentOptions.Center;
            text.color = color; text.raycastTarget = false; text.enableAutoSizing = true; text.fontSizeMin = Mathf.Min(21, size); text.fontSizeMax = size; text.fontSize = size;
            text.fontSharedMaterial = ChatTextMaterial();
            return text;
        }
        Material ChatTextMaterial()
        {
            if (chatTextMaterial) return chatTextMaterial;
            // The HUD font preset has a heavy offset underlay and outline. On a white
            // speech bubble these merge the glyphs; keep a dedicated clean SDF material.
            chatTextMaterial = new Material(font.material) { name = "Chat crisp text" };
            chatTextMaterial.DisableKeyword("UNDERLAY_ON");
            chatTextMaterial.DisableKeyword("UNDERLAY_INNER");
            chatTextMaterial.DisableKeyword("GLOW_ON");
            chatTextMaterial.DisableKeyword("BEVEL_ON");
            chatTextMaterial.SetFloat("_OutlineWidth", 0);
            chatTextMaterial.SetFloat("_OutlineSoftness", 0);
            chatTextMaterial.SetFloat("_FaceDilate", 0);
            // ModalSurface removes synthetic Bold and face dilation. Strengthen the
            // normal glyph weight so small Korean strokes retain a solid black core.
            chatTextMaterial.SetFloat("_WeightNormal", .5f);
            chatTextMaterial.SetFloat("_WeightBold", .5f);
            chatTextMaterial.SetFloat("_Sharpness", .35f);
            chatTextMaterial.SetColor("_FaceColor", Color.white);
            return chatTextMaterial;
        }
        static void Stretch(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * inset; rect.offsetMax = -Vector2.one * inset;
        }
        static RectTransform Rect(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height);
            return rect;
        }
        void OnDestroy()
        {
            if (avatarButton) avatarButton.onClick.RemoveListener(ShowSelfInformation);
            if (opponentButton) opponentButton.onClick.RemoveListener(ShowOtherInformation);
            if (ownTimeButton) ownTimeButton.onClick.RemoveListener(Toggle);

            if (network) network.EquippedMessageReceived -= Receive;
            if (chatTextMaterial) Destroy(chatTextMaterial);
            if (rounded) { Destroy(rounded.texture); Destroy(rounded); }
        }
    }
}
