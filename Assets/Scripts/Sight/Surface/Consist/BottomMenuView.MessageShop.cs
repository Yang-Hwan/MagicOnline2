using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        long shopMessageSelectedId;
        float shopMessagePosition;
        RectTransform shopMessageDetails;
        readonly Dictionary<long, MessageShopGraphic> shopMessageFrames = new Dictionary<long, MessageShopGraphic>();
        static readonly Color MessageMint = new Color(.3f, .95f, .76f);

        MessageShopGraphic MessagePanel(string name, Transform parent, float x, float y, float w, float h,
            Color border, Color fill, float radius = 20, float stroke = 2)
        {
            var panel = Node(name, parent, x, y, w, h).gameObject.AddComponent<MessageShopGraphic>();
            panel.Border = border; panel.Fill = fill; panel.Radius = radius; panel.Stroke = stroke;
            panel.raycastTarget = false;
            return panel;
        }

        Button MessageShopButton(string id, Transform parent, string label, float x, float y, float w, float h,
            UnityAction action, bool primary, bool enabled = true, bool owned = false)
        {
            Color border = owned ? MessageMint : primary && enabled ? Yellow : new Color(.48f, .5f, .54f);
            Color fill = owned ? new Color(.045f, .16f, .15f) : primary && enabled ? Yellow : new Color(.10f, .11f, .13f);
            MessagePanel(id + "Face", parent, x, y, w, h, border, fill, Mathf.Min(14, h * .3f));
            var button = Hit(id, parent, x, y, w, h, action);
            button.interactable = enabled;
            var text = Text(id + "Label", parent, label, x + 10, y, w - 20, h, h < 35 ? 19 : 29,
                owned ? MessageMint : primary && enabled ? Color.black : Color.white, autoSize: true);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            return button;
        }

        string MessagePersonality(ShopProductData p) => string.IsNullOrWhiteSpace(p.Personality) ? p.Name : p.Personality;

        void DrawMessageShop(ShopProductData[] items)
        {
            shopMessageFrames.Clear();
            shopMessageDetails = Node("MessageDetails", shopCards, 76, 612, Width - 152, 212);
            var pending = PendingShopPurchase();
            shopStatus.text = pending != null ? "확인이 끝나지 않은 구매가 있습니다." : items.Length == 0 ? "표시할 상품이 없습니다." : "";
            if (pending != null)
                MessageShopButton("RetryMessagePurchase", shopCards, shopBuying ? "구매 확인 중…" : "구매 결과 확인", 1168, 212, 230, 26,
                    () => PurchaseShop(pending), false, !shopBuying);
            if (items.Length == 0) { shopMessageSelectedId = 0; return; }

            const float cardWidth = 354, stride = 372, viewportWidth = 1470, cardHeight = 326;
            var viewport = Node("MessageViewport", shopCards, 101, 242, viewportWidth, cardHeight);
            var surface = viewport.gameObject.AddComponent<Image>(); surface.color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Node("MessageContent", viewport, 0, 0, Mathf.Max(viewportWidth, items.Length * stride - 18), cardHeight);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = content; scroll.horizontal = true; scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 55; scroll.decelerationRate = .1f;
            foreach (var entry in items.Select((product, index) => new { product, index }))
            {
                var p = entry.product;
                var card = Node("MessageCard" + p.Id, content, entry.index * stride, 0, cardWidth, cardHeight);
                var frame = MessagePanel("CardFrame", card, 0, 0, cardWidth, cardHeight, Color.white, new Color(.025f, .028f, .035f, .93f), 22, 3);
                shopMessageFrames.Add(p.Id, frame);
                DrawMessageFace(p, card, 95, 10, 164);
                Text("Personality", card, MessagePersonality(p), 16, 175, cardWidth - 32, 44, 33, Color.white, autoSize: true);
                if (p.PriceGem == 0)
                    Text("Price", card, "무료", 30, 220, cardWidth - 60, 32, 26, Color.white);
                else
                {
                    var gem = Art("Gem", card, plates[0], 85, 220, 36, 30); gem.uvRect = UV(new Rect(941, 16, 88, 70));
                    Text("Price", card, $"보석 {p.PriceGem:N0}", 126, 218, 195, 36, 26, Color.white, TextAlignmentOptions.MidlineLeft, true);
                }
                // The purchase hit area is separate from the card selection and shares the parent ScrollRect drag handler.
                Hit("SelectMessage" + p.Id, card, 0, 0, cardWidth, cardHeight, () => SelectMessageShopProduct(p));
                MessageShopButton("BuyMessage" + p.Id, card, p.Owned ? "보유 중" : !p.Purchasable ? "판매 중지" : "구매",
                    18, 267, cardWidth - 36, 46, () => ConfirmShopPurchase(p), true, !p.Owned && p.Purchasable && !shopBuying, p.Owned);
            }
            float overflow = Mathf.Max(0, content.sizeDelta.x - viewportWidth);
            void Move(int direction)
            {
                scroll.StopMovement();
                scroll.horizontalNormalizedPosition = overflow > 0 ? Mathf.Clamp01(scroll.horizontalNormalizedPosition + direction * stride / overflow) : 0;
            }
            if (items.Length > 4)
            {
                MessageShopButton("PreviousMessage", shopCards, "‹", 28, 362, 54, 66, () => Move(-1), false);
                MessageShopButton("NextMessage", shopCards, "›", 1590, 362, 54, 66, () => Move(1), false);
            }
            // The thumb reflects the four-card visible fraction and supports mouse/touch dragging.
            var track = Node("MessageScrollTrack", shopCards, 560, 582, 552, 12);
            MessagePanel("Track", track, 0, 3, 552, 6, new Color(.28f, .29f, .32f), new Color(.28f, .29f, .32f), 3, 0);
            var slider = track.gameObject.AddComponent<Scrollbar>(); slider.direction = Scrollbar.Direction.LeftToRight;
            var slide = Node("SlidingArea", track, 0, 0, 552, 12);
            var thumb = MessagePanel("Thumb", slide, 0, 0, 552, 12, Yellow, Yellow, 6, 0);
            Stretch(thumb.rectTransform);
            thumb.raycastTarget = true;
            slider.handleRect = thumb.rectTransform; slider.targetGraphic = thumb;
            scroll.horizontalScrollbar = slider; scroll.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            Canvas.ForceUpdateCanvases();
            scroll.horizontalNormalizedPosition = Mathf.Clamp01(shopMessagePosition);
            scroll.onValueChanged.AddListener(position => shopMessagePosition = Mathf.Clamp01(position.x));
            var selected = items.FirstOrDefault(p => p.Id == shopMessageSelectedId);
            if (selected != null) SelectMessageShopProduct(selected);
            else shopMessageSelectedId = 0;
        }

        void DrawMessageFace(ShopProductData p, Transform parent, float x, float y, float size)
        {
            var image = Art("MessageFace", parent, null, x, y, size, size); image.color = Color.clear;
            var placeholder = Text("FacePlaceholder", parent, "…", x, y, size, size, 26, Color.gray);
            // These square defaults are shipped in the player, not read from a developer-only Tools/Art directory.
            // Keep them visible if a custom server thumbnail is missing, offline or still downloading.
            var fallback = MessagePackFaceArt.Load(p.Personality, p.Name);
            if (fallback)
            {
                image.texture = fallback; image.color = Color.white;
                placeholder.gameObject.SetActive(false);
            }
            if (Application.isPlaying && !string.IsNullOrWhiteSpace(p.Thumbnail))
                StartCoroutine(LoadShopImage(p.Thumbnail, image, placeholder));
            else if (!string.IsNullOrWhiteSpace(p.Thumbnail) && !p.Thumbnail.StartsWith("/", StringComparison.Ordinal) &&
                !Uri.TryCreate(p.Thumbnail, UriKind.Absolute, out _))
            {
                var local = DailyCueArt.Load(p.Thumbnail);
                if (local) SetShopImage(local, image, placeholder);
            }
        }

        void SelectMessageShopProduct(ShopProductData p)
        {
            if (!shopMessageDetails) return;
            shopMessageSelectedId = p.Id;
            foreach (var pair in shopMessageFrames)
            {
                if (!pair.Value) continue;
                pair.Value.Border = pair.Key == p.Id ? Yellow : Color.white;
                pair.Value.Stroke = pair.Key == p.Id ? 5 : 3;
                pair.Value.SetVerticesDirty();
            }
            Clear(shopMessageDetails);
            var messages = p.Messages ?? Array.Empty<string>();
            MessagePanel("DetailPanel", shopMessageDetails, 0, 0, 1520, 212, Yellow, new Color(.02f, .024f, .03f, .92f), 22, 3);
            Text("DetailTitle", shopMessageDetails, MessagePersonality(p) + $" · 메시지 {messages.Length}종", 26, 7, 1468, 34, 25, Yellow, TextAlignmentOptions.MidlineLeft, true);
            // All messages remain visible; the normal six-message packs use two columns by three rows.
            int rows = Mathf.Max(3, (messages.Length + 1) / 2);
            float rowHeight = 154f / rows;
            for (int i = 0; i < messages.Length; i++)
            {
                float x = i / rows * 750 + 22, y = 48 + i % rows * rowHeight;
                MessagePanel("MessageNumber" + i, shopMessageDetails, x, y + 3, 32, 32, Yellow, Yellow, 16, 0);
                Text("Number" + i, shopMessageDetails, (i + 1).ToString(), x, y + 3, 32, 32, 21, Color.black);
                MessagePanel("MessageBubble" + i, shopMessageDetails, x + 44, y, 680, rowHeight - 8, new Color(.53f, .55f, .58f), new Color(.13f, .14f, .16f), 16, 1);
                var label = Text("MessageText" + i, shopMessageDetails, messages[i], x + 60, y + 1, 648, rowHeight - 10, 24, Color.white, TextAlignmentOptions.MidlineLeft, true);
                label.textWrappingMode = TextWrappingModes.Normal;
            }
        }

        RectTransform MessageShopDialog(string title, float height)
        {
            var panel = Dialog("", ""); Clear(panel);
            Place(panel, (Width - 820) / 2, (Height - height) / 2, 820, height);
            modal.Find("Shade").GetComponent<Image>().color = new Color(0, 0, 0, .9f);
            MessagePanel("DialogFrame", panel, 0, 0, 820, height, Yellow, new Color(.025f, .028f, .035f), 30, 4);
            Text("Title", panel, title, 40, 25, 740, 58, 39, Color.white);
            Box("TitleAccent", panel, 255, 87, 310, 4, Yellow);
            return panel;
        }

        void ConfirmMessageShopPurchase(ShopProductData p)
        {
            var panel = MessageShopDialog("메시지묶음 구매", 474);
            DrawMessageFace(p, panel, 182, 108, 106);
            Text("PurchasePersonality", panel, MessagePersonality(p), 310, 118, 410, 48, 36, Color.white, TextAlignmentOptions.MidlineLeft, true);
            Text("PurchaseContents", panel, $"메시지 {p.Messages?.Length ?? 0}종", 310, 170, 410, 35, 25, Color.white, TextAlignmentOptions.MidlineLeft);
            Text("PurchaseQuestion", panel, "메시지묶음을 구매하시겠습니까?", 45, 230, 730, 42, 29, Color.white, autoSize: true);
            MessagePanel("PriceBand", panel, 94, 287, 632, 54, new Color(.6f, .62f, .65f), new Color(.1f, .11f, .13f));
            Text("PurchasePrice", panel, $"구매 금액     보석 {p.PriceGem:N0}개", 114, 287, 592, 54, 29, Color.white);
            MessageShopButton("CancelMessagePurchase", panel, "취소", 80, 376, 306, 62, CloseModal, false);
            MessageShopButton("ConfirmMessagePurchase", panel, "구매 확정", 410, 376, 330, 62, () =>
            {
                if (shopBuying || PendingShopPurchase() != null) return;
                // The server remains authoritative; a rejected insufficient balance is rendered by the result dialog.
                var input = new ShopPurchaseInput { RequestId = Guid.NewGuid().ToString(), ProductId = p.Id, ExpectedPriceGem = p.PriceGem, ExpectedRevision = p.Revision };
                PlayerPrefs.SetString(ShopPendingKey, JsonUtility.ToJson(input)); PlayerPrefs.Save();
                PurchaseShop(input);
            }, true);
        }

        void ShowMessageShopResult(ShopProductData p, ShopPurchaseResult receipt, string message)
        {
            var panel = MessageShopDialog(receipt != null ? "구매 완료" : "구매 안내", receipt != null ? 448 : 354);
            if (receipt != null && p != null)
            {
                DrawMessageFace(p, panel, 352, 106, 116);
                Text("PurchaseComplete", panel, MessagePersonality(p) + " 메시지묶음을 구매했습니다.", 50, 236, 720, 44, 29, Color.white, autoSize: true);
                Text("PurchaseAdded", panel, $"메시지 {p.Messages?.Length ?? 0}종이 보유 목록에 추가되었습니다.", 50, 286, 720, 38, 24, MessageMint, autoSize: true);
                MessageShopButton("MessageResultOk", panel, "확인", 180, 354, 460, 58, CloseModal, true);
            }
            else
            {
                var text = Text("PurchaseNotice", panel, message, 50, 112, 720, 125, 29, Color.white, autoSize: true);
                text.textWrappingMode = TextWrappingModes.Normal;
                MessageShopButton("MessageResultOk", panel, "확인", 180, 260, 460, 58, CloseModal, true);
            }
        }
    }
}
