using System;
using System.Linq;
using System.Threading.Tasks;
using Assets.Scripts.Exert.BackSys;
using UnityEngine;
using Assets.Scripts.Sight.Surface.Consist;
using MailboxLayout = Assets.Scripts.Sight.Surface.Consist.BottomMenuView.MailboxLayout;
using Icon = Assets.Scripts.Sight.Surface.Consist.MailActionGraphic.Icon;
using static Assets.Scripts.Exert.BackSys.ServiceStatus;

namespace Assets.Scripts.Often
{
    public sealed partial class OperationsPanel
    {
        [Serializable] sealed class Letter
        {
            public long Id,TicketId,RewardAmount;
            public string Kind,Subject,Body,SentAt,ExpiresAt,RewardCurrency;
            public bool Popup,Read,RewardClaimed;
            public string Category=>Kind=="Reply"?"답변 알림":Kind=="Important"?"중요 안내":"운영팀 안내";
        }
        [Serializable] sealed class Inbox { public Letter[] Rows; }
        Letter[] letters=Array.Empty<Letter>();
        Action<Action> rewards;
        Action notify;
        MailboxLayout inboxLayout;
        Func<int> rewardsCount;
        bool inboxFailed;
        int inboxRequest;
        public int MessageCount=>letters.Count(m=>!m.Read);
        public void BindMailbox(Action<Action> open,Func<int> count,Action changed)
        { rewards=open;rewardsCount=count;notify=changed; }
        internal void RefreshMailboxCounts(int rewardCount,int messageCount) => inboxLayout?.Counts(rewardCount,messageCount);

        void OpenRewards(Action previous=null)
        {
            CloseReader();
            rewards(previous);
        }

        MailboxLayout InboxFrame(Action previous=null)
        {
            Remove(ref reader);
            reader=Rect("Mailbox",host,0,0,W,H);
            readerBack=previous??CloseReader;
            inboxLayout=new MailboxLayout(reader,font,true,()=>OpenRewards(),readerBack,previous);
            inboxLayout.Counts(rewardsCount(),MessageCount);
            return inboxLayout;
        }
        void ClearInbox()
        {
            letters=Array.Empty<Letter>();inboxRequest++;notify?.Invoke();
        }
        async Task FetchInbox()
        {
            int op=revision,request=++inboxRequest;
            try{
                var result=await GameApiClient.Request<Inbox>("/api/me/messages",timeoutSeconds:6);
                if(!this||op!=revision||request!=inboxRequest)return;
                letters=result.Rows??Array.Empty<Letter>();inboxFailed=false;notify?.Invoke();
            }catch(Exception){if(this&&op==revision&&request==inboxRequest)inboxFailed=true;}
        }
        public async void Messages()
        {
            InboxFrame();var layer=reader;
            CenterText("메시지를 불러오고 있습니다.");
            await FetchInbox();
            if(this&&layer&&reader==layer)InboxList(0);
        }
        void CenterText(string text)=>Label(reader,"Status",text,214,419,1244,102,34,Muted);
        void Pager(int index,int count,Action<int> go)
        {
            if(count<2)return;
            if(index>0)ButtonAt(reader,"Previous","<",613,784,110,61,()=>go(index-1),false);
            Label(reader,"Page",(index+1)+" / "+count,730,782,212,63,27,Muted);
            if(index+1<count)ButtonAt(reader,"Next",">",949,784,110,61,()=>go(index+1),false);
        }
        void InboxList(int offset)
        {
            var view=InboxFrame();
            if(inboxFailed)
            {
                CenterText("메시지를 불러오지 못했습니다.");
                view.Footer("Retry","다시 시도",Messages);
                return;
            }
            view.Rows(letters.Length,offset);
            if(letters.Length==0) CenterText("받은 메시지가 없습니다.");
            for(int i=0;i<letters.Length;i++)
            {
                var item=letters[i];
                var row=view.Row("Letter"+item.Id,i,item.Subject,TimeText(item.SentAt),item.Read,!item.Read,out _);
                if(item.RewardAmount>0 && !item.RewardClaimed)
                    view.Amount(row,item.RewardCurrency,item.RewardAmount,false);
                else
                {
                    var color=item.Read?MailboxLayout.Pale:item.Kind=="Important"?Gold:item.Kind=="Reply"?Ice:Color.white;
                    view.Label(row,"Kind",item.RewardClaimed?"수령 완료":item.Category,910,0,167,60,21,color);
                }
                var label=item.Kind=="Reply"?"답변 보기":item.Read?"보기":"읽기";
                view.RowAction(row,"Open",label,()=>OpenLetter(item,Mathf.RoundToInt(view.Offset),false),true,item.Read);
            }
            long through=letters.Length>0?letters[0].Id:0;
            UnityEngine.UI.Button readAll=null;
            readAll=view.Footer("ReadAll","모두 읽음",()=>{
                MailboxLayout.SetEnabled(readAll,false);
                ReadAll(through,view);
            },Icon.Read);
            MailboxLayout.SetEnabled(readAll,MessageCount>0);
        }

