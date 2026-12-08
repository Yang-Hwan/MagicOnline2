using System;
using System.Linq;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Often;
using Assets.Scripts.Prack.BackSys;
using TMPro;
using UnityEngine;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        RectTransform PurchaseDialog(string title, bool complete=false, float height=620)
        {
            var panel=Dialog("", "");Clear(panel);
            Place(panel,(Width-940)/2,(Height-height)/2,940,height);
            MessagePanel("DialogFrame",panel,0,0,940,height,Yellow,new Color(.025f,.028f,.035f),28,3);
            MessagePanel("PurchaseHeader",panel,8,8,924,78,Color.clear,new Color(.065f,.07f,.08f),20,0);
            // Small slanted accents echo the shop artwork without competing with the product.
            for(int i=0;i<3;i++)
            {
                var stripe=Box("HeaderStripe"+i,panel,30+i*19,25,9,38,Yellow);
                stripe.rectTransform.localRotation=Quaternion.Euler(0,0,-35);
            }
            Box("HeaderRule",panel,32,87,876,2,new Color(.55f,.49f,.08f));
            Text("Title",panel,title,150,21,640,53,38,Color.white);
            if(complete)
            {
                MessagePanel("SuccessBadge",panel,270,29,38,38,Yellow,Yellow,19,0);
                var a=Box("CheckShort",panel,279,47,12,5,Color.black);a.rectTransform.localRotation=Quaternion.Euler(0,0,-45);
                var b=Box("CheckLong",panel,286,48,22,5,Color.black);b.rectTransform.localRotation=Quaternion.Euler(0,0,45);
            }
            return panel;
        }

        string PurchaseKind(ShopProductData p) => p.Kind=="Cue"?"큐대":p.Kind=="Character"?"캐릭터":p.Kind=="MessagePack"?"메시지묶음":p.Kind=="CoinPack"?"코인":"상품";

        void PurchaseArtwork(ShopProductData p,Transform panel,ShopPurchaseResult receipt=null)
        {
            Text("PurchaseName",panel,p?.Name??"구매 상품",65,108,810,48,34,Color.white,autoSize:true);
            MessagePanel("ProductShowcase",panel,40,171,860,146,new Color(.65f,.57f,.08f),new Color(.045f,.05f,.06f),18,2);
            if(p==null)return;
            if(p.Kind=="Cue")
            {
                var image=Art("PurchaseCue",panel,null,65,195,810,96);image.color=Color.clear;
                var placeholder=Text("PurchaseArtPlaceholder",panel,"이미지 준비 중",65,205,810,60,24,Color.gray);
                string asset=CueShopPresentation.DisplayKey(string.IsNullOrWhiteSpace(p.Thumbnail)?p.Visual:p.Thumbnail);
                if(Application.isPlaying)StartCoroutine(LoadShopImage(asset,image,placeholder));
                else {var local=DailyCueArt.Load(asset??"");if(local)SetShopImage(local,image,placeholder);}
                // Shop-only display art remains independent from the equipped skin.
                MessagePanel("GradeBadge",panel,795,123,78,32,Yellow,new Color(.06f,.06f,.03f),10,1);
                Text("PurchaseContents",panel,CueShopPresentation.Grade(p)+"급",797,123,74,32,23,Yellow);
                // Leave room for the grade badge even with long localized product names.
                var name=panel.Find("PurchaseName").GetComponent<TMP_Text>();Place(name.rectTransform,90,108,680,48);
            }
            else if(p.Kind=="MessagePack")
            {
                DrawMessageFace(p,panel,170,185,116);
                Text("PurchasePersonality",panel,MessagePersonality(p),315,199,480,44,30,Color.white,TextAlignmentOptions.MidlineLeft,true);
                Text("PurchaseContents",panel,$"메시지 {p.Messages?.Length??0}종",315,248,480,36,25,Yellow,TextAlignmentOptions.MidlineLeft);
            }
            else if(p.Kind=="Character")
            {
                DrawCharacterArt(p.Emotions?.FirstOrDefault(e=>e.Code=="기본")?.Asset??p.Thumbnail,panel,"PurchasePortrait",170,185,116,116);
                Text("PurchaseContents",panel,$"감정 {p.Emotions?.Length??0}종 포함",315,220,480,44,28,Yellow,TextAlignmentOptions.MidlineLeft);
            }
            else
            {
                var icon=Art("PurchaseCoin",panel,Resources.Load<Texture2D>("Gameplay/level-up-Coin"),185,187,110,110);
                icon.raycastTarget=false;
                long coins=receipt!=null?receipt.GrantedCoin:p.CoinAmount+p.CoinBonus;
                Text("PurchaseContents",panel,$"{coins:N0} 코인",325,200,470,45,34,Yellow,TextAlignmentOptions.MidlineLeft,true);
                Text("CoinDetail",panel,receipt!=null?$"보유 코인 {receipt.BalanceCoin:N0}개":p.CoinBonus>0?$"보너스 {p.CoinBonus:N0}개 포함":"구매 후 바로 지급됩니다",325,250,470,34,23,Color.white,TextAlignmentOptions.MidlineLeft,true);
            }
        }

        void PurchaseMoney(Transform panel,string name,string label,string value,float y,bool primary)
        {
            MessagePanel(name+"Band",panel,80,y,780,54,primary?Yellow:Color.clear,primary?new Color(.04f,.045f,.055f):new Color(.1f,.11f,.13f),12,primary?1.5f:0);
            Art(name+"Gem",panel,Resources.Load<Texture2D>("Gameplay/level-up-Jem"),100,y+10,36,34).raycastTarget=false;
            Text(name+"Label",panel,label,150,y,300,54,26,primary?Color.white:new Color(.7f,.72f,.75f),TextAlignmentOptions.MidlineLeft);
            Text(name,panel,value,450,y,385,54,28,Color.white,TextAlignmentOptions.MidlineRight,true);
        }

        void ConfirmUnifiedShopPurchase(ShopProductData p)
        {
            var panel=PurchaseDialog(PurchaseKind(p)+" 구매");PurchaseArtwork(p,panel);
            Text("PurchaseQuestion",panel,"이 상품을 구매하시겠습니까?",60,337,820,44,29,Color.white);
            PurchaseMoney(panel,"PurchasePrice","구매 금액",p.PriceGem==0?"무료":$"{p.PriceGem:N0}",397,true);
            long balance=BackendGame.Instance.UserMainData.Jem;
            PurchaseMoney(panel,"PurchaseBalance","보유 보석",balance>=p.PriceGem?$"{balance:N0} → {balance-p.PriceGem:N0}":$"{balance:N0} · 보석 부족",459,false);
            MessageShopButton("CancelEquipmentPurchase",panel,"취소",80,541,365,58,CloseModal,false);
            MessageShopButton("ConfirmEquipmentPurchase",panel,"구매 확정",465,541,395,58,()=>
            {
                if(shopBuying || PendingShopPurchase()!=null)return;
                var input=new ShopPurchaseInput{RequestId=Guid.NewGuid().ToString(),ProductId=p.Id,ExpectedPriceGem=p.PriceGem,ExpectedRevision=p.Revision};
                PlayerPrefs.SetString(ShopPendingKey,JsonUtility.ToJson(input));PlayerPrefs.Save();PurchaseShop(input);
            },true);
            MessageShopButton("PurchaseClose",panel,"×",855,23,52,48,CloseModal,false);
        }

        void ShowUnifiedShopResult(ShopProductData p,ShopPurchaseResult receipt,string message)
        {
            if(receipt==null){ShowShopPurchaseNotice("구매 안내",message,true);return;}
            var panel=PurchaseDialog(receipt.AlreadyProcessed?"구매 내역 확인":"구매 완료",true);PurchaseArtwork(p,panel,receipt);
            string added=receipt.GrantedCoin>0?$"코인 {receipt.GrantedCoin:N0}개가 지급되었습니다.":"보유 목록에 추가되었습니다.";
            Text("PurchaseAdded",panel,receipt.AlreadyProcessed?"기존 구매 내역입니다. 추가 결제되지 않았습니다.":added,60,337,820,44,28,Color.white,autoSize:true);
            PurchaseMoney(panel,"PurchasePrice","사용 보석",$"{receipt.PaidGem:N0}",397,true);
            PurchaseMoney(panel,"PurchaseBalance","남은 보석",$"{receipt.BalanceGem:N0}",459,false);
            MessageShopButton("PurchaseResultOk",panel,"확인",80,541,780,58,CloseModal,true);
        }

        void ShowShopPurchaseNotice(string title,string message,bool dismiss)
        {
            var panel=PurchaseDialog(title,false,390);
            var text=Text("PurchaseNotice",panel,message,70,117,800,150,28,Color.white,autoSize:true);
            text.textWrappingMode=TextWrappingModes.Normal;
            if(dismiss)MessageShopButton("PurchaseResultOk",panel,"확인",180,300,580,58,CloseModal,true);
        }
    }
}
