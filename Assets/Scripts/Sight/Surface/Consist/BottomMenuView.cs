using System;
using System.Collections;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Exert.Network;
using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys;
using Assets.Scripts.Prack.BackSys.ChartData;
using Assets.Scripts.Sight.Surface.Arise;
using Assets.Scripts.Sight.Surface.Pavilion;
using Assets.Scripts.Prack.BackSys.GameData;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    /// <summary>Approved 1672x941 art with native, live UI. Never displays mock wallet/ranking/price data.</summary>
    public sealed partial class BottomMenuView : MonoBehaviour
    {
        public const float Width = 1672, Height = 941;
        static readonly string[] ArtNames = { "home", "single", "multiplayer", "ranking", "shop" };
        static readonly string[] Labels = { "메인", "싱글플레이", "멀티플레이", "순위", "상점" };
        static readonly Color Yellow = new Color(1, .9f, 0);
        readonly Texture2D[] plates = new Texture2D[5];
        readonly List<TMP_Text> navLabels = new List<TMP_Text>();
        readonly Dictionary<int, int> roomCounts = new Dictionary<int, int>();
        RectTransform design, body, modal, selection;
        PlayerHeaderProgress progress;
        TMP_FontAsset font;
        OperationsPanel operations;
        Material textMaterial;
        TMP_Text nickname, level, gems, coins;
        EquipmentPortrait headerPortrait;
        Sprite headerFallback;
        string headerOwner;
        int headerRequest;
        RawImage backplate, navIcon;
        RoomSwipe legacyRooms;
        NetworkEngine subscribedNetwork;
        bool arenaReady, arenaRetrying;
        float lobbyDeadline;
        const float LobbyTimeout = 20f;
        bool initialized;
        int selectedHall, rankFilter, shopFilter;
        bool walletRefreshPending, bustCheckPending;
        RectTransform bustNotice;
        Coroutine bustNoticeAnimation;
        float nextWalletRefresh;
        public int CurrentPage { get; private set; } = -1;
        public RectTransform DesignRoot => design;

        public static BottomMenuView Install(MainSwipe legacy)
        {
            var host = legacy.transform;
            while (host && host.name != "PnlMainSwipe") host = host.parent;
            if (!host) return null;
            var existing = host.GetComponentInChildren<BottomMenuView>(true);
            if (existing) return existing;
            // Validate all required assets before disabling any legacy UI.
            var art = ArtNames.Select(n => Resources.Load<Texture2D>("Menu/" + n)).ToArray();
            var korean = Resources.Load<TMP_FontAsset>("Common/Fonts/Asset/NanumBarunGothic SDF");
            if (art.Any(t => !t) || !korean) { Debug.LogError("Bottom menu assets are missing; keeping legacy menu."); return null; }
            var rooms = host.GetComponentInChildren<RoomSwipe>(true);
            foreach (Transform child in host) child.gameObject.SetActive(false);
            var obj = new GameObject("BottomMenu", typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(host, false);
            Stretch((RectTransform)obj.transform);
            obj.GetComponent<Image>().color = Color.black;
            var view = obj.AddComponent<BottomMenuView>();
            view.font = korean; view.legacyRooms = rooms;
            Array.Copy(art, view.plates, art.Length);
            view.Build();
            return view;
        }

        void Build()
        {
            // The legacy font material has a fully dilated black underlay. It closes
            // Korean counters when the face itself is black on the new yellow ribbons.
            textMaterial = new Material(font.material);
            textMaterial.DisableKeyword("UNDERLAY_ON"); textMaterial.DisableKeyword("UNDERLAY_INNER");
            textMaterial.SetFloat("_OutlineWidth", 0); textMaterial.SetFloat("_FaceDilate", 0);
            textMaterial.SetFloat("_UnderlayDilate", 0);
            design = Node("Design", transform, 0, 0, Width, Height);
            design.anchorMin = design.anchorMax = design.pivot = new Vector2(.5f, .5f);
            design.anchoredPosition = Vector2.zero;
            backplate = Art("Backplate", design, plates[0], 0, 0, Width, Height);
            // A shared header/footer avoids any generative drift between pages.
            Crop("SharedHeader", design, plates[0], new Rect(0, 0, Width, 127));
            Crop("SharedFooter", design, plates[0], new Rect(0, 837, Width, 104));
            var headerArt=Resources.Load<Texture2D>("Menu/player-header");
            Art("PlayerHeaderArt",design,headerArt,45,0,620,130).uvRect=new Rect(48f/1197,(1315-488f)/1315,1135f/1197,238f/1315);
            var avatarArea = new Rect(62, 16, 94, 94);
            headerFallback = MatchAvatarReactions.Anonymous;
            var frame = Node("AvatarBackground", design, avatarArea.x, avatarArea.y, avatarArea.width, avatarArea.height);
            frame.gameObject.AddComponent<PlayerHeaderAvatarMask>();
            frame.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            var avatar = Box("EquippedAvatar", frame.transform, 0, 0, avatarArea.width, avatarArea.height, Color.white);
            avatar.sprite = headerFallback;
            headerPortrait = avatar.gameObject.AddComponent<EquipmentPortrait>();
            nickname = Text("Nickname", design, "", 181, 13, 400, 51, 39, Color.white, TextAlignmentOptions.MidlineLeft);
            nickname.enableAutoSizing = true; nickname.fontSizeMin = 22; nickname.fontSizeMax = 39;
            level = Text("Level", design, "", 184, 72, 78, 27, 23, Color.black, TextAlignmentOptions.Center);
            level.enableAutoSizing=true;level.fontSizeMin=15;level.fontSizeMax=23;
            progress=Node("ProgressFill",design,259,76,0,20).gameObject.AddComponent<PlayerHeaderProgress>();
            progress.SlantedStart=true;
            progress.raycastTarget=false;
            // Replace the compact painted currency slots with wider native slots.
            // Keep the approved gem/coin/+ artwork using UVs from the shared header.
            Box("WalletBackground", design, 775, 8, 760, 86, new Color(.015f, .015f, .02f));
            HeaderIcon("GemIcon", new Rect(941, 16, 88, 70), 780, 20, 70, 62);
            HeaderIcon("CoinIcon", new Rect(1246, 16, 74, 70), 1112, 20, 64, 62);
            HeaderIcon("GemPlusIcon", new Rect(1167, 23, 55, 55), 1052, 29, 48, 48);
            HeaderIcon("CoinPlusIcon", new Rect(1167, 23, 55, 55), 1475, 29, 48, 48);
            gems = Text("Gems", design, "", 855, 24, 190, 58, 32, Color.white, TextAlignmentOptions.MidlineRight);
            coins = Text("Coins", design, "", 1183, 24, 282, 58, 32, Color.white, TextAlignmentOptions.MidlineRight);
            foreach (var t in new[] { gems, coins })
            {
                t.enableAutoSizing = true; t.fontSizeMin = 22; t.fontSizeMax = 32;
                t.textWrappingMode = TextWrappingModes.NoWrap;
            }
            Hit("Profile", design, 50, 10, 550, 105, () => OpenPopup(GesPopConsist.Pop.NickCh));
            Hit("GemStore", design, 1048, 16, 60, 75, () => { shopFilter = 0; shopPage=0; SelectPage(4); });
            Hit("CoinStore", design, 1470, 16, 60, 75, () => {shopFilter=1;shopPage=0;SelectPage(4);});
            Hit("Settings", design, 1540, 10, 104, 98, Settings);
            body = Node("PageContent", design, 0, 127, Width, 710);
            // Body uses full-screen pixel coordinates so artists and code share the same measurements.
            Place(body, 0, 0, Width, Height);
            body.SetSiblingIndex(1);
            navIcon = Crop("SelectedIcon", design, plates[0], new Rect(115, 850, 80, 72));
            navIcon.color = Yellow;
            selection = Box("SelectedTab", design, 54, 927, 266, 7, Yellow).rectTransform;
            for (int i = 0; i < 5; i++)
            {
                int page = i;
                float[] tx = { 195, 480, 810, 1170, 1490 };
                float[] tw = { 100, 176, 183, 110, 110 };
                navLabels.Add(Text("NavLabel" + i, design, Labels[i], tx[i], 860, tw[i], 55, 28, Color.white));
                Hit("Nav" + i, design, i * Width / 5, 838, Width / 5, 103, () => {if(page==4){shopFilter=0;shopPage=0;}SelectPage(page);});
            }
            if(Application.isPlaying)operations=OperationsPanel.Install(design,font,false,()=>CurrentPage==0&&!modal&&!playerPage);
            if(operations)operations.BindMailbox(OpenRewardMailbox,()=>mailOwner==GameApiClient.UserId?mailItems.Length:0,UpdateMailBadge);
            initialized = true;
            RefreshUser(); Resize(); Subscribe();
            int initial = PracticeSceneFlow.ReturnToPracticeMenu ? (PracticeSceneFlow.SelectedMode == PracticeSceneFlow.Mode.MatchReplay ? 0 : 1) : (BackendDuty.Instance != null ? BackendDuty.Instance.mainP : 0);
            SelectPage(Mathf.Clamp(initial, 0, 4));
            if (PracticeSceneFlow.ReturnToPracticeMenu && PracticeSceneFlow.SelectedMode == PracticeSceneFlow.Mode.Stage)
            {
                if (StageMissions.IsUser) ShowSeriesStages();
                else SeriesHub(false);
            }
            if (Application.isPlaying) PracticeSceneFlow.ConsumeMenuReturn();
            if (Application.isPlaying && CurrentPage==0) SuggestAccountLink();
        }

        public void SelectPage(int page)
        {
            if (!initialized) return;
            if (operations && operations.Intercept(page)) return;
            bool enteringHome = page == 0 && CurrentPage != 0;
            bool enteringMultiplayer = page == 2 && CurrentPage != 2;
            CurrentPage = Mathf.Clamp(page, 0, 4);
            if (CurrentPage != 2 && bustNotice) HideBustNotice();
            ClosePlayerPage();CloseModal(); Clear(body);
            SyncMenuConnection();
            backplate.texture = plates[CurrentPage];
            for (int i = 0; i < navLabels.Count; i++) navLabels[i].color = i == CurrentPage ? Yellow : Color.white;
            float[] ix = { 115, 404, 728, 1093, 1417 };
            var crop = new Rect(ix[CurrentPage], 850, 80, 72);
            Place(navIcon.rectTransform, crop.x, crop.y, crop.width, crop.height);
            navIcon.uvRect = UV(crop);
            Place(selection, CurrentPage * Width / 5 + 22, 927, Width / 5 - 44, 7);
            if (CurrentPage == 0) Home();
            else if (CurrentPage == 1) Single();
            else if (CurrentPage == 2) Multiplayer();
            else if (CurrentPage == 3) Ranking();
            else Shop();
            RefreshUser();
            if (enteringHome) {LoadMailbox();if(operations)operations.Force();}
            if (enteringMultiplayer) CheckBustOnMultiplayerEntry();
            RefreshWalletFromServer();
        }

        void HeaderIcon(string name, Rect source, float x, float y, float width, float height)
        {
            var icon = Crop(name, design, plates[0], source);
            Place(icon.rectTransform, x, y, width, height);
        }

        void Home()
        {
            string[] labels = { "우편함", "보유장비", "시합 리플레이", "출석부", "친구", "길드" };
            for (int i = 0; i < labels.Length; i++)
            {
                int action = i; float x = new[] { 705f, 1030, 1360 }[i % 3]; float y = i < 3 ? 160 : 450;
                if (i == 2) {
                    // Replace the baked gift card completely with the approved
                    // pocketless replay artwork, including its single painted title.
                    var replayArt=Resources.Load<Texture2D>("Menu/home-replay");
                    if(replayArt)Art("MatchReplayArt",body,replayArt,1320,145,352,295).uvRect=UV(new Rect(1320,145,352,295));
                }
                Hit("HomeAction" + i, body, x, y, 280, 255, () => HomeAction(action));
                if(i!=2)Text("ActionLabel" + i, body, labels[i], x + 16, y + 191, 248, 69, 40, Color.white);
            }
            BuildMailBadge();
        }

        void HomeAction(int action)
        {
            if (action == 0) { if(operations && operations.MessageCount>0)operations.Messages();else OpenMailbox(); return; }
            if (action == 1) { OpenInventory(); return; }
            if (action == 2) { PracticeSceneFlow.Enter(PracticeSceneFlow.Mode.MatchReplay); return; }
            if (action == 3) { OpenPopup(GesPopConsist.Pop.Attendance); return; }
            if (action == 4) { OpenFriends(); return; }
            if (action == 5)
            {
                OpenGuild();
                return;
            }
        }

        void Single() => BuildPracticeMenu();

        public static bool CanEnter(SkillMatchData hall, long balance) => BackendChart.CanEnterArena(hall, balance);

        void Multiplayer() => BuildArenaCarousel();

        void EnterArena(SkillMatchData hall)
        {
            if (!CanEnter(hall, BackendGame.Instance.UserMainData.Coin))
            { Dialog("입장 조건", BackendChart.BypassArenaMaxCoin ? $"입장하려면 {hall.PrizeCoin:N0} 코인 이상이 필요합니다." : $"보유 코인이 {hall.PrizeCoin:N0} ~ {hall.MaxCoin:N0} 코인인 경우 입장할 수 있습니다."); return; }
            if (CurrentPage != 2 || !isActiveAndEnabled || !legacyRooms || !NetworkManager.LobbyReady ||
                IsEnteringFriendly || IsGuildWarSearching || LeavingAccount) return;
            // Keep the original matchmaking, waiting room, cancellation and match transition.
            legacyRooms.GotoWaitRoom(hall.HallIdx);
        }

        void OpenPopup(GesPopConsist.Pop popup)
        {
            // Legacy scene popup slots are empty. Use the existing API/cache with
            // native dialogs instead of opening an empty overlay or an absent slot.
            if (popup == GesPopConsist.Pop.Attendance) { Attendance(); return; }
            Profile();
        }

        [Serializable] sealed class ProfileEdit { public string NickName; public int AvatarIdx; }
        void Profile()=>OpenPlayerPage(0);

        RectTransform Dialog(string title, string message)
        {
            GameAudio.Play(SoundCue.Open, .4f);
            CloseModal();
            modal = Node("Modal", design, 0, 0, Width, Height);
            Box("Shade", modal, 0, 0, Width, Height, new Color(0, 0, 0, .82f)).raycastTarget = true;
            var panel = Node("Panel", modal, 416, 260, 840, 410);
            Assets.Scripts.Often.ModalBackdrop.Attach(modal.Find("Shade").GetComponent<UnityEngine.UI.Image>(),panel,CloseModal);
            Box("Border", panel, 0, 0, 840, 410, Yellow);
            Box("PanelBackground", panel, 4, 4, 832, 402, new Color(.035f, .04f, .055f));
            Text("Title", panel, title, 40, 30, 760, 62, 40, Yellow);
            Text("Message", panel, message, 55, 110, 730, 105, 28, Color.white, autoSize: true);
            return panel;
        }

        void CloseModal()
        {
            CloseGuildState();
            if (IsEnteringFriendly) { pendingFriendly = null; SyncMenuConnection(); }
            if (modal) { GameAudio.Play(SoundCue.Close, .35f); modal.gameObject.SetActive(false); Dispose(modal.gameObject); modal = null; }
        }
        void RefreshUser()
        {
            if (!initialized) return;
            if (Application.isPlaying && headerOwner != GameApiClient.UserId)
                ReadHeaderPortrait(GameApiClient.UserId);
            var data = BackendGame.Instance.UserMainData;
            nickname.text = string.IsNullOrWhiteSpace(UserInfo.DisplayName) ? "플레이어" : UserInfo.DisplayName;
            level.text = "Lv." + data.LvVel;
            gems.text = data.Jem.ToString("N0", CultureInfo.InvariantCulture);
            coins.text = data.Coin.ToString("N0", CultureInfo.InvariantCulture);
            int perLevel = BackendChart.commonCodeData.FirstOrDefault(c => c.ComCd == "LvPlayMax" && c.IsUse == "Y")?.ComVal ?? 0;
            progress.SetHeaderProgress(perLevel > 0 ? (float)data.LvProc / perLevel : 0);
        }
        async void ReadHeaderPortrait(string owner)
        {
            headerOwner = owner;
            int request = ++headerRequest;
            ShowHeaderCharacter(null);
            if (string.IsNullOrEmpty(owner)) return;
            try
            {
                var inventory = await GameApiClient.Request<ShopCatalogData>("/api/me/inventory");
                if (this && isActiveAndEnabled && request == headerRequest && owner == GameApiClient.UserId)
                    ShowHeaderCharacter(inventory?.Products?.FirstOrDefault(p => p.Kind == "Character" && p.Equipped));
            }
            catch (Exception)
            {
                if (this && request == headerRequest) headerOwner = null;
            }
        }

        void ShowHeaderCharacter(ShopProductData character)
        {
            string asset = character?.Emotions?.FirstOrDefault(e => e.Code == "기본")?.Asset;
            if (string.IsNullOrWhiteSpace(asset)) asset = character?.Thumbnail;
            headerPortrait.SetProfile(new MatchEquipmentProfile { Emotions = new[] { new MatchEquipmentEmotion { Code = "기본", Asset = asset } } });
            headerPortrait.Show("기본", headerFallback);
        }
        void UserDataChanged() { RefreshUser(); if(playerPage){DrawPlayerHeader();return;} if (CurrentPage == 2) RefreshArenaCards(); else if (CurrentPage == 3 && rankingOwner != GameApiClient.UserId) SelectPage(3); }
        void RoomCountsChanged(Dictionary<int, int> counts)
        {
            roomCounts.Clear(); foreach (var pair in counts) roomCounts[pair.Key] = pair.Value;
            if (CurrentPage == 2) RefreshArenaCards();
        }
        void Subscribe()
        {
            if (!initialized || !Application.isPlaying) return;
            BackendGame.Instance.onGameDataLoadEvent.RemoveListener(UserDataChanged);
            BackendGame.Instance.onGameDataLoadEvent.AddListener(UserDataChanged);
        }

        void SyncMenuConnection()
        {
            if (!Application.isPlaying || !initialized || !isActiveAndEnabled) return;
            bool arenas = CurrentPage == 2;
            bool requested = !LeavingAccount && (arenas || IsEnteringFriendly || IsGuildWarSearching);
            if (subscribedNetwork && !arenas)
            {
                subscribedNetwork.OnNetworkRoomUpdate -= RoomCountsChanged;
                subscribedNetwork = null;
                roomCounts.Clear();
            }
            NetworkManager.SetMultiplayerActive(requested);
            lobbyDeadline = Time.unscaledTime + LobbyTimeout;
            arenaReady = arenas && NetworkManager.LobbyReady;
            arenaRetrying = false;
            if (arenas && !subscribedNetwork && NetworkManager.TryGetExistingNetwork(out var network))
            {
                subscribedNetwork = network;
                network.OnNetworkRoomUpdate += RoomCountsChanged;
                if (arenaReady) network.GetRoomsInfo();
            }
        }

        void OnEnable()
        {
            FriendSocial.Menu=this;
            if(FriendSocial.Instance){FriendSocial.Instance.FriendsChanged+=RefreshFriends;FriendSocial.Instance.GuildChanged+=RefreshGuild;}
            if (!initialized) return;
            RefreshUser(); Subscribe(); SyncMenuConnection();
            nextWalletRefresh = 0;
            if (CurrentPage == 2) { RefreshArenaCards(); CheckBustOnMultiplayerEntry(); }
            if (CurrentPage == 3) SelectPage(3); else RefreshWalletFromServer();
        }
        void OnDisable()
        {
            rankingRequest++;
            ClosePlayerPage();
            headerRequest++;
            headerOwner = null;
            if(FriendSocial.Menu==this)FriendSocial.Menu=null;
            if(FriendSocial.Instance)FriendSocial.Instance.FriendsChanged-=RefreshFriends;
            if(FriendSocial.Instance)FriendSocial.Instance.GuildChanged-=RefreshGuild;
            if(guildRoot)CloseModal();
            BackendGame.Instance.onGameDataLoadEvent.RemoveListener(UserDataChanged);
            if (subscribedNetwork != null) subscribedNetwork.OnNetworkRoomUpdate -= RoomCountsChanged;
            subscribedNetwork = null;
            roomCounts.Clear();
            pendingFriendly = null;
            // The waiting panel replaces this menu before PUN has joined the room.
            if (!legacyRooms || !legacyRooms.OpeningRoom) NetworkManager.SetMultiplayerActive(false);
            HideBustNotice();
        }
        void HideBustNotice()
        {
            if (bustNoticeAnimation != null) StopCoroutine(bustNoticeAnimation);
            bustNoticeAnimation = null;
            if (bustNotice) { Dispose(bustNotice.gameObject); bustNotice = null; }
        }
        void LateUpdate()
        {
            if(playerPage && playerOwner!=GameApiClient.UserId)ClosePlayerPage();
            if (IsEnteringFriendly) TickFriendlyEntry();
            TickGuild();
            if (CurrentPage == 2)
            {
                bool ready = NetworkManager.LobbyReady;
                if (arenaReady && !ready) { roomCounts.Clear(); lobbyDeadline = Time.unscaledTime + LobbyTimeout; }
                bool retrying = !ready && Time.unscaledTime >= lobbyDeadline;
                if (arenaReady != ready || arenaRetrying != retrying)
                {
                    arenaReady = ready;
                    arenaRetrying = retrying;
                    RefreshArenaCards();
                }
            }
            TickMailbox();
            Resize();
            RefreshWalletFromServer();
            if (!initialized || CurrentPage != 2 || bustNotice) return;
            var notice = BackendGame.Instance.PendingBustNotice;
            if (notice != null) ShowBustNotice(notice.Remaining);
        }
        void OnApplicationFocus(bool focused)
        { if (focused && initialized && isActiveAndEnabled) { nextWalletRefresh = 0; RefreshWalletFromServer(); } }
        async void RefreshWalletFromServer()
        {
            if (!Application.isPlaying || !initialized || !isActiveAndEnabled || walletRefreshPending || bustCheckPending ||
                string.IsNullOrEmpty(GameApiClient.UserId) || Time.realtimeSinceStartup < nextWalletRefresh) return;
            walletRefreshPending = true;
            nextWalletRefresh = Time.realtimeSinceStartup + 30;
            try
            {
                // Periodic refresh only reads balances; support is checked on multiplayer entry.
                await BackendGame.Instance.LoadAsync();
            }
            catch (Exception) { /* Keep the last server balance on transient network failures. */ }
            finally { walletRefreshPending = false; }
        }
        async void CheckBustOnMultiplayerEntry()
        {
            if (!Application.isPlaying || !isActiveAndEnabled || bustCheckPending || string.IsNullOrEmpty(GameApiClient.UserId)) return;
            bustCheckPending = true;
            string owner = GameApiClient.UserId;
            try
            {
                // Let an existing balance read finish before applying the support response.
                while (walletRefreshPending) await Task.Delay(20);
                if (!this || !isActiveAndEnabled || CurrentPage != 2 || owner != GameApiClient.UserId) return;
                await BackendGame.Instance.CheckBustSupportAsync();
            }
            catch (Exception e) { Debug.LogWarning("파산 지원 확인 실패: " + e.Message); }
            finally { bustCheckPending = false; }
        }
        void ShowBustNotice(long remaining)
        {
            if (bustNoticeAnimation != null) StopCoroutine(bustNoticeAnimation);
            if (bustNotice) Dispose(bustNotice.gameObject);
            const float width = 720, height = 114;
            bustNotice = Node("BustSupportNotice", design, (Width - width) / 2, -height - 12, width, height);
            // Opaque backing guarantees the text area never reveals the arena behind it.
            Box("NoticeOpaqueFill", bustNotice, 50, 16, 620, 86, Color.black);
            var artwork = Resources.Load<Texture2D>("Menu/bust-notice");
            if (artwork)
            {
                var plate = Art("NoticeArtwork", bustNotice, artwork, 0, 0, width, height);
                // Crop transparent generation margins with UVs, preserving the source asset.
                plate.uvRect = new Rect(38f / 2172, 1 - 510f / 724, 2112f / 2172, 335f / 724);
            }
            else Box("NoticeFallback", bustNotice, 0, 0, width, height, Color.black);
            var message = Text("NoticeMessage", bustNotice, "파산지원 코인이 도착했습니다.", 164, 21, 490, 40, 29, new Color(1, .98f, .93f), TextAlignmentOptions.Center, true);
            message.fontStyle = FontStyles.Normal;
            message.textWrappingMode = TextWrappingModes.NoWrap;
            var uses = Text("NoticeRemaining", bustNotice, $"사용가능 횟수({remaining}회)", 285, 69, 181, 26, 19, Color.black, TextAlignmentOptions.Center, true);
            uses.fontStyle = FontStyles.Normal;
            uses.fontSizeMin = 12;
            uses.textWrappingMode = TextWrappingModes.NoWrap;
            bustNotice.SetAsLastSibling();
            if (Application.isPlaying) bustNoticeAnimation = StartCoroutine(AnimateBustNotice());
            else bustNotice.anchoredPosition = new Vector2((Width - width) / 2, -118);
        }
        IEnumerator AnimateBustNotice()
        {
            GameAudio.Play(SoundCue.Notify);
            // Unscaled time keeps the banner moving even if gameplay time is paused.
            var notice = BackendGame.Instance.PendingBustNotice;
            const float x = (Width - 720) / 2;
            for (float t = 0; t < .4f; t += Time.unscaledDeltaTime)
            {
                bustNotice.anchoredPosition = new Vector2(x, Mathf.Lerp(126, -118, Mathf.SmoothStep(0, 1, t / .4f)));
                yield return null;
            }
            bustNotice.anchoredPosition = new Vector2(x, -118);
            yield return new WaitForSecondsRealtime(3f);
            BackendGame.Instance.AcknowledgeBustNotice(notice);
            for (float t = 0; t < .4f; t += Time.unscaledDeltaTime)
            {
                bustNotice.anchoredPosition = new Vector2(x, Mathf.Lerp(-118, 126, Mathf.SmoothStep(0, 1, t / .4f)));
                yield return null;
            }
            Dispose(bustNotice.gameObject); bustNotice = null; bustNoticeAnimation = null;
        }
        void OnDestroy()
        {
            if(arenaBlueFrame)Dispose(arenaBlueFrame);
            if(arenaSelectionMaterial)Dispose(arenaSelectionMaterial);
            ReleaseShopTextures();
            if (textMaterial) { if (Application.isPlaying) Destroy(textMaterial); else DestroyImmediate(textMaterial); }
        }
        public void Resize()
        {
            if (!design) return;
            var parent = (RectTransform)transform;
            float scale = Mathf.Min(parent.rect.width / Width, parent.rect.height / Height);
            design.localScale = Vector3.one * Mathf.Max(.01f, scale);
        }

        static RectTransform Node(string name, Transform parent, float x, float y, float w, float h)
        {
            var obj = new GameObject(name, typeof(RectTransform)); obj.transform.SetParent(parent, false);
            var rect = (RectTransform)obj.transform; Place(rect, x, y, w, h); return rect;
        }
        static void Place(RectTransform r, float x, float y, float w, float h)
        { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); r.localScale = Vector3.one; }
        static void Stretch(RectTransform r)
        { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; r.localScale = Vector3.one; }
        static Image Box(string name, Transform parent, float x, float y, float w, float h, Color color)
        { var image = Node(name, parent, x, y, w, h).gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = false; return image; }
        static RawImage Art(string name, Transform parent, Texture texture, float x, float y, float w, float h)
        { var image = Node(name, parent, x, y, w, h).gameObject.AddComponent<RawImage>(); image.texture = texture; image.raycastTarget = false; return image; }
        static Rect UV(Rect r) => new Rect(r.x / Width, 1 - (r.y + r.height) / Height, r.width / Width, r.height / Height);
        static RawImage Crop(string name, Transform parent, Texture texture, Rect crop)
        { var image = Art(name, parent, texture, crop.x, crop.y, crop.width, crop.height); image.uvRect = UV(crop); return image; }
        TMP_Text Text(string name, Transform parent, string value, float x, float y, float w, float h, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool autoSize = false)
        {
            var text = Node(name, parent, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font; text.fontSharedMaterial = textMaterial;
            text.text = value; text.fontSize = size; text.fontStyle = FontStyles.Bold;
            text.color = color; text.alignment = align; text.raycastTarget = false; text.richText = false;
            text.enableAutoSizing = autoSize; text.fontSizeMin = 18; text.fontSizeMax = size;
            text.overflowMode = TextOverflowModes.Ellipsis;
            return text;
        }
        Button Hit(string name, Transform parent, float x, float y, float w, float h, UnityAction action)
        {
            var image = Box(name, parent, x, y, w, h, Color.white); image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = colors.highlightedColor = Color.clear;
            colors.selectedColor = Color.clear; colors.pressedColor = new Color(0, 0, 0, .3f);
            colors.disabledColor = new Color(0, 0, 0, .18f); colors.fadeDuration = 0; button.colors = colors;
            image.canvasRenderer.SetColor(Color.clear);
            button.onClick.AddListener(action); return button;
        }
        void SolidButton(string label, Transform parent, float x, float y, float w, float h, UnityAction action, bool selected = false)
        {
            Box(label + "Border", parent, x, y, w, h, selected ? Yellow : new Color(.7f, .7f, .7f));
            Box(label + "Fill", parent, x + 2, y + 2, w - 4, h - 4, selected ? Yellow : new Color(.06f, .06f, .07f));
            Hit(label, parent, x, y, w, h, action);
            Text(label + "Label", parent, label, x + 6, y, w - 12, h, 29, selected ? Color.black : Color.white);
        }
        static void Clear(Transform parent)
        { for (int i = parent.childCount - 1; i >= 0; i--) { var child = parent.GetChild(i).gameObject; child.SetActive(false); Dispose(child); } }
        static void Dispose(UnityEngine.Object obj) { if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj); }
    }
}
