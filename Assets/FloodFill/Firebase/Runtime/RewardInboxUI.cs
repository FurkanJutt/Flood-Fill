using System;
using System.Collections.Generic;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.RemoteServices
{
    public sealed class RewardInboxUI:MonoBehaviour
    {
        public GameObject inbox,claimPopup,resultPopup;
        public RectTransform list;
        public RewardInboxRow rowPrefab;
        public TMP_Text status,heading,resultMessage,claimTitle,claimMessage;
        public Button claimAll,refresh,loadMore,claimConfirm;
        public Transform rewardIcons;
        public EconomyRewardCard rewardCard;
        public TMP_Text indicator;
        public bool IsOpen=>inbox!=null&&inbox.activeInHierarchy||claimPopup!=null&&claimPopup.activeInHierarchy||resultPopup!=null&&resultPopup.activeInHierarchy;
        bool preview,history;int visibleLimit=20;string selected,renderKey,displayUid;FirebasePlayerService service;MobileUI owner;
        readonly List<GameObject> rows=new List<GameObject>(),icons=new List<GameObject>();
        void Awake(){owner=GetComponentInParent<MobileUI>();}
        void OnEnable(){Bind();}
        void Bind(){if(service==FirebasePlayerService.Instance)return;if(service!=null)service.Changed-=Refresh;service=FirebasePlayerService.Instance;if(service!=null)service.Changed+=Refresh;}
        void Update(){Bind();if(indicator!=null){int count=service?.PendingCount??0;bool more=service?.HasMore==true;indicator.gameObject.SetActive(count>0||more);indicator.text=count>0?count.ToString()+(more?"+":""):"•";}if(IsOpen&&!preview&&renderKey!=Fingerprint())Refresh();}
        string Fingerprint()=>service==null?"unavailable":service.Status+"|"+service.Identity?.uid+"|"+service.Busy+"|"+service.PendingCount+"|"+service.Grants.Count;
        public void Open()
        {
            owner=owner!=null?owner:GetComponentInParent<MobileUI>();
            if(owner==null||!owner.RemoteInboxCanOpen)return;
            preview=false;history=false;visibleLimit=20;selected=null;inbox.SetActive(true);transform.SetAsLastSibling();Refresh();service?.RefreshInbox();
        }
        public void RefreshRemote(){if(!preview)service?.RefreshInbox();}
        public void More()
        {
            if(preview)return;
            int loaded=service?.Grants.Count(g=>history==service.Delivered(g.id))??0;
            int before=visibleLimit;visibleLimit+=20;
            if(loaded<=before&&service?.HasMore==true)service.LoadMore();else Refresh();
        }
        public void ToggleHistory(){history=!history;visibleLimit=20;renderKey=null;Refresh();}
        public void Back()
        {
            var active=resultPopup.activeSelf?resultPopup:claimPopup.activeSelf?claimPopup:inbox;
            Close(active,()=>{active.SetActive(false);if(active==inbox){preview=false;selected=null;}Refresh();});
        }
        void Close(GameObject target,Action action){if(Application.isPlaying&&target.GetComponent<PromptMotion>()!=null)target.GetComponent<PromptMotion>().Close(action);else action();}
        public void CloseForNavigation(){inbox.SetActive(false);claimPopup.SetActive(false);resultPopup.SetActive(false);preview=false;selected=null;}
        public void Refresh()
        {
            if(inbox==null)return;renderKey=Fingerprint();if(!inbox.activeSelf)return;
            if(!preview&&displayUid!=service?.Identity?.uid){displayUid=service?.Identity?.uid;claimPopup.SetActive(false);resultPopup.SetActive(false);selected=null;}
            foreach(var row in rows)if(row!=null)DestroyView(row);rows.Clear();
            heading.text=history?"REWARD HISTORY":"REWARD INBOX";
            status.text=preview?"Preview — no rewards are granted.":service?.Status??"Sign in with Play Games while online to view your rewards.";
            var grants=preview?Examples():service?.Grants??new List<RemoteGrant>();int displayed=0;
            foreach(var grant in grants)
            {
                if(displayed>=visibleLimit)break;
                bool delivered=!preview&&service.Delivered(grant.id);
                if(history!=delivered)continue;
                var row=Instantiate(rowPrefab,list,false);row.gameObject.SetActive(true);rows.Add(row.gameObject);displayed++;
                row.Bind(this,grant,delivered,preview||service?.CanClaim==true);
            }
            if(service?.HasMore==true&&!preview)status.text+="\nMore rewards/history are available. Use Load More or Claim All.";
            if(displayed==0)status.text+="\n"+(history?"No claimed rewards in the loaded history.":"No pending rewards in the loaded inbox.");
            claimAll.interactable=!history&&(preview||service?.CanClaim==true&&service.PendingCount>0);refresh.interactable=preview||service?.Busy!=true;loadMore.gameObject.SetActive(!preview&&(service?.HasMore==true||grants.Count(g=>history==service.Delivered(g.id))>visibleLimit));loadMore.interactable=service?.Busy!=true;
            if(claimPopup.activeSelf)claimConfirm.interactable=preview||service?.CanClaim==true&&!service.Delivered(selected);
        }
        static void DestroyView(GameObject view){if(Application.isPlaying){view.SetActive(false);Destroy(view);}else DestroyImmediate(view);}
        public void Select(RemoteGrant grant)
        {
            bool delivered=!preview&&service?.Delivered(grant.id)==true;
            if(!preview&&!delivered&&service?.CanClaim!=true)return;
            selected=grant.id;claimTitle.text=grant.title;claimMessage.text=grant.message+(grant.expiresSeconds>0?"\nExpires: "+DateTimeOffset.FromUnixTimeSeconds(grant.expiresSeconds).UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'"):"");
            ShowIcons(grant.amounts);claimPopup.SetActive(true);transform.SetAsLastSibling();claimConfirm.interactable=!delivered;claimConfirm.GetComponentInChildren<TMP_Text>(true).text=delivered?"REWARD CLAIMED":"CLAIM REWARD";
            claimMessage.GetComponentInParent<ScrollRect>()?.StopMovement();var scroll=claimMessage.GetComponentInParent<ScrollRect>();if(scroll!=null)scroll.verticalNormalizedPosition=1;
        }
        void ShowIcons(long[] amounts)
        {
            foreach(var item in icons)if(item!=null)DestroyView(item);icons.Clear();
            var visuals=Resources.Load<EconomyVisuals>("FloodEconomyVisuals");
            for(int i=0;i<7;i++)if(amounts[i]>0)
            {
                var card=Instantiate(rewardCard,rewardIcons,false);card.gameObject.SetActive(true);icons.Add(card.gameObject);
                card.Bind(visuals.Icon(i),amounts[i],i);
            }
        }
        public async void ConfirmClaim()
        {
            if(preview){Close(claimPopup,()=>{claimPopup.SetActive(false);ShowResult("Preview only. No inventory or server changes were made.");});return;}
            if(service?.CanClaim!=true||service.Delivered(selected))return;
            string uid=service.Identity.uid;claimConfirm.interactable=false;bool delivered=await service.Claim(selected);if(this==null||!inbox.activeInHierarchy||uid!=service?.Identity?.uid)return;
            Close(claimPopup,()=>{claimPopup.SetActive(false);ShowResult(delivered?"Your reward has been added and saved.":service.Status);Refresh();});
        }
        public async void ClaimAll()
        {
            if(preview){ShowResult("Preview only. No inventory or server changes were made.");return;}
            if(service?.CanClaim!=true)return;
            string uid=service.Identity.uid;claimAll.interactable=false;bool delivered=await service.ClaimAll();if(this==null||!inbox.activeInHierarchy||uid!=service?.Identity?.uid)return;
            ShowResult(delivered?"All selected rewards have been added and saved.":service.Status);Refresh();
        }
        void ShowResult(string message){resultMessage.text=message;resultPopup.SetActive(true);transform.SetAsLastSibling();}
        public void PreviewInbox(){if(!FirebasePlayerService.DevelopmentAllowed)return;preview=true;history=false;visibleLimit=20;inbox.SetActive(true);claimPopup.SetActive(false);resultPopup.SetActive(false);transform.SetAsLastSibling();Refresh();}
        public void PreviewClaim(){PreviewInbox();if(preview)Select(Examples()[0]);}
        public void PreviewResult(){PreviewInbox();if(preview)ShowResult("Your rewards have been added and saved.\nPreview only — no balances are changed.");}
        static List<RemoteGrant> Examples()=>new List<RemoteGrant>{new RemoteGrant{id="preview_reward",title="A gift for you",message="Thank you for playing Flood Fill!",enabled=true,createdSeconds=DateTimeOffset.UtcNow.ToUnixTimeSeconds(),amounts=new long[]{45,2,1,1,1,1,1}}};
        void OnDestroy(){if(service!=null)service.Changed-=Refresh;}
    }
}
