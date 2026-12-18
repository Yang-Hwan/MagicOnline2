using Assets.Scripts.Often;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Assets.Scripts.Exert.BackSys;
using Assets.Scripts.Prack.BackSys;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Sight.Surface.Consist
{
    public sealed partial class BottomMenuView
    {
        [Serializable] sealed class MailItem { public long PostId, Amount, ExpiresAt; public string Message, Currency; }
        [Serializable] sealed class MailClaim { public long Claimed; }
        readonly List<MailItem> mailSessionRows = new List<MailItem>();
        readonly HashSet<long> mailReceived = new HashSet<long>();
        RectTransform mailSession;
        MailboxLayout rewardLayout;
        [Serializable] sealed class MailList { public long ServerTime; public MailItem[] Rows; }
        readonly List<(MailItem item,TMP_Text text)> mailTimers = new List<(MailItem,TMP_Text)>();
        MailItem[] mailItems = Array.Empty<MailItem>();
        RectTransform mailBadge;
        RectTransform mailContent => rewardLayout?.Content;
        TMP_Text mailCountText,mailStatus;
        Button receiveAll;
        float nextMailTick, nextMailRefresh, mailClockStart;
        long serverTime;
        int mailQuery;
        bool mailBusy, mailLoaded, mailLoading;
        string mailOwner;
        long MailNow => serverTime + (long)(Time.realtimeSinceStartup - mailClockStart);

        void BuildMailBadge()
        {
            mailBadge=Node("ClaimableMailBadge",body,898,150,75,75);
            Art("Badge",mailBadge,Resources.Load<Texture2D>("Menu/Mail/Badge"),0,0,75,75);
            mailCountText=Text("Count",mailBadge, "",8,3,59,65,33,Color.white,TextAlignmentOptions.Center,true);
            UpdateMailBadge();
        }

        void UpdateMailBadge()
        {
            int rewards=mailLoaded && mailOwner==GameApiClient.UserId ? mailItems.Length : 0;
            int messages=operations?operations.MessageCount:0;
            rewardLayout?.Counts(rewards,messages);
            if(operations) operations.RefreshMailboxCounts(rewards,messages);
            if (!mailBadge) return;
            int count=rewards+messages;
            mailBadge.gameObject.SetActive(count>0);
            mailCountText.text=count.ToString("N0",CultureInfo.InvariantCulture);
        }

        void OpenMailbox() => OpenRewardMailbox(null);

        void OpenRewardMailbox(Action previous)
        {
            CloseModal();
            modal=Node("Mailbox",design,0,0,Width,Height);
            mailSession=modal;
            mailSessionRows.Clear(); mailReceived.Clear();
            rewardLayout=new MailboxLayout(modal,font,false,
                ()=>{ if(!mailBusy && operations){ CloseModal(); operations.Messages(); } },
                ()=>{ if(!mailBusy){ CloseModal(); previous?.Invoke(); } });
            UpdateMailBadge();
            mailStatus=rewardLayout.Label(rewardLayout.Panel,"MailStatus","",60,693,430,54,20,Color.white,true);
            receiveAll=rewardLayout.Footer("모두받기","모두 받기",()=>ClaimMail(null),MailActionGraphic.Icon.Gift);
            DrawMailRows(false);
            LoadMailbox();
        }

        void TickMailbox()
        {
            if(!Application.isPlaying || !initialized || CurrentPage!=0 || Time.realtimeSinceStartup<nextMailTick) return;
            nextMailTick=Time.realtimeSinceStartup+1;
            if(mailOwner!=GameApiClient.UserId)
            {
                mailItems=Array.Empty<MailItem>();mailSessionRows.Clear();mailReceived.Clear();mailLoaded=false;UpdateMailBadge();DrawMailRows(true);
            }
            if(mailLoaded && Array.Exists(mailItems,r=>r.ExpiresAt<=MailNow))
            {
                mailItems=Array.FindAll(mailItems,r=>r.ExpiresAt>MailNow);
                UpdateMailBadge(); DrawMailRows(true);
            }
            else if(mailContent) foreach(var row in mailTimers) row.text.text=MailTime(row.item.ExpiresAt);
            if(!mailLoading && !mailBusy && Time.realtimeSinceStartup>=nextMailRefresh) LoadMailbox();
        }

        string MailTime(long expiry)
        {
            long seconds=Math.Max(0,expiry-MailNow);
            if(seconds>=86400) return $"{seconds/86400}일 {seconds%86400/3600}시간";
            if(seconds>=3600) return $"{seconds/3600}시간 {seconds%3600/60}분";
            return $"{(seconds+59)/60}분";
        }

        async void LoadMailbox() { await ReadMail(); }

        async Task ReadMail()
        {
            string owner=GameApiClient.UserId;
            if(!Application.isPlaying || string.IsNullOrEmpty(owner)) return;
            int query=++mailQuery;
            mailLoading=true;nextMailRefresh=Time.realtimeSinceStartup+30;
            try
            {
                var reply=await GameApiClient.Request<MailList>("/api/me/mail");
                if(!this || query!=mailQuery || owner!=GameApiClient.UserId) return;
                mailOwner=owner;mailItems=reply.Rows??Array.Empty<MailItem>();
                serverTime=reply.ServerTime;mailClockStart=Time.realtimeSinceStartup;mailLoaded=true;
                UpdateMailBadge();DrawMailRows(true);
            }
            catch(Exception)
            {
                if(this && query==mailQuery && mailStatus) mailStatus.text="우편 목록을 다시 확인 중입니다.";
                if(this && query==mailQuery) nextMailRefresh=Time.realtimeSinceStartup+5;
            }
            finally { if(this && query==mailQuery) mailLoading=false; }
        }

        void DrawMailRows(bool preserveScroll)
        {
            if(!mailSession || !mailSession.gameObject.activeInHierarchy || modal!=mailSession) return;
            mailSessionRows.RemoveAll(r => !mailReceived.Contains(r.PostId) && !mailItems.Any(m => m.PostId == r.PostId));
            foreach(var item in mailItems)
                if(!mailSessionRows.Any(r => r.PostId == item.PostId)) mailSessionRows.Add(item);
            var display = mailSessionRows.ToArray();
            rewardLayout.Rows(display.Length,preserveScroll?rewardLayout.Offset:0);
            mailTimers.Clear();
            MailboxLayout.SetEnabled(receiveAll,!mailBusy && mailItems.Length>0,mailBusy?"받는 중…":"모두 받기");
            mailStatus.text=mailBusy?"수령 중…":!mailLoaded?"불러오는 중…":"";
            if(mailLoaded && display.Length==0)
                rewardLayout.Label(mailContent,"Empty","받을 수 있는 우편이 없습니다.",0,205,MailboxLayout.ListWidth,64,28,Color.white);
            for(int i=0;i<display.Length;i++)
            {
                var item=display[i];
                bool received=mailReceived.Contains(item.PostId);
                var row=rewardLayout.Row("Mail"+item.PostId,i,item.Message,received?"수령 완료":MailTime(item.ExpiresAt),received,false,out var time);
                if(!received) mailTimers.Add((item,time));
                rewardLayout.Amount(row,item.Currency,item.Amount,received);
                var button=rewardLayout.RowAction(row,"받기",received?"수령 완료":"받기",()=>ClaimMail(item.PostId),false);
                if(mailBusy || received) MailboxLayout.SetEnabled(button,false);
            }
        }

        async void ClaimMail(long? id)
        {
            if(mailBusy || !mailLoaded || mailOwner!=GameApiClient.UserId || !mailSession || modal!=mailSession) return;
            var opened=mailSession;
            string owner=GameApiClient.UserId;
            var queue=mailSessionRows.Where(r=>!mailReceived.Contains(r.PostId) && (!id.HasValue || r.PostId==id.Value)).ToArray();
            mailBusy=true; ++mailQuery;mailLoading=false;
            DrawMailRows(true);
            string error=null;
            bool walletChanged=false;
            try
            {
                foreach(var item in queue)
                {
                    if(!this || !opened || modal!=opened || owner!=GameApiClient.UserId) break;
                    var result=await GameApiClient.Request<MailClaim>($"/api/me/mail/{item.PostId}/claim","POST");
                    if(!this || owner!=GameApiClient.UserId) return;
                    walletChanged |= result != null && result.Claimed>0;
                    mailItems=mailItems.Where(r=>r.PostId!=item.PostId).ToArray();
                    UpdateMailBadge();
                    if(!opened || modal!=opened) break;
                    if(result==null || result.Claimed==0)
                    {
                        error="이미 수령했거나 기한이 지난 보상입니다.";
                        DrawMailRows(true);
                        continue;
                    }
                    mailReceived.Add(item.PostId);
                    GameAudio.Play(SoundCue.Reward, .65f);
                    DrawMailRows(true);
                    // Keep the currently processed row visible during a long receive-all queue.
                    int index=mailSessionRows.FindIndex(r=>r.PostId==item.PostId);
                        float y=index*MailboxLayout.RowHeight, offset=rewardLayout.Offset;
                        if(y<offset || y+MailboxLayout.RowHeight>offset+MailboxLayout.ListHeight)
                        mailContent.anchoredPosition=new Vector2(0,Mathf.Clamp(y,0,mailContent.sizeDelta.y-MailboxLayout.ListHeight));
                    await ShowMailReward(opened,item);
                }
            }
            catch(Exception) { error="수령 결과를 확인해 주세요. 목록을 다시 불러옵니다."; }
            finally
            {
                if(this)
                {
                    // Wallet refresh must not turn a successful receipt into a failed receipt.
                    if(walletChanged && owner==GameApiClient.UserId)
                        try { await BackendGame.Instance.LoadAsync(); }
                        catch(Exception) { error="보상은 수령했습니다. 보유 재화 갱신을 기다려 주세요."; }
                    if(this)
                    {
                        mailBusy=false;
                        await ReadMail();
                        if(this && opened && modal==opened)
                        {
                            DrawMailRows(true);
                            if(error!=null) mailStatus.text=error;
                        }
                    }
                }
            }
        }

        async Task ShowMailReward(RectTransform opened, MailItem item)
        {
            var overlay=Node("RewardOverlay",opened,0,0,Width,Height);
            var group=overlay.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts=true;group.interactable=false;
            Box("RewardDim",overlay,0,0,Width,Height,new Color(0,0,0,.58f)).raycastTarget=true;
            var light=Node("RewardRadiance",overlay,(Width-760)/2,(Height-670)/2,760,670).gameObject.AddComponent<MailRewardLightGraphic>();
            light.raycastTarget=false;
            var card=Node("RewardCard",overlay,(Width-400)/2,(Height-330)/2,400,330);
            // Nested translucent silhouettes create a soft halo without obscuring the inbox.
            for(int i=5;i>=1;i--)
                AttendancePaper("Glow"+i,card,-i*6,-i*6,400+i*12,330+i*12,new Color(1,.83f,.32f,.035f),Color.clear,28+i*5,0);
            AttendancePaper("Card",card,0,0,400,330,new Color(1,.98f,.90f),new Color(.78f,.61f,.28f),28,2);
            Text("Title",card,"보상 획득",35,22,330,40,28,AttendanceInk);
            rewardLayout.Currency(item.Currency,card,152,77,96,84);
            Text("Amount",card,"+"+item.Amount.ToString("N0",CultureInfo.InvariantCulture),24,167,352,58,44,AttendanceInk,TextAlignmentOptions.Center,true);
            string currency=item.Currency=="Coin"?"코인":item.Currency=="Jem"?"젬":item.Currency=="Gold"?"골드":item.Currency=="Cash"?"캐시":item.Currency;
            Text("Currency",card,currency,35,228,330,27,19,new Color(.43f,.52f,.41f));
            Box("Line",card,55,267,290,1,new Color(.83f,.76f,.58f));
            Text("Message",card,item.Message,25,279,350,32,23,AttendanceInk,TextAlignmentOptions.Center,true);
            float started=Time.realtimeSinceStartup;
            try
            {
                while(this && opened && modal==opened && overlay)
                {
                    float t=Time.realtimeSinceStartup-started;
                    if(t>=1) break;
                    light.Phase=t; light.SetVerticesDirty();
                    float enter=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.16f));
                    group.alpha=enter*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.78f)/.22f)));
                    float scale=Mathf.Lerp(.94f,1,enter);
                    card.localScale=Vector3.one*scale;
                    card.anchoredPosition=new Vector2((Width-400*scale)/2,-(Height-330*scale)/2);
                    await Task.Delay(16);
                }
            }
            finally { if(overlay) { overlay.gameObject.SetActive(false); Dispose(overlay.gameObject); } }
        }
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MailRewardLightGraphic : MaskableGraphic
    {
        public float Phase;
        static Color Gold(float alpha) => new Color(1,.75f,.22f,alpha);
        static Vector2 Direction(float angle) => new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
        static void Triangle(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc)
        {
            int n=vh.currentVertCount;vh.AddVert(a,ca,Vector2.zero);vh.AddVert(b,cb,Vector2.zero);vh.AddVert(c,cc,Vector2.zero);vh.AddTriangle(n,n+1,n+2);
        }
        static void Bloom(VertexHelper vh, Vector2 center, float rx, float ry, Color tint)
        {
            for(int i=0;i<64;i++)
            {
                Vector2 a=Direction(i*Mathf.PI/32),b=Direction((i+1)*Mathf.PI/32);
                Triangle(vh,center,center+Vector2.Scale(a,new Vector2(rx,ry)),center+Vector2.Scale(b,new Vector2(rx,ry)),tint,Color.clear,Color.clear);
            }
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();Vector2 center=rectTransform.rect.center;
            float pulse=.85f+.15f*Mathf.Sin(Phase*19);
            Bloom(vh,center,370,320,Gold(.65f*pulse));
            Bloom(vh,center,295,260,new Color(1,.93f,.60f,.72f));
            // Radial rays spread with the receipt, each with a different flicker phase.
            for(int i=0;i<44;i++)
            {
                float angle=i*2.39996f+Phase*.09f;
                float length=245+(i%7)*14+Phase*45;
                float a=(.16f+.15f*Mathf.Sin(i*3.1f+Phase*15))*pulse;
                Triangle(vh,center+Direction(angle)*80,center+Direction(angle-.018f)*length,center+Direction(angle+.018f)*length,Gold(a),Gold(0),Gold(0));
            }
            // Flowing golden ribbons outside the card, with soft luminous edges.
            for(int ribbon=0;ribbon<3;ribbon++)
            {
                Vector2 previous=Vector2.zero;
                for(int j=0;j<=72;j++)
                {
                    float angle=j/72f*Mathf.PI*2;
                    float wave=Mathf.Sin(angle*4-Phase*9+ribbon*2)*9;
                    Vector2 p=center+new Vector2(Mathf.Cos(angle)*(255+wave+ribbon*12),Mathf.Sin(angle)*(211+wave+ribbon*7));
                    if(j>0)
                    {
                        float alpha=(.12f+.28f*Mathf.Pow(Mathf.Max(0,Mathf.Sin(angle*3-Phase*13+ribbon)),4))*pulse;
                        Vector2 normal=(p-center).normalized*(1.5f+ribbon);
                        Triangle(vh,previous-normal,p-normal,p+normal,Gold(0),Gold(alpha),Gold(0));
                        Triangle(vh,previous-normal,p+normal,previous+normal,Gold(alpha),Gold(0),Gold(0));
                    }
                    previous=p;
                }
            }
            for(int i=0;i<30;i++)
            {
                float angle=i*2.39996f;
                Vector2 p=center+Vector2.Scale(Direction(angle),new Vector2(240+(i%4)*20+Phase*32,200+(i%5)*17+Phase*27));
                float flicker=.25f+.75f*Mathf.Pow(Mathf.Sin(Phase*16+i*2),2);
                float size=(4+i%4)*flicker;
                Bloom(vh,p,size*3,size*3,Gold(.55f*flicker));
                for(int k=0;k<4;k++)
                {
                    Vector2 tip=p+Direction(k*Mathf.PI/2)*size*1.8f;
                    Vector2 left=p+Direction(k*Mathf.PI/2-.78f)*size*.28f;
                    Vector2 right=p+Direction(k*Mathf.PI/2+.78f)*size*.28f;
                    Triangle(vh,left,tip,right,new Color(1,1,.84f,flicker),Gold(.1f),new Color(1,1,.84f,flicker));
                }
            }
        }
    }

}
