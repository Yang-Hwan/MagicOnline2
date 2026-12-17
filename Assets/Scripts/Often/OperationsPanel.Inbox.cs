using System;
using System.Linq;
using System.Threading.Tasks;
using Assets.Scripts.Exert.BackSys;
using UnityEngine;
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
            public string RewardText=>RewardAmount.ToString("N0")+(RewardCurrency=="Jem"?" 보석":" 코인");
        }
        [Serializable] sealed class Inbox { public Letter[] Rows; }
        Letter[] letters=Array.Empty<Letter>();
        Action rewards,notify;
        Func<int> rewardsCount;
        bool inboxFailed;
        int inboxRequest;
        public int MessageCount=>letters.Count(m=>!m.Read);
        public void BindMailbox(Action open,Func<int> count,Action changed)
        { rewards=open;rewardsCount=count;notify=changed; }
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
            Frame("우편함");var layer=reader;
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
        void InboxList(int index)
        {
            Frame("우편함");
            ButtonAt(reader,"Rewards","보상함   "+rewardsCount(),207,218,300,79,()=>{CloseReader();rewards();},false);
            ButtonAt(reader,"Messages","메시지   "+MessageCount,526,218,300,79,Messages);
            if(inboxFailed){
                CenterText("메시지를 불러오지 못했습니다.");ButtonAt(reader,"Retry","다시 시도",676,539,320,74,Messages);return;
            }
            if(letters.Length==0){CenterText("받은 메시지가 없습니다.");return;}
            long through=letters[0].Id;
            if(MessageCount>0)ButtonAt(reader,"ReadAll","모두 읽음",1192,218,272,79,()=>ReadAll(through,index),false);
            index=Math.Min(index,(letters.Length-1)/3);
            for(int i=index*3;i<Math.Min(letters.Length,index*3+3);i++){
                var item=letters[i];float y=321+(i%3)*151;
                Panel(reader,"Tile",207,y,1257,139,item.Read?Blue:new Color(.13f,.23f,.5f));
                if(!item.Read)Dot(reader,232,y+54);
                bool reply=item.Kind=="Reply";
                Label(reader,"Kind",(reply?"답변 알림":item.Kind=="Important"?"중요 안내":"운영팀 안내")+"     "+TimeText(item.SentAt),293,y+11,850,48,27,Ice,true);
                Label(reader,"Subject",item.Subject,293,y+57,902,66,36,Color.white,true);
                string more=reply?"답변 보기   >":item.RewardAmount>0?(item.RewardClaimed?"수령 완료":item.RewardText)+"  >":">";
                Label(reader,"More",more,1199,y+27,238,80,32,Gold);
                Tap(reader,207,y,1257,139,()=>OpenLetter(item,index,false));
            }
            Pager(index,(letters.Length+2)/3,InboxList);
        }
        async void ReadAll(long through,int index)
        {
            var layer=reader;int op=revision;
            try{
                await GameApiClient.Request<object>("/api/me/messages/read-all?through="+through,"POST");
                if(!this||op!=revision)return;
                foreach(var item in letters)if(item.Id<=through)item.Read=true;
                notify?.Invoke();
                if(reader==layer)InboxList(index);
            }catch(Exception){if(this&&layer&&layer==reader)Messages();}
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
        async void OpenLetter(Letter item,int index,bool popup)
        {
            Frame("메시지",()=>InboxList(index));var layer=reader;
            CenterText("메시지를 확인하고 있습니다.");
            try{
                string path="/api/me/messages/"+item.Id;
                var current=await GameApiClient.Request<Letter>(path);
                if(!this||!layer||reader!=layer)return;
                await GameApiClient.Request<object>(path+"/read?popup="+(popup?"true":"false"),"POST");
                if(!this||!layer||reader!=layer)return;
                foreach(var m in letters)if(m.Id==item.Id)m.Read=true;
                notify?.Invoke();
                if(current.TicketId>0){Conversation(current.TicketId,()=>InboxList(index));return;}
                Frame("메시지",()=>InboxList(index));
                Label(reader,"Type","매직쿠션 운영팀   ·   "+TimeText(current.SentAt),238,241,1196,55,31,Ice,true);
                Label(reader,"Title",current.Subject,237,303,1198,89,43,Gold,true);
                bool reward=current.RewardAmount>0;
                Paragraph(reader,current.Body,238,427,1184,reward?188:251,34);
                if(reward){
                    Label(reader,"Reward","첨부 보상   "+current.RewardText+(current.RewardClaimed?"   ·   수령 완료":"   ·   보상함에서 수령"),237,625,1184,74,33,Gold,true);
                    ButtonAt(reader,"Claim","보상함 보기",738,723,325,83,()=>{CloseReader();rewards();},false);
                }
                Label(reader,"Until",TimeText(current.ExpiresAt)+"까지 표시",237,729,480,70,28,Muted,true);
                ButtonAt(reader,"Question","문의하기",1100,723,326,83,()=>StartQuestion(current.Id,0,current.Subject));
            }catch(Exception){if(this&&layer&&reader==layer){Frame("메시지",Messages);CenterText("메시지 기한이 만료되었거나 불러올 수 없습니다.");ButtonAt(reader,"Retry","목록 새로고침",680,550,312,80,Messages);}}
        }
    }
}
