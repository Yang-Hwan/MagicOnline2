using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Often;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        long shopCharacterSelectedId;
        float shopCharacterPosition;
        RectTransform shopCharacterDetails;
        readonly Dictionary<long, MessageShopGraphic> shopCharacterFrames = new Dictionary<long, MessageShopGraphic>();
        void DrawCharacterShop(ShopProductData[] items)
        {
            shopCharacterFrames.Clear();
            shopCharacterDetails = Node("CharacterDetails", shopCards, 76, 612, Width - 152, 212);
            var pending = PendingShopPurchase();
            shopStatus.text = pending != null ? "확인이 끝나지 않은 구매가 있습니다." : items.Length == 0 ? "표시할 상품이 없습니다." : "";
            if (pending != null)
                MessageShopButton("RetryCharacterPurchase", shopCards, shopBuying ? "구매 확인 중…" : "구매 결과 확인", 1168, 212, 230, 26,
                    () => PurchaseShop(pending), false, !shopBuying);
            if (items.Length == 0) { shopCharacterSelectedId = 0; return; }

            const float cardWidth = 354, stride = 372, viewportWidth = 1470, cardHeight = 326;
            var viewport = Node("CharacterViewport", shopCards, 101, 242, viewportWidth, cardHeight);
            var surface = viewport.gameObject.AddComponent<Image>(); surface.color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Node("CharacterContent", viewport, 0, 0, Mathf.Max(viewportWidth, items.Length * stride - 18), cardHeight);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = content; scroll.horizontal = true; scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 55; scroll.decelerationRate = .1f;
            foreach (var entry in items.Select((product, index) => new { product, index }))
            {
                var p = entry.product;
                var card = Node("CharacterCard" + p.Id, content, entry.index * stride, 0, cardWidth, cardHeight);
                var frame = MessagePanel("CardFrame", card, 0, 0, cardWidth, cardHeight, Color.white, new Color(.025f, .028f, .035f, .93f), 22, 3);
                shopCharacterFrames.Add(p.Id, frame);
                DrawCharacterArt(p.Emotions?.FirstOrDefault(e => e.Code == "기본")?.Asset ?? p.Thumbnail, card, "Portrait", 77, 4, 200, 174);
                Text("Personality", card, p.Name, 16, 175, cardWidth - 32, 44, 33, Color.white, autoSize: true);
                if (p.PriceGem == 0)
                    Text("Price", card, "무료", 30, 220, cardWidth - 60, 32, 26, Color.white);
                else
                {
                    var gem = Art("Gem", card, Resources.Load<Texture2D>("Gameplay/level-up-Jem"), 85, 220, 36, 30); gem.raycastTarget=false;
                    Text("Price", card, $"보석 {p.PriceGem:N0}", 126, 218, 195, 36, 26, Color.white, TextAlignmentOptions.MidlineLeft, true);
                }
                // The purchase hit area is separate from the card selection and shares the parent ScrollRect drag handler.
                Hit("SelectCharacter" + p.Id, card, 0, 0, cardWidth, cardHeight, () => SelectCharacterShopProduct(p));
                MessageShopButton("BuyCharacter" + p.Id, card, p.Owned ? "보유 중" : !p.Purchasable ? "판매 중지" : "구매",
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
                MessageShopButton("PreviousCharacter", shopCards, "‹", 28, 362, 54, 66, () => Move(-1), false);
                MessageShopButton("NextCharacter", shopCards, "›", 1590, 362, 54, 66, () => Move(1), false);
            }
            // The thumb reflects the four-card visible fraction and supports mouse/touch dragging.
            var track = Node("CharacterScrollTrack", shopCards, 560, 582, 552, 12);
            MessagePanel("Track", track, 0, 3, 552, 6, new Color(.28f, .29f, .32f), new Color(.28f, .29f, .32f), 3, 0);
            var slider = track.gameObject.AddComponent<Scrollbar>(); slider.direction = Scrollbar.Direction.LeftToRight;
            var slide = Node("SlidingArea", track, 0, 0, 552, 12);
            var thumb = MessagePanel("Thumb", slide, 0, 0, 552, 12, Yellow, Yellow, 6, 0);
            Stretch(thumb.rectTransform);
            thumb.raycastTarget = true;
            slider.handleRect = thumb.rectTransform; slider.targetGraphic = thumb;
            scroll.horizontalScrollbar = slider; scroll.horizontalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            Canvas.ForceUpdateCanvases();
            scroll.horizontalNormalizedPosition = Mathf.Clamp01(shopCharacterPosition);
            scroll.onValueChanged.AddListener(position => shopCharacterPosition = Mathf.Clamp01(position.x));
            var selected = items.FirstOrDefault(p => p.Id == shopCharacterSelectedId);
            if (selected != null) SelectCharacterShopProduct(selected);
            else SelectCharacterShopProduct(items[0]);
        }


        void DrawCharacterArt(string asset, Transform parent, string id, float x, float y, float w, float h)
        {
            var image = Art(id, parent, null, x, y, w, h);
            image.color = Color.clear;
            var placeholder = Text(id + "Placeholder", parent, "…", x, y, w, h, 24, Color.gray);
            var local = DailyCueArt.Load(asset ?? "");
            if (local) SetShopImage(local, image, placeholder);
            else if (Application.isPlaying && !string.IsNullOrWhiteSpace(asset))
                StartCoroutine(LoadShopImage(asset, image, placeholder));
        }

        void SelectCharacterShopProduct(ShopProductData product)
        {
            shopCharacterSelectedId = product.Id;
            foreach (var entry in shopCharacterFrames)
            {
                entry.Value.Border = entry.Key == product.Id ? Yellow : Color.white;
                entry.Value.SetVerticesDirty();
            }
            Clear(shopCharacterDetails);
            MessagePanel("EmotionPanel", shopCharacterDetails, 0, 0, Width - 152, 212,
                Color.white, new Color(.025f, .028f, .035f, .96f), 22, 3);
            var emotions = product.Emotions ?? Array.Empty<ShopEmotionData>();
            Text("EmotionTitle", shopCharacterDetails, product.Name + " · 감정 " + emotions.Length + "종",
                28, 8, 1300, 34, 28, Yellow, TextAlignmentOptions.MidlineLeft);
            if (emotions.Length == 0)
            {
                Text("NoEmotions", shopCharacterDetails, "등록된 감정이 없습니다.", 30, 70, 1300, 60, 26, Color.white);
                return;
            }
            const float viewportWidth = 1350, stride = 219, tileWidth = 205, tileHeight = 144;
            var viewport = Node("EmotionViewport", shopCharacterDetails, 85, 48, viewportWidth, tileHeight);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Node("EmotionContent", viewport, 0, 0, Mathf.Max(viewportWidth, emotions.Length * stride - 14), tileHeight);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = content;
            scroll.horizontal = true; scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 55; scroll.decelerationRate = .1f;
            for (int i = 0; i < emotions.Length; i++)
            {
                var emotion = emotions[i];
                var tile = Node("EmotionTile" + i, content, i * stride, 0, tileWidth, tileHeight);
                var frame = MessagePanel("EmotionFrame", tile, 0, 0, tileWidth, tileHeight,
                    new Color(.65f, .65f, .65f), new Color(.04f, .04f, .05f), 16, 2);
                frame.raycastTarget = true;
                DrawCharacterArt(emotion.Asset, tile, "EmotionPortrait", 47, 3, 112, 108);
                Text("EmotionName", tile, emotion.Code, 8, 111, tileWidth - 16, 30, 24, Color.white, autoSize: true);
            }
            float overflow = content.sizeDelta.x - viewportWidth;
            void Move(int direction)
            {
                scroll.StopMovement();
                scroll.horizontalNormalizedPosition = overflow > 0 ? Mathf.Clamp01(scroll.horizontalNormalizedPosition + direction * stride / overflow) : 0;
            }
            if (overflow > 0)
            {
                MessageShopButton("PreviousEmotion", shopCharacterDetails, "‹", 15, 88, 50, 55, () => Move(-1), false);
                MessageShopButton("NextEmotion", shopCharacterDetails, "›", 1455, 88, 50, 55, () => Move(1), false);
                var track = Node("EmotionScrollTrack", shopCharacterDetails, 480, 198, 560, 8);
                MessagePanel("Track", track, 0, 2, 560, 4, Color.gray, Color.gray, 2, 0);
                var slider = track.gameObject.AddComponent<Scrollbar>();
                slider.direction = Scrollbar.Direction.LeftToRight;
                var slide = Node("SlidingArea", track, 0, 0, 560, 8);
                var thumb = MessagePanel("Thumb", slide, 0, 0, 560, 8, Yellow, Yellow, 4, 0);
                Stretch(thumb.rectTransform); thumb.raycastTarget = true;
                slider.handleRect = thumb.rectTransform; slider.targetGraphic = thumb;
                scroll.horizontalScrollbar = slider;
            }
            Canvas.ForceUpdateCanvases();
            scroll.horizontalNormalizedPosition = 0;
        }
    }
}