        async void ReadAll(long through,MailboxLayout view)
        {
            var layer=reader;int op=revision;
            try
            {
                await GameApiClient.Request<object>("/api/me/messages/read-all?through="+through,"POST");
                if(!this||op!=revision)return;
                foreach(var item in letters)if(item.Id<=through)item.Read=true;
                notify?.Invoke();
                if(reader==layer)InboxList(Mathf.RoundToInt(view.Offset));
            }
            catch(Exception){if(this&&layer&&layer==reader)Messages();}
        }
        void ShowImportant()
        {
            var item=letters.FirstOrDefault(x=>x.Kind=="Important"&&x.Popup&&!x.Read&&!shown.Contains("message/"+x.Id));
            if(item==null)return;
            shown.Add("message/"+item.Id);readerBack=CloseReader;
            reader=Layer("ImportantMessage");
            Panel(reader,"Border",320,218,1032,503,Edge);Panel(reader,"Card",326,224,1020,491,Ink);
            Label(reader,"Title","중요 메시지",396,282,880,82,51,Gold);
            Label(reader,"Sender","매직쿠션 운영팀이 보낸 메시지가 있습니다.",357,393,958,119,36,Color.white);
            ButtonAt(reader,"Later","나중에",487,555,313,91,CloseReader,false);
            ButtonAt(reader,"Open","메시지 보기",838,555,342,91,()=>OpenLetter(item,0,true));
        }
        async void OpenLetter(Letter item,int offset,bool popup)
        {
            InboxFrame(()=>InboxList(offset));var layer=reader;
            CenterText("메시지를 확인하고 있습니다.");
            try
            {
                string path="/api/me/messages/"+item.Id;
                var current=await GameApiClient.Request<Letter>(path);
                if(!this||!layer||reader!=layer)return;
                if(!current.Read || popup)
                    await GameApiClient.Request<object>(path+"/read?popup="+(popup?"true":"false"),"POST");
                if(!this||!layer||reader!=layer)return;
                current.Read=true;
                foreach(var m in letters)if(m.Id==item.Id)
                {
                    m.Read=true;
                    m.RewardClaimed=current.RewardClaimed;
                }
                notify?.Invoke();
                if(current.TicketId>0){Conversation(current.TicketId,()=>InboxList(offset),true);return;}
                ShowLetter(current,offset);
            }
            catch(Exception)
            {
                if(!this||!layer||reader!=layer)return;
                var view=InboxFrame(Messages);
                CenterText("메시지 기한이 만료되었거나 불러올 수 없습니다.");
                view.Footer("Retry","목록 새로고침",Messages);
            }
        }

        RectTransform LetterCard(MailboxLayout view,string subject,string category,string date)
        {
            var card=Rect("Letter",view.Panel,45,150,1250,502);
            var paper=card.gameObject.AddComponent<AttendancePaperGraphic>();
            paper.color=MailboxLayout.Tile;paper.Border=MailboxLayout.Rim;paper.Radius=14;paper.raycastTarget=false;
            var portrait=Rect("Operator",card,44,27,47,47).gameObject.AddComponent<UnityEngine.UI.RawImage>();
            portrait.texture=Resources.Load<Texture2D>("Menu/Mail/Operator");portrait.raycastTarget=false;
            view.Label(card,"Type","매직쿠션 운영팀   ·   "+category,103,22,816,55,24,MailboxLayout.Pale,true);
            view.Label(card,"Date",date,954,22,250,55,23,MailboxLayout.Pale).alignment=TMPro.TextAlignmentOptions.MidlineRight;
            var title=view.Label(card,"Subject",subject,44,83,1162,80,39,Gold,true);
            title.textWrappingMode=TMPro.TextWrappingModes.Normal;
            Panel(card,"Divider",44,170,1162,2,MailboxLayout.Rim);
            return card;
        }

        void ShowLetter(Letter current,int offset)
        {
            var view=InboxFrame(()=>InboxList(offset));
            var card=LetterCard(view,current.Subject,current.Category,TimeText(current.SentAt));
            bool reward=current.RewardAmount>0;
            Paragraph(card,current.Body,44,191,1162,reward?151:241,28);
            if(reward)
            {
                var strip=Panel(card,"Attachment",44,358,1162,74,Ink).rectTransform;
                view.Label(strip,"Reward","첨부 보상",22,0,135,74,25,Gold,true);
                view.Currency(current.RewardCurrency,strip,165,19,39,36);
                view.Label(strip,"Amount","× "+current.RewardAmount.ToString("N0"),216,0,472,74,25,Gold,true);
                view.Label(strip,"State",current.RewardClaimed?"수령 완료":"보상함에서 수령",699,0,438,74,24,Muted).alignment=TMPro.TextAlignmentOptions.MidlineRight;
                view.Footer("Claim","보상함 보기",()=>OpenRewards(()=>OpenLetter(current,offset,false)),Icon.Envelope,355);
            }
            view.Label(card,"Until",TimeText(current.ExpiresAt)+"까지 표시",44,440,1160,45,22,Muted,true);
            view.Footer("Question","문의하기",()=>StartQuestion(current.Id,0,current.Subject,()=>ShowLetter(current,offset)),Icon.Question,reward?685:520,reward);
        }
    }
}
