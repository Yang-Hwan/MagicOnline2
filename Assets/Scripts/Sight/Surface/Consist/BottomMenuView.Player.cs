using System;
using System.Linq;
using System.Threading.Tasks;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Exert.Network;
using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys.GameData;
using Assets.Scripts.Prack.BackSys;
using Assets.Scripts.Sight.Surface.Pavilion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        RectTransform playerPage,playerBoard,playerHeader,playerRecords,playerLocker,playerDialog;
        TMP_Text playerStatus;
        MatchPlayerInfo playerInformation;
        ShopProductData[] playerItems=Array.Empty<ShopProductData>();
        string playerOwner;
        int playerRequest,playerTab,playerCuePage,playerCharacterPage;
        long playerMessageId,playerCharacterId;
        bool playerSaving,playerLoading;
        static readonly Color PlayerGreen=new Color(.035f,.32f,.23f),PlayerCream=new Color(1,.975f,.89f),PlayerLine=new Color(.76f,.69f,.49f);
        Texture2D PlayerBoardArt=>Resources.Load<Texture2D>("Menu/PlayerInfo/PaperBoard");
        bool PlayerCurrent(int request)=>this && isActiveAndEnabled && playerPage && playerPage.gameObject.activeInHierarchy && request==playerRequest && playerOwner==GameApiClient.UserId;
        void OpenPlayerPage(int tab=0)
        {
            CloseModal();ClosePlayerPage();
            playerCueScroll=0;playerOwner=GameApiClient.UserId;playerTab=Mathf.Clamp(tab,0,1);playerCuePage=playerCharacterPage=0;
            playerItems=Array.Empty<ShopProductData>();playerInformation=null;playerMessageId=0;
            playerPage=Node("PlayerPage",design,0,0,Width,Height);
            Box("OpaquePage",playerPage,0,0,Width,Height,Color.black).raycastTarget=true;
            var backdrop=Art("Stage atmosphere",playerPage,Resources.Load<Texture2D>("StageMissions/StageListBackground"),0,0,Width,Height);
            // The stage background is shared; cover its list-only footer with the locker panel.
            Hit("PlayerBack",playerPage,38,25,140,110,ClosePlayerPage);
            var heading=Text("Heading",playerPage,"선수정보",195,25,650,95,66,Color.white,TextAlignmentOptions.MidlineLeft);
            heading.fontStyle|=FontStyles.Italic;
            var wallet=BackendGame.Instance.UserMainData;
            PlayerActionFace("CoinPill",playerPage,985,43,285,82,false);
            PlayerCurrency(playerPage,"Coin",wallet.Coin,1005,61);
            PlayerCurrency(playerPage,"Jem",wallet.Jem,1380,61);
            playerBoard=Node("PlayerBoard",playerPage,50,160,1572,750);
            PlayerPanel("ProfileFrame",playerBoard,0,0,1572,205);
            playerHeader=Node("PlayerHeader",playerBoard,0,0,1572,205);
            playerRecords=Node("PlayerRecords",playerBoard,0,220,1572,157);
            PlayerPanel("LockerFrame",playerBoard,0,390,1572,360);
            playerLocker=Node("PlayerLocker",playerBoard,70,403,1430,327);
            playerStatus=Text("PlayerStatus",playerBoard,"불러오는 중…",30,754,1200,26,18,PlayerInk,TextAlignmentOptions.MidlineLeft,true);
            PlayerButton("PlayerRefresh",playerBoard,"새로고침",1310,708,220,37,()=>ReloadPlayerPage());
            DrawPlayerHeader();DrawPlayerRecords();DrawPlayerLocker();
            ReloadPlayerPage();
        }
        void ClosePlayerPage()
        {
            ClosePlayerDialog();playerRequest++;playerLoading=false;
            if(playerPage){playerPage.gameObject.SetActive(false);Dispose(playerPage.gameObject);playerPage=null;}
            playerOwner=null;playerInformation=null;playerItems=Array.Empty<ShopProductData>();
        }
        async void ReloadPlayerPage()
        {
            int request=++playerRequest;
            if(!playerPage)return;
            if(!Application.isPlaying || string.IsNullOrEmpty(playerOwner)){
                playerStatus.text="로그인 후 선수정보와 보유장비를 확인할 수 있습니다.";return;
            }
            playerLoading=true;playerStatus.text="선수정보와 사물함을 불러오는 중…";
            try {
                var information=GameApiClient.Request<MatchPlayerInfo>("/api/me/player-information");
                var inventory=GameApiClient.Request<ShopCatalogData>("/api/me/inventory");
                await Task.WhenAll(information,inventory);
                if(!PlayerCurrent(request))return;
                playerInformation=await information;playerItems=(await inventory)?.Products??Array.Empty<ShopProductData>();
                if(playerInformation.UserId!=playerOwner)throw new InvalidOperationException("PlayerChanged");
                playerStatus.text="장착 변경은 다음 경기·연습 입장부터 반영됩니다. 메시지는 여러 묶음을 선택할 수 있어요.";
                DrawPlayerHeader();DrawPlayerRecords();DrawPlayerLocker();
            } catch(Exception){if(PlayerCurrent(request))playerStatus.text="정보를 불러오지 못했습니다. 새로고침으로 다시 확인해 주세요.";}
            finally{if(PlayerCurrent(request))playerLoading=false;}
        }
        void PlayerCurrency(Transform parent,string kind,long value,float x,float y)
        {
            Art(kind+"Icon",parent,Resources.Load<Texture2D>("Gameplay/level-up-"+kind),x,y,40,35);
            Text(kind+"Balance",parent,value.ToString("N0"),x+47,y-1,200,40,27,Color.white,TextAlignmentOptions.MidlineLeft,true);
        }
        void PlayerHeading(Transform parent,string title,float x,float y,float w,float h)
        {
            var ribbon=Node("BrushTitle",parent,x,y,w,h).gameObject.AddComponent<PlayerBrushGraphic>();ribbon.color=Yellow;ribbon.raycastTarget=false;
            Text("Heading",parent,title,x,y,w,h,35,Color.black);
        }
        Button PlayerButton(string id,Transform parent,string label,float x,float y,float w,float h,UnityEngine.Events.UnityAction action,bool primary=true)
        {
            PlayerActionFace(id+"Face",parent,x,y,w,h,primary);
            Text(id+"Label",parent,label,x+8,y,w-16,h,24,primary?Color.black:PlayerInk,TextAlignmentOptions.Center,true);
            return Hit(id,parent,x,y,w,h,action);
        }
        void PlayerPencil(Transform parent,float x,float y,float size,Color color)
        {
            var graphic=Node("EditPencil",parent,x,y,size,size).gameObject.AddComponent<PlayerPencilGraphic>();graphic.color=color;graphic.raycastTarget=false;
        }
        EquipmentPortrait PlayerPortrait(string id,Transform parent,ShopProductData character,float x,float y,float size,string emotion="기본")
        {
            PlayerPanel(id+"Frame",parent,x-8,y-8,size+16,size+16);
            var image=Box(id,parent,x,y,size,size,Color.white);
            image.preserveAspect=true;
            var portrait=image.gameObject.AddComponent<EquipmentPortrait>();
            portrait.SetProfile(new MatchEquipmentProfile{Emotions=character?.Emotions?.Select(e=>new MatchEquipmentEmotion{Code=e.Code,Asset=e.Asset}).ToArray()??Array.Empty<MatchEquipmentEmotion>()});
            portrait.Show(emotion,MatchAvatarReactions.Anonymous);return portrait;
        }
        void DrawPlayerHeader()
        {
            if(!playerHeader)return;Clear(playerHeader);
            var cached=BackendGame.Instance.UserMainData;
            var coinLabel=playerPage.Find("CoinBalance")?.GetComponent<TMP_Text>();if(coinLabel)coinLabel.text=cached.Coin.ToString("N0");
            var gemLabel=playerPage.Find("JemBalance")?.GetComponent<TMP_Text>();if(gemLabel)gemLabel.text=cached.Jem.ToString("N0");
            var character=playerItems.FirstOrDefault(p=>p.Kind=="Character" && p.Equipped);
            PlayerPortrait("PlayerAvatar",playerHeader,character,30,24,154);
            Hit("ChangeCharacter",playerHeader,22,16,170,170,OpenPlayerCharacters);
            string name=playerInformation?.Nickname??(UserInfo.DisplayName??"플레이어");
            Text("PlayerNickname",playerHeader,name,230,27,585,64,46,Color.white,TextAlignmentOptions.MidlineLeft,true);
            PlayerPencil(playerHeader,851,40,40,PlayerInk);
            Hit("ChangeNickname",playerHeader,225,23,680,75,OpenPlayerNickname);
            int level=playerInformation?.Level??cached.LvVel,progress=playerInformation?.LevelProgress??cached.LvProc;
            int target=BackendChart.commonCodeData?.FirstOrDefault(c=>c.ComCd=="LvPlayMax" && c.IsUse=="Y")?.ComVal??0;
            PlayerActionFace("LevelBadge",playerHeader,230,120,145,43,true);
            Text("PlayerLevel",playerHeader,"Lv."+level,230,120,145,43,30,Color.black);
            AttendancePaper("LevelTrack",playerHeader,400,125,500,30,PlayerNavy,PlayerCyan,15,2);
            float fill=target>0?Mathf.Clamp01((float)progress/target):0;
            Node("LevelFill",playerHeader,404,129,492*fill,22).gameObject.AddComponent<PlayerHeaderProgress>().raycastTarget=false;
            Box("HeaderDivider",playerHeader,958,30,1.5f,145,PlayerCyan);
            Art("PrizeIcon",playerHeader,Resources.Load<Texture2D>("Gameplay/level-up-Coin"),1003,45,57,52);
            Text("PrizeHeading",playerHeader,"총 획득 상금",1078,35,350,42,28,PlayerInk,TextAlignmentOptions.MidlineLeft);
            Text("TotalPrize",playerHeader,playerInformation?.TotalPrize.ToString("N0")??"—",1003,100,510,65,49,Yellow,TextAlignmentOptions.MidlineLeft,true);
        }
        void DrawPlayerRecords()
        {
            if(!playerRecords)return;Clear(playerRecords);
            string[] titles={"전체 전적","3구 전적","4구 전적"};
            var records=new[]{playerInformation?.Total,playerInformation?.ThreeBall,playerInformation?.FourBall};
            for(int i=0;i<3;i++){
                float x=i*529;
                PlayerPanel("RecordFrame"+i,playerRecords,x,0,514,157);
                Text("RecordTitle"+i,playerRecords,titles[i],x+12,12,490,31,26,PlayerInk);
                Text("RecordRate"+i,playerRecords,records[i]==null?"—":records[i].WinRate.ToString("F1")+"%",x+12,43,490,64,46,Color.white,autoSize:true);
                Text("RecordSummary"+i,playerRecords,records[i]==null?"기록 확인 중":$"{records[i].Wins:N0}승 {records[i].Losses:N0}패 {records[i].Draws:N0}무",x+12,112,490,34,23,PlayerInk,TextAlignmentOptions.Center,true);
            }

        }
    }
}
