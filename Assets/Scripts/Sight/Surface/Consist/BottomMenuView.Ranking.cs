using System;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Prack.BackSys;
using Assets.Scripts.Prack.BackSys.GameData;
using Assets.Scripts.Sight.Surface.Pavilion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        // JsonUtility populates the public fields from a single leaderboard response.
#pragma warning disable 0649
        [Serializable] sealed class RankingItem
        {
            public string PlayerId, NickName, Portrait;
            public int AvatarIdx, Wins, Draws, Losses;
            public float WinRate;
            public long Rank, Rp;
            public string Record => $"{Wins}승 {Draws}무 {Losses}패";
        }
        [Serializable] sealed class RankingPage
        {
            public string Period, Ball;
            public RankingItem[] Top;
            public RankingItem Me;
        }
#pragma warning restore 0649
        int rankPeriod, rankingRequest;
        string rankingOwner;
        static readonly string[] RankPeriods = { "weekly", "monthly", "alltime" };
        static readonly string[] RankSports = { "all", "3", "4" };
        static readonly Color RankInk = new Color(.052f, .056f, .073f);
        static readonly Color RankPanel = new Color(.113f, .124f, .155f);

        void Ranking()
        {
            string[] periods = { "주간", "월간", "누적" };
            string[] sports = { "전체", "3구", "4구" };
            Box("RankTabs", body, 441, 194, 781, 70, RankInk);
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                SolidButton(periods[i], body, 556 + i * 188, 131, 182, 56,
                    () => { rankPeriod = index; SelectPage(3); }, rankPeriod == i);
                SolidButton(sports[i], body, 447 + i * 258, 199, 254, 60,
                    () => { rankFilter = index; SelectPage(3); }, rankFilter == i);
            }
            Box("RankBoard", body, 342, 275, 983, 410, RankInk);
            Box("RankFooter", body, 342, 695, 983, 68, RankInk);
            var root = Node("Ranking", body, 343, 275, 981, 488);
            Text("Loading", root, "순위를 불러오는 중입니다.", 20, 143, 940, 90, 31, Color.white);
            rankingOwner = GameApiClient.UserId;
            if (Application.isPlaying) LoadRanking(root, ++rankingRequest, rankingOwner);
        }

        bool RankingCurrent(RectTransform root, int request, string owner) =>
            this && isActiveAndEnabled && CurrentPage == 3 && request == rankingRequest &&
            owner == GameApiClient.UserId && root && root.gameObject.activeInHierarchy;

        async void LoadRanking(RectTransform root, int request, string owner)
        {
            var period = RankPeriods[rankPeriod];
            var ball = RankSports[rankFilter];
            RankingPage page;
            try
            {
                page = await GameApiClient.Request<RankingPage>($"/api/rankings?period={period}&ball={ball}&limit=100");
                if (page?.Top == null || page.Period != period || page.Ball != ball)
                    throw new InvalidOperationException("Invalid ranking response");
            }
            catch (Exception)
            {
                if (RankingCurrent(root, request, owner)) DrawRanking(root, null);
                return;
            }
            if (RankingCurrent(root, request, owner)) DrawRanking(root, page);
        }

        void DrawRanking(RectTransform root, RankingPage page)
        {
            Clear(root);
            if (page == null)
            {
                Text("Error", root, "순위를 불러오지 못했습니다.", 20, 112, 940, 72, 31, Color.white);
                SolidButton("다시 시도", root, 363, 212, 255, 64, () => SelectPage(3), true);
                return;
            }
            if (page.Top.Length == 0)
                Text("Empty", root, "아직 이 순위에 참가한 선수가 없습니다.", 20, 143, 940, 90, 31, Color.white);
            else
            {
                for (int i = 0; i < Mathf.Min(3, page.Top.Length); i++) Podium(root, page.Top[i], i);
                if (page.Top.Length > 3) RankList(root, page.Top);
                else
                    Text("FirstPlayers", root, "멀티플레이 경기가 끝나면 순위에 반영됩니다.", 20, 225, 940, 76, 26, Color.white);
            }
            if (page.Me != null && page.Me.Rank > 0)
                RankLine(root, true)(page.Me, 422);
            else
                Text("Unranked", root, "내 순위    ·    미참가", 0, 420, 981, 68, 29, Yellow);
        }

        Action<RankingItem> RankPortrait(Transform parent, float x, float y, float size)
        {
            var image = Box("Avatar", parent, x, y, size, size, Color.white);
            image.preserveAspect = true;
            var portrait = image.gameObject.AddComponent<EquipmentPortrait>();
            return player =>
            {
                string asset = player.Portrait;
                if (string.IsNullOrWhiteSpace(asset) && player.AvatarIdx > 1)
                    asset = "Menu/Friends/Avatar" + player.AvatarIdx;
                portrait.SetProfile(new MatchEquipmentProfile {
                    Emotions = new[] { new MatchEquipmentEmotion { Code = "기본", Asset = asset } }
                });
                portrait.Show("기본", headerFallback);
            };
        }

        void Podium(RectTransform root, RankingItem player, int index)
        {
            float x = index == 0 ? 332 : index == 1 ? 7 : 657;
            float y = index == 0 ? 4 : index == 1 ? 16 : 24;
            Color tint = index == 0 ? Yellow : index == 1 ? new Color(.83f,.87f,.93f) : new Color(1,.64f,.38f);
            var card = Node("Podium" + player.Rank, root, x, y, 317, 166 - y);
            Box("Panel", card, 0, 0, 317, 166 - y, index == 0 ? new Color(.19f,.16f,.075f) : RankPanel);
            Box("Accent", card, 0, 0, 317, 5, tint);
            var medal = Art("Medal", card, plates[3], 12, 12, 72, 54);
            medal.uvRect = UV(new Rect(430, 333 + 72 * index, 81, 61));
            Text("Place", card, player.Rank.ToString(), 12, 10, 72, 54, 29, Color.black);
            RankPortrait(card, 18, 72, 59)(player);
            Text("Name", card, player.NickName, 91, 11, 217, 42, 28, Color.white, autoSize: true);
            Text("Points", card, $"{player.Rp:N0} RP", 91, 51, 217, 47, 32, tint, autoSize: true);
            Text("Record", card, $"{player.Record}   {player.WinRate:0.#}%", 86, 96, 225, 40, 21, Color.white, autoSize: true);
            Hit("Player", card, 0, 0, 317, 166 - y, () => RankingProfile(player));
        }

        void RankList(RectTransform root, RankingItem[] top)
        {
            Box("Head", root, 0, 170, 981, 40, RankPanel);
            Text("Rank", root, "순위", 0, 170, 113, 40, 22, Color.white);
            Text("Player", root, "선수", 113, 170, 300, 40, 22, Color.white);
            Text("Record", root, "승 · 무 · 패", 413, 170, 258, 40, 22, Color.white);
            Text("Rate", root, "승률", 671, 170, 130, 40, 22, Color.white);
            Text("RP", root, "RP", 801, 170, 180, 40, 22, Yellow);
            var viewport = Box("RankScroll", root, 0, 211, 981, 198, RankInk);
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport.rectTransform;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 48;
            const int height = 66;
            int count = top.Length - 3;
            var content = scroll.content = Node("Rows", scroll.viewport, 0, 0, 981, count * height);
            // Only bind the visible rows plus one for partial scroll offsets.
            var rows = new Action<RankingItem, float>[Mathf.Min(count, 4)];
            for (int i = 0; i < rows.Length; i++) rows[i] = RankLine(content, false);
            int first = -1;
            void Rebind(Vector2 position)
            {
                int next = Mathf.Clamp(Mathf.FloorToInt(content.anchoredPosition.y / height), 0, count - rows.Length);
                if (next == first) return;
                first = next;
                for (int i = 0; i < rows.Length; i++) rows[i](top[first + 3 + i], (first + i) * height);
            }
            scroll.onValueChanged.AddListener(Rebind);
            Rebind(Vector2.zero);
        }

        Action<RankingItem, float> RankLine(Transform parent, bool mine)
        {
            var row = Node(mine ? "Me" : "Row", parent, 0, 0, 981, 65);
            var fill = Box("Fill", row, 0, 0, 981, 65, RankInk);
            var rank = Text("Rank", row, "", 0, 0, 113, 65, 26, mine ? Yellow : Color.white, autoSize: true);
            var avatar = RankPortrait(row, 113, 6, 53);
            var nickname = Text("Name", row, "", 179, 0, 231, 65, 25, Color.white, TextAlignmentOptions.MidlineLeft, true);
            var record = Text("Record", row, "", 413, 0, 258, 65, 24, Color.white, autoSize: true);
            var rate = Text("Rate", row, "", 671, 0, 130, 65, 25, Color.white);
            var points = Text("RP", row, "", 801, 0, 180, 65, 27, Yellow, autoSize: true);
            RankingItem bound = null;
            Hit("Player", row, 0, 0, 981, 65, () => RankingProfile(bound));
            return (player, y) =>
            {
                bound = player;
                row.anchoredPosition = new Vector2(0, -y);
                fill.color = mine ? new Color(.15f, .13f, .04f) : player.Rank % 2 == 0 ? RankInk : RankPanel;
                rank.text = (mine ? "나  " : "") + player.Rank + "위";
                avatar(player);
                nickname.text = player.NickName;
                record.text = player.Record;
                rate.text = $"{player.WinRate:0.#}%";
                points.text = $"{player.Rp:N0}";
            };
        }

        async void RankingProfile(RankingItem player)
        {
            var panel = Dialog("선수 정보", "선수 정보를 불러오는 중입니다.");
            int request = rankingRequest;
            string owner = GameApiClient.UserId;
            var message = panel.Find("Message").GetComponent<TMP_Text>();
            SolidButton("닫기", panel, 305, 320, 230, 60, CloseModal);
            UserMainData profile;
            try
            {
                profile = await GameApiClient.Request<UserMainData>("/api/players/" + Uri.EscapeDataString(player.PlayerId));
                if (profile == null) throw new InvalidOperationException("Missing player");
            }
            catch (Exception)
            {
                if (!RankingCurrent(panel, request, owner)) return;
                message.text = "선수 정보를 불러오지 못했습니다.";
                SolidButton("다시 시도", panel, 305, 236, 230, 60, () => RankingProfile(player), true);
                return;
            }
            if (!RankingCurrent(panel, request, owner)) return;
            message.gameObject.SetActive(false);
            RankPortrait(panel, 77, 112, 161)(player);
            Text("Name", panel, $"Lv.{profile.LvVel}   {profile.NickName}", 254, 96, 538, 60, 33, Color.white, autoSize: true);
            Text("Three", panel, $"3구 누적    {profile.Ball_3_Win}승  {profile.Ball_3_Draw}무  {profile.Ball_3_Lose}패", 254, 168, 538, 52, 27, Color.white, autoSize: true);
            Text("Four", panel, $"4구 누적    {profile.Ball_4_Win}승  {profile.Ball_4_Draw}무  {profile.Ball_4_Lose}패", 254, 226, 538, 52, 27, Color.white, autoSize: true);
        }
    }
}
