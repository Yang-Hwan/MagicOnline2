using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Prack.BackSys;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys.GameData;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        static readonly string[] ShopKinds = { "GemPack", "CoinPack", "Cue", "Character", "MessagePack" };
        static readonly string[] ShopTabs = { "보석", "코인", "큐대", "캐릭터", "메시지" };
        readonly List<Texture2D> shopTextures = new List<Texture2D>();
        ShopProductData[] shopProducts = Array.Empty<ShopProductData>();
        RectTransform shopCards;
        TMP_Text shopStatus;
        int shopPage, shopRequest;
        bool shopCuePeriod = true;
        bool shopBuying;
        float shopCuePosition;
        int shopArtFrame = -1;
        bool shopLocalImageLoading;

        string ShopPendingKey => "ShopPending:" + GameApiClient.BaseUrl + ":" + GameApiClient.UserId;
        ShopPurchaseInput PendingShopPurchase()
        {
            if (string.IsNullOrEmpty(GameApiClient.UserId)) return null;
            try { return JsonUtility.FromJson<ShopPurchaseInput>(PlayerPrefs.GetString(ShopPendingKey, "")); }
            catch (ArgumentException) { return null; }
        }

        void Shop()
        {
            shopFilter = Mathf.Clamp(shopFilter, 0, 4);
            shopMessageSelectedId = 0;
            shopMessagePosition = 0;
            shopCharacterSelectedId = 0;
            shopCharacterPosition = 0;
            ReleaseShopTextures();
            // Reuse the clean patterned strip, without the painted products or side illustrations.
            for (float y = 127; y < 837; y += 140)
                for (float x = 0; x < Width; x += 1000)
                {
                    float w = Mathf.Min(1000, Width - x), h = Mathf.Min(140, 837 - y);
                    var backdrop = Art("CatalogBackground", body, plates[4], x, y, w, h);
                    backdrop.uvRect = UV(new Rect(700, 130, w / 2, h / 2));
                }
            Box("CatalogTint", body, 0, 127, Width, 710, new Color(0, 0, 0, shopFilter >= 2 ? .68f : .22f));
            for (int i = 0; i < ShopTabs.Length; i++)
            {
                int filter = i;
                CueShopImageButton(ShopTabs[i], body, 48 + i * 318, 154, 306, 54, () =>
                { shopFilter = filter; shopPage = 0; shopCuePosition = 0; SelectPage(4); }, shopFilter == i);
            }
            shopCards = Node("CatalogCards", body, 0, 0, Width, Height);
            shopStatus = Text("ShopStatus", body, "상품을 불러오는 중…", 48, shopFilter >= 2 ? 212 : 782, 1060, shopFilter >= 2 ? 26 : 36, shopFilter >= 2 ? 20 : 24, Color.white);
            if (shopFilter >= 2)
                MessageShopButton("RefreshMessages", body, "새로고침", 1450, 212, 174, 26, () => SelectPage(4), false);
            else SolidButton("새로고침", body, 1418, 778, 206, 44, () => { shopPage = 0; SelectPage(4); });
            LoadShop(++shopRequest, shopCards);
        }

        async void LoadShop(int request, RectTransform target)
        {
            shopProducts = Array.Empty<ShopProductData>();
            if (!Application.isPlaying || string.IsNullOrEmpty(GameApiClient.UserId))
            { if (shopStatus) shopStatus.text = "로그인 후 상점을 이용할 수 있습니다."; return; }
            try
            {
                var result = await GameApiClient.Request<ShopCatalogData>("/api/shop/products");
                if (!this || !isActiveAndEnabled || CurrentPage != 4 || request != shopRequest || !target) return;
                shopProducts = result?.Products ?? Array.Empty<ShopProductData>();
                DrawShopCards();
            }
            catch (Exception)
            {
                if (this && CurrentPage == 4 && request == shopRequest && target && shopStatus)
                    shopStatus.text = "상품을 불러오지 못했습니다. 새로고침해 주세요.";
            }
        }

        void DrawShopCards()
        {
            Clear(shopCards);
            ReleaseShopTextures();
            var items = shopProducts.Where(p => p.Kind == ShopKinds[shopFilter]).ToArray();
            if (shopFilter == 2) { DrawCueShopCarousel(items); return; }
            if (shopFilter == 4) { DrawMessageShop(items); return; }
            if (shopFilter == 3) { DrawCharacterShop(items); return; }
            int pages = Mathf.Max(1, (items.Length + 2) / 3);
            shopPage = Mathf.Clamp(shopPage, 0, pages - 1);
            var pending = PendingShopPurchase();
            shopStatus.text = pending != null ? "확인이 끝나지 않은 구매가 있습니다." : items.Length == 0 ? "표시할 상품이 없습니다." : $"총 {items.Length}개 · 상품을 눌러 자세히 보기";
            if (pending != null)
                SolidButton(shopBuying ? "구매 확인 중…" : "구매 결과 확인", shopCards, 1168, 778, 230, 44, () => PurchaseShop(pending));
            for (int i = 0; i < 3 && shopPage * 3 + i < items.Length; i++)
            {
                var product = items[shopPage * 3 + i];
                float x = 48 + i * 534;
                var card = Node("ProductCard" + product.Id, shopCards, x, 260, 508, 440);
                Box("CardBackground", card, 0, 0, 508, 440, new Color(0, 0, 0, .65f));
                string kind = ShopTabs[Mathf.Max(0, Array.IndexOf(ShopKinds, product.Kind))];
                Text("ProductKind", card, kind, 20, 14, 468, 35, 23, Yellow);
                var image = Art("ProductImage", card, null, 110, 65, 288, 170);

                image.color = Color.clear;
                var placeholder = Text("ImagePlaceholder", card, "이미지 준비 중", 20, 120, 468, 55, 27, Color.gray);
                string asset = product.Thumbnail;
                if (string.IsNullOrWhiteSpace(asset) && product.Kind == "Cue") asset = product.Visual;
                if (string.IsNullOrWhiteSpace(asset) && product.Kind == "Character")
                    asset = product.Emotions?.FirstOrDefault(e => e.Code == "기본")?.Asset;
                if(string.IsNullOrWhiteSpace(asset) && product.Kind=="CoinPack")asset="Gameplay/level-up-Coin";
                if(string.IsNullOrWhiteSpace(asset) && product.Kind=="GemPack")asset="Gameplay/level-up-Jem";
                if(Application.isPlaying)StartCoroutine(LoadShopImage(asset,image,placeholder));
                else {var local=DailyCueArt.Load(asset??"");if(local)SetShopImage(local,image,placeholder);}
                if(product.Kind=="Cue")PremiumCuePreview.Attach(image,product.Visual);
                Text("ProductName", card, product.Name, 20, 245, 468, 65, 30, Color.white, autoSize: true);
                string price = product.Kind == "CoinPack" ? $"코인 {product.CoinAmount+product.CoinBonus:N0}개\n보석 {product.PriceGem:N0}개" : product.Kind == "GemPack" ? $"보석 {product.GemAmount:N0} + {product.GemBonus:N0}\n현금 가격 준비 중" : $"보석 {product.PriceGem:N0}개";
                Text("ProductPrice", card, price, 20, 312, 468, 65, 26, Yellow, autoSize: true);
                Text("SaleStatus", card, product.Owned ? "보유 중" : !product.Purchasable ? "판매 중지" : product.Kind == "GemPack" ? "현금 결제 준비 중" : "보석으로 구매", 20, 390, 468, 35, 23, Color.white);
                Hit("ProductDetails" + product.Id, card, 0, 0, 508, 440, () => ShowShopProduct(product));
            }
            if (pages > 1)
            {
                SolidButton("이전", shopCards, 570, 715, 150, 44, () => { shopPage = (shopPage + pages - 1) % pages; DrawShopCards(); });
                Text("CatalogPage", shopCards, $"{shopPage + 1} / {pages}", 735, 715, 200, 44, 26, Yellow);
                SolidButton("다음", shopCards, 950, 715, 150, 44, () => { shopPage = (shopPage + 1) % pages; DrawShopCards(); });
            }
        }

        void ShowShopProduct(ShopProductData p)
        {
            if (p.Kind == "Character" && shopCharacterDetails) { SelectCharacterShopProduct(p); return; }
            if (p.Kind == "MessagePack" && shopMessageDetails) { SelectMessageShopProduct(p); return; }
            if(p.Kind=="Cue"){ShowPremiumCueProduct(p);return;}
            string detail = p.Kind == "Cue" ? p.CueDetail :
                p.Kind == "CoinPack" ? $"기본 코인 {p.CoinAmount:N0}개 + 추가 코인 {p.CoinBonus:N0}개\n총 {p.CoinAmount+p.CoinBonus:N0} 코인 지급 · 반복 구매 가능" :
                p.Kind == "GemPack" ? $"기본 보석 {p.GemAmount:N0}개 + 추가 {p.GemBonus:N0}개" :
                p.Kind == "Character" ? "감정: " + string.Join(", ", (p.Emotions ?? Array.Empty<ShopEmotionData>()).Select(e => e.Code)) :
                "성격: " + p.Personality + "\n" + string.Join("\n", p.Messages ?? Array.Empty<string>());
            var panel = Dialog(p.Name, "");
            var text = Text("ProductDescription", panel, p.Description + "\n" + detail + "\n" + (p.Owned ? "보유 중" : p.Kind == "GemPack" ? "현금 결제 준비 중" : $"가격: 보석 {p.PriceGem:N0}개"),
                45, 103, 750, 155, 25, Color.white, TextAlignmentOptions.TopLeft, true);
            text.textWrappingMode = TextWrappingModes.Normal;
            if (p.Kind != "GemPack" && !p.Owned && p.Purchasable)
                SolidButton(shopBuying ? "구매 처리 중…" : "보석으로 구매", panel, 235, 270, 370, 45, () => ConfirmShopPurchase(p));
            else if (!p.Owned && !p.Purchasable)
                Text("NotForSale", panel, "판매 중지", 235, 270, 370, 45, 25, Color.gray);
        }

        void DrawCueShopCarousel(ShopProductData[] items)
        {
            DrawCueAccessTabs();
            items = items.Where(c => CueShopPresentation.IsPeriod(c) == shopCuePeriod).ToArray();
            const float cardWidth = 490, stride = 510, viewportWidth = 1576;
            var viewport = Node("ShopCueViewport", shopCards, 48, 302, viewportWidth, 365);
            var surface = viewport.gameObject.AddComponent<Image>();
            surface.color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Node("ShopCueContent", viewport, 0, 0,
                Mathf.Max(viewportWidth, items.Length * stride - 20), 365);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport; scroll.content = content;
            scroll.horizontal = true; scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 65; scroll.decelerationRate = .08f;
            // Keep only the visible card, its neighbours, and one extra card on each side.
            // The content width still represents the entire catalog so dragging remains continuous.
            var cards = new Dictionary<int, RectTransform>();
            int windowCenter = -1;
            void ShowWindow(int center)
            {
                if (center == windowCenter) return;
                windowCenter = center;
                foreach (int index in cards.Keys.Where(index => index < center - 1 || index > center + 4).ToArray())
                {
                    cards[index].gameObject.SetActive(false);
                    Dispose(cards[index].gameObject);
                    cards.Remove(index);
                }
                // Start the leading artwork first, then preload adjacent cards.
                foreach (int offset in new[] { 0, 1, 2, 3, -1, 4 })
                {
                    int index = center + offset;
                    if (index < 0 || index >= items.Length || cards.ContainsKey(index)) continue;
                    var card = Node("ShopCue" + items[index].Id, content, index * stride, 0, cardWidth, 365);
                    cards.Add(index, card);
                    DrawShopCueCard(card, items[index]);
                }
            }
            var pending = PendingShopPurchase();
            shopStatus.text = pending != null ? "확인이 끝나지 않은 구매가 있습니다." :
                items.Length == 0 ? "표시할 큐대가 없습니다." : "";
            if (pending != null)
                MessageShopButton("RetryCuePurchase", shopCards, shopBuying ? "구매 확인 중…" : "구매 결과 확인", 1168, 212, 230, 26, () => PurchaseShop(pending), false, !shopBuying);
            if (items.Length == 0) return;
            RectTransform indicator = null;
            float indicatorWidth=552*Mathf.Min(1,viewportWidth/content.rect.width);
            void UpdatePosition(Vector2 position)
            {
                shopCuePosition = Mathf.Clamp01(position.x);
                if(indicator)indicator.anchoredPosition=new Vector2((552-indicatorWidth)*shopCuePosition,0);
                int index = Mathf.FloorToInt(shopCuePosition * Mathf.Max(0,content.rect.width-viewportWidth)/stride);
                ShowWindow(index);
            }
            void Move(int direction)
            {
                float distance=Mathf.Max(1,content.rect.width-viewportWidth);
                scroll.StopMovement();
                scroll.horizontalNormalizedPosition = Mathf.Clamp01(scroll.horizontalNormalizedPosition+direction*stride/distance);
                UpdatePosition(new Vector2(scroll.horizontalNormalizedPosition, 0));
            }
            if (items.Length > 1)
            {
                MessageShopButton("PreviousCue", shopCards, "‹", 0, 450, 44, 66, () => Move(-1), false);
                MessageShopButton("NextCue", shopCards, "›", 1628, 450, 44, 66, () => Move(1), false);
            }
            var track = Node("CueScrollTrack", shopCards, 560, 674, 552, 12);
            MessagePanel("Track", track, 0, 3, 552, 6, Color.gray, Color.gray, 3, 0);
            var thumb = MessagePanel("Thumb", track, 0, 0, indicatorWidth, 12, Yellow, Yellow, 6, 0);
            indicator=thumb.rectTransform;
            Canvas.ForceUpdateCanvases();
            scroll.horizontalNormalizedPosition = Mathf.Clamp01(shopCuePosition);
            UpdatePosition(new Vector2(scroll.horizontalNormalizedPosition, 0));
            scroll.onValueChanged.AddListener(UpdatePosition);
        }

        void DrawShopCueCard(RectTransform card, ShopProductData cue)
        {
            MessagePanel("CueCardBackground", card, 0, 0, 490, 365, new Color(.7f,.72f,.73f), new Color(.025f,.028f,.035f,.84f), 14, 2);
            Text("CueGrade", card, CueShopPresentation.Grade(cue), 18, 10, 50, 42, 36, Yellow);
            Text("CueName", card, cue.Name, 76, 12, 395, 38, 27, Color.white, autoSize:true);
            var image = Art("ProductImage", card, null, 20, 58, 450, 145);
            image.rectTransform.localRotation = Quaternion.identity;
            image.color = Color.clear;
            var placeholder = Text("ImagePlaceholder", card, "이미지 준비 중", 28, 110, 434, 45, 22, Color.gray);
            string asset = CueShopPresentation.DisplayKey(string.IsNullOrWhiteSpace(cue.Thumbnail) ? cue.Visual : cue.Thumbnail);
            if (Application.isPlaying) StartCoroutine(LoadShopImage(asset, image, placeholder));
            else { var local = DailyCueArt.Load(asset ?? ""); if (local) SetShopImage(local, image, placeholder); }
            // Display illustration already includes its presentation lighting; gameplay effects stay on the skin.
            Hit("CueDetails",card,0,48,490,164,()=>ShowPremiumCueProduct(cue));
            DrawShopCueStats(card, cue, 20, 215);
            if (!CueShopPresentation.IsPeriod(cue))
                CueShopImageButton(cue.Owned ? "보유 중" : !cue.Purchasable ? "판매 중지" : cue.PriceGem == 0 ? "무료 획득" : $"◆ {cue.PriceGem:N0} 구매",
                    card,20,313,450,42,()=>ConfirmShopPurchase(cue),true,!cue.Owned && cue.Purchasable && !shopBuying,"BuyCue");
        }

        void DrawShopCueStats(RectTransform parent, ShopProductData cue, float x, float y)
        {
            var ability=cue.CueAbility; var levels=CueLevels(cue);
            var maximum=ability==null?null:CueAbilitySettings.WithGuide(ability.Maximum);
            int[] indices={0,4,2,3}; string[] labels={"파워","조준","스핀","시간"};
            Text("CueStatHeader",parent,"현재 / 최대",x+321,y-25,130,23,17,Color.white);
            for(int row=0;row<4;row++)
            {
                int i=indices[row];float top=y+row*23;
                Text("CueStatName"+i,parent,labels[row],x,top,70,23,20,Color.white,TextAlignmentOptions.MidlineLeft);
                int current=ability==null?0:CueDisplayLevel(cue,i,levels[i]);
                int max=ability==null?0:CueDisplayLevel(cue,i,maximum[i]);
                Box("CueStatTrack"+i,parent,x+76,top+6,222,11,new Color(.13f,.13f,.14f));
                Box("CueStatGrowth"+i,parent,x+76,top+6,222*max/100f,11,new Color(.52f,.48f,.16f));
                Box("CueStatFill"+i,parent,x+76,top+6,222*current/100f,11,Yellow);
                var number=Text("CueStatValue"+i,parent,ability==null?"— / —":$"{current} / {max}",x+310,top,140,23,20,Color.white,TextAlignmentOptions.MidlineRight,true);
                number.textWrappingMode=TextWrappingModes.NoWrap;number.overflowMode=TextOverflowModes.Overflow;
            }
        }

        void ShowPremiumCueProduct(ShopProductData p)
        {
            const float width=1440,height=800;
            var panel=Dialog(p.Name, "");Clear(panel);Place(panel,(Width-width)/2,70,width,height);
            modal.Find("Shade").GetComponent<Image>().color=new Color(0,0,0,.9f);
            PlayerCuePlate("ShopCueDetailFace",panel,0,0,width,height);
            PlayerCueGrade(panel,CueShopPresentation.Grade(p),560,20,90,"ShopCueGrade");
            var title=Text("Title",panel,p.Name,655,26,620,72,49,CueIvory,TextAlignmentOptions.MidlineLeft,true);
            title.fontStyle=FontStyles.Bold;title.textWrappingMode=TextWrappingModes.NoWrap;
            Box("HeaderDivider",panel,32,110,1376,1,new Color(.65f,.52f,.18f,.5f));
            var image=Art("PremiumPreview",panel,null,125,118,1190,258);image.color=Color.clear;
            var placeholder=Text("Loading",panel,"큐대를 불러오는 중…",125,210,1190,50,27,CueQuiet);
            string asset=CueShopPresentation.DisplayKey(string.IsNullOrWhiteSpace(p.Visual)?p.Thumbnail:p.Visual);
            if(Application.isPlaying)StartCoroutine(LoadShopImage(asset,image,placeholder));
            else {var local=DailyCueArt.Load(asset??"");if(local)SetShopImage(local,image,placeholder);}
            var description=Text("Description",panel,p.Description??"",90,365,1260,48,26,CueIvory,TextAlignmentOptions.Center,true);
            description.fontStyle=FontStyles.Normal;
            Box("HeroDivider",panel,45,422,1350,1,new Color(.65f,.52f,.18f,.45f));
            AttendancePaper("ShopAbilityPanel",panel,40,440,870,315,new Color(0,.035f,.016f,.45f),Color.clear,22,0);
            CueChrome("ShopAbilityOutline",panel,40,440,870,315,CueLockerGraphic.Finish.Outline);
            CueChrome("ShopAbilityHeader",panel,51,450,848,48,CueLockerGraphic.Finish.Cream);
            Text("AbilityHeading",panel,"능력치",78,450,200,48,29,PlayerGreen,TextAlignmentOptions.MidlineLeft);
            Text("AbilityMaximumHeading",panel,"현재 / 최대",680,450,200,48,28,PlayerGreen);
            int[] indices={0,4,2,3};string[] labels={"파워","조준","스핀","시간"};
            var ability=p.CueAbility;var levels=CueLevels(p);
            var maximumLevels=CueAbilitySettings.WithGuide(ability?.Maximum);
            for(int row=0;row<indices.Length;row++){
                int stat=indices[row];float y=506+row*58;
                PlayerCueIcon("ShopAbilityIcon"+stat,panel,row+1,73,y+6,42);
                Text("ShopAbilityName"+stat,panel,labels[row],130,y,155,54,29,CueIvory,TextAlignmentOptions.MidlineLeft);
                CueChrome("ShopAbilityTrack"+stat,panel,300,y+20,370,17,CueLockerGraphic.Finish.Inset);
                int current=ability==null?0:CueDisplayLevel(p,stat,levels[stat]);
                int maximum=ability==null?0:CueDisplayLevel(p,stat,maximumLevels[stat]);
                CueChrome("ShopAbilityMaximum"+stat,panel,302,y+22,366*maximum/100f,13,CueLockerGraphic.Finish.Muted);
                CueChrome("ShopAbilityFill"+stat,panel,302,y+22,366*current/100f,13,CueLockerGraphic.Finish.Gold);
                Text("ShopAbilityValue"+stat,panel,ability==null?"— / —":$"{current} / {maximum}",690,y,190,54,29,CueIvory);
                if(row<3)Box("AbilityDivider"+stat,panel,65,y+56,820,1,new Color(.65f,.52f,.18f,.3f));
            }
            AttendancePaper("ShopPurchasePanel",panel,935,440,465,315,new Color(0,.035f,.016f,.35f),Color.clear,22,0);
            CueChrome("ShopPurchaseOutline",panel,935,440,465,315,CueLockerGraphic.Finish.Outline);
            bool period=CueShopPresentation.IsPeriod(p);
            Text("PurchaseExplanation",panel,period?"S급 전체를 함께 이용할 수 있어요":"한 번 구매하면 영구 보유",960,465,415,47,25,CueIvory,autoSize:true);
            if(period)Text("MembershipPrice",panel,"월 33,000원",965,545,405,68,39,CueIvory);
            else if(p.PriceGem>0){
                Art("DetailPriceGem",panel,Resources.Load<Texture2D>("Gameplay/level-up-Jem"),1010,545,70,63).raycastTarget=false;
                Text("DetailPrice",panel,$"{p.PriceGem:N0}",1090,540,265,75,46,CueIvory);
            }else Text("DetailPrice",panel,"무료",965,545,405,68,42,CueIvory);
            string label=period?"S급 전체 사용":p.Owned?"보유 중":!p.Purchasable?"판매 중지":p.PriceGem==0?"무료 획득":"보석으로 구매";
            CueButton("BuyCueDetail",panel,label,963,663,408,70,()=>{if(period)ShowCueMembershipNotice();else ConfirmShopPurchase(p);},true,
                period?!shopBuying:!p.Owned&&p.Purchasable&&!shopBuying);
        }

        void ConfirmShopPurchase(ShopProductData p)
        {
            if (shopBuying || p.Owned || !p.Purchasable) return;
            if (p.Kind == "Cue" && CueShopPresentation.IsPeriod(p)) { ShowCueMembershipNotice(); return; }
            var pending = PendingShopPurchase();
            if (pending != null)
            {
                var panel = PurchaseDialog("이전 구매 확인",false,390);
                var notice = Text("PurchaseNotice",panel,"이전 구매 결과를 먼저 확인해 주세요.\n같은 요청으로 확인하므로 중복 차감되지 않습니다.",70,117,800,150,28,Color.white,autoSize:true);
                notice.textWrappingMode=TextWrappingModes.Normal;
                MessageShopButton("CheckPendingPurchase",panel,"구매 결과 확인",180,300,580,58,()=>PurchaseShop(pending),true);
                return;
            }
            if (string.IsNullOrEmpty(GameApiClient.UserId)) { ShowShopPurchaseNotice("구매 안내", "로그인 후 이용해 주세요.",true); return; }
            ConfirmUnifiedShopPurchase(p);
        }

        void ConfirmEquipmentShopPurchase(ShopProductData p) => ConfirmUnifiedShopPurchase(p);

        async void PurchaseShop(ShopPurchaseInput input)
        {
            if (shopBuying || !Application.isPlaying || string.IsNullOrEmpty(GameApiClient.UserId)) return;
            shopBuying = true;
            string owner = GameApiClient.UserId, key = ShopPendingKey;
            ShowShopPurchaseNotice("구매 확인 중", "구매 결과를 확인하고 있습니다…", false);
            string message;
            ShopPurchaseResult purchaseReceipt = null;
            var purchasedProduct = shopProducts.FirstOrDefault(p => p.Id == input.ProductId);
            try
            {
                var receipt = await GameApiClient.Request<ShopPurchaseResult>("/api/shop/purchases", "POST", input);
                if(owner!=GameApiClient.UserId)return;
                if (receipt == null || receipt.ProductId != input.ProductId) throw new InvalidOperationException("InvalidPurchaseReceipt");
                PlayerPrefs.DeleteKey(key); PlayerPrefs.Save();
                if (this && owner == GameApiClient.UserId) GameAudio.Play(SoundCue.Reward);
                var product = shopProducts.FirstOrDefault(p => p.Id == receipt.ProductId);
                purchaseReceipt = receipt;
                if (product != null && product.Kind!="CoinPack") product.Owned = true;
                if(receipt.GrantedCoin>0)BackendGame.Instance.UserMainData.Coin=receipt.BalanceCoin;
                BackendGame.Instance.UserMainData.Jem = receipt.BalanceGem;
                try { await BackendGame.Instance.LoadAsync(); } catch (Exception) { /* Receipt balance remains authoritative for this purchase. */ }
                message = receipt.GrantedCoin>0 ? $"{(receipt.AlreadyProcessed ? "구매 내역을 확인했습니다." : "코인을 구매했습니다.")}\n사용 보석: {receipt.PaidGem:N0}개\n지급 코인: {receipt.GrantedCoin:N0}개\n보유 코인: {receipt.BalanceCoin:N0}개" : $"{(receipt.AlreadyProcessed ? "구매 내역을 확인했습니다." : "구매했습니다.")}\n사용 보석: {receipt.PaidGem:N0}개\n상품이 보유 목록에 추가되었습니다.";
            }
            catch (GameApiException e)
            {
                GameAudio.Play(SoundCue.Error, .5f);
                bool terminal = e.Status >= 400 && e.Status < 500 && e.Status != 401 && e.Status != 408 && e.Status != 429;
                if (terminal) { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }
                message = e.Message == "ShopInsufficientGems" ? "보석이 부족합니다." :
                    e.Message == "ShopCoinLimit" ? "구매 후 코인이 보유 한도를 초과합니다." :
                    e.Message == "ShopAlreadyOwned" ? "이미 보유한 상품입니다." :
                    e.Message == "ShopNotForSale" ? "현재 판매하지 않는 상품입니다." :
                    e.Message == "ShopProductChanged" ? "상품 정보 또는 가격이 변경됐습니다. 새로고침한 후 다시 확인해 주세요." :
                    e.Message == "ShopCueRequiresMembership" ? "S급은 기간 이용권으로 사용할 수 있습니다." :
                    e.Message == "ShopProductNotFound" ? "상품을 찾을 수 없습니다." :
                    terminal ? "구매할 수 없습니다. 상품 정보를 새로고침해 주세요." :
                    "구매 결과를 확인하지 못했습니다. 상점의 ‘구매 결과 확인’을 눌러 주세요. 같은 요청으로 확인하므로 중복 차감되지 않습니다.";
                if (e.Message == "ShopAlreadyOwned") { var p = shopProducts.FirstOrDefault(x => x.Id == input.ProductId); if (p != null) p.Owned = true; }
            }
            catch (Exception) { message = "구매 결과를 확인하지 못했습니다. 상점에서 ‘구매 결과 확인’을 눌러 주세요."; }
            finally { shopBuying = false; }
            if (this && isActiveAndEnabled && owner == GameApiClient.UserId)
            {
                RefreshUser();
                if (CurrentPage == 4 && shopCards)
                {
                    DrawShopCards();
                    ShowUnifiedShopResult(purchasedProduct, purchaseReceipt, message);
                }
            }
        }

        IEnumerator LoadShopImage(string key, RawImage target, TMP_Text placeholder)
        {
            if (string.IsNullOrWhiteSpace(key)) yield break;
            if (key.StartsWith("/shop-images/", StringComparison.Ordinal)) key = GameApiClient.BaseUrl + key;
            if (!Uri.TryCreate(key, UriKind.Absolute, out var uri))
            {
                // Cached, tightly framed cue art can be displayed immediately.
                if (DailyCueArt.TryGetCached(key, out var cached))
                {
                    if (target) SetShopImage(cached, target, placeholder);
                    yield break;
                }
                // Serialize cold loads: a quick swipe must not decode the whole catalog.
                while (shopLocalImageLoading)
                {
                    yield return null;
                    if (!target || !target.gameObject.activeInHierarchy) yield break;
                }
                if (!target || !target.gameObject.activeInHierarchy) yield break;
                if (DailyCueArt.TryGetCached(key, out cached))
                {
                    SetShopImage(cached, target, placeholder);
                    yield break;
                }
                shopLocalImageLoading = true;
                try
                {
                    var loading = Resources.LoadAsync<Texture2D>(key);
                    yield return loading;
                    if (!target || !target.gameObject.activeInHierarchy)
                    {
                        if (DailyCueArt.NeedsFraming(key) && loading.asset) Resources.UnloadAsset(loading.asset);
                        yield break;
                    }
                    Texture2D local;
                    if (DailyCueArt.NeedsFraming(key))
                    {
                        // At most one cold crop per frame; the UI can paint between images.
                        while (shopArtFrame == Time.frameCount)
                        {
                            yield return null;
                            if (!target || !target.gameObject.activeInHierarchy)
                            {
                                if (loading.asset) Resources.UnloadAsset(loading.asset);
                                yield break;
                            }
                        }
                        shopArtFrame = Time.frameCount;
                        local = DailyCueArt.Load(key);
                    }
                    else local = loading.asset as Texture2D;
                    if (local && target) SetShopImage(local, target, placeholder);
                }
                finally { shopLocalImageLoading = false; }
                yield break;
            }
            if (uri.Scheme != "https" && !(uri.Scheme == "http" && uri.IsLoopback)) yield break;
            using (var request = UnityWebRequestTexture.GetTexture(uri.AbsoluteUri))
            {
                request.timeout = 12;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success || !target) yield break;
                var texture = DownloadHandlerTexture.GetContent(request);
                shopTextures.Add(texture); SetShopImage(texture,target,placeholder);
            }
        }

        static void SetShopImage(Texture texture, RawImage target, TMP_Text placeholder)
        {
            var rect = target.rectTransform;
            var box = rect.sizeDelta;
            float scale = Mathf.Min(box.x / texture.width, box.y / texture.height);
            var size = new Vector2(texture.width, texture.height) * scale;
            bool cueImage = target.name == "PurchaseCue" || target.name == "PremiumPreview" ||
                (target.name == "ProductImage" && target.transform.parent.name.StartsWith("ShopCue", StringComparison.Ordinal));
            if (cueImage && !texture.name.StartsWith("Gameplay/CueShop/Display/",StringComparison.Ordinal)) size = DailyCueArt.DisplaySize(texture, box);
            rect.anchoredPosition += Vector2.Scale((box - size) * .5f, new Vector2(1, -1));
            rect.sizeDelta = size;
            target.texture = texture;
            target.color = Color.white;
            // Legacy ShopCues artwork has its striking tip on the left. Mirror only
            // catalog previews so every shop cue has its grip on the left.
            if (cueImage) target.uvRect = texture.name.StartsWith("Gameplay/ShopCues/", StringComparison.Ordinal)
                ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1);
            if (cueImage) SteamCueLayout.Apply(target);
            if (placeholder) placeholder.gameObject.SetActive(false);
        }

        void ReleaseShopTextures()
        {
            foreach (var texture in shopTextures) if (texture) Destroy(texture);
            shopTextures.Clear();
        }
    }
}
