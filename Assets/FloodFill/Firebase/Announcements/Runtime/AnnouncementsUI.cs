using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FloodFill.ThreeD;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.RemoteServices.Announcements
{
    [DefaultExecutionOrder(300)] public sealed class AnnouncementsUI:MonoBehaviour
    {
        public GameObject screen,popup,resetPrompt;public Transform content;public AnnouncementRow rowPrefab;
        public TMP_Text status,heading,title,message,date,indicator,pageLabel;public Image icon;public Toggle permanent;public Button acknowledge;public Sprite[] typeIcons;
        MobileUI owner;AnnouncementService attached;Announcement current;string account;int epoch,page,previewIndex;bool preview,automatic,opening;Coroutine presentation;
        readonly List<AnnouncementRow> rows=new List<AnnouncementRow>();
        public bool IsOpen=>screen!=null&&(screen.activeSelf||popup.activeSelf||resetPrompt.activeSelf);
        void Awake(){owner=GetComponentInParent<MobileUI>();CloseForNavigation();}
        void Update()
        {
            var service=AnnouncementService.Instance;if(service!=attached){if(attached!=null)attached.Changed-=RefreshView;attached=service;if(attached!=null)attached.Changed+=RefreshView;RefreshView();}
            if(indicator!=null){indicator.text=(service?.Unread??0).ToString();indicator.gameObject.SetActive(service?.Unread>0);}
            if(IsOpen&&!preview&&(service==null||!service.Enabled||account!=service.Account||epoch!=service.Epoch||current!=null&&!service.Items.Any(a=>a.Key==current.Key&&a.revision==current.revision)))CloseForNavigation();
            if(automatic&&IsOpen&&!owner.AnnouncementPresentationStable)CloseForNavigation();
            if(!IsOpen&&!opening&&service!=null&&service.configuration.automaticAnnouncementPopupsEnabled&&!service.AutomaticPresented&&owner!=null&&owner.AnnouncementsSafePoint)
            {var candidate=service.Automatic().FirstOrDefault();if(candidate!=null)OpenDetails(candidate,true);}
        }
        public void Open(){if(owner==null||!owner.RemoteInboxCanOpen)return;preview=false;Capture();transform.SetAsLastSibling();screen.SetActive(true);screen.GetComponent<PromptMotion>().Open();page=0;RefreshView();attached?.Refresh();}
        void Capture(){account=AnnouncementService.Instance?.Account;epoch=AnnouncementService.Instance?.Epoch??0;}
        public void RefreshRemote(){if(!preview)attached?.Refresh();else RefreshView();}
        public void MarkAll(){if(!preview)Try(()=>attached?.MarkAll());RefreshView();}
        public void Next(){page++;RefreshView();}public void Previous(){page=Math.Max(0,page-1);RefreshView();}
        List<Announcement> Data()=>preview?Examples():attached?.Items.ToList()??new List<Announcement>();
        void RefreshView()
        {
            if(screen==null||!screen.activeSelf)return;var data=Data();page=Mathf.Clamp(page,0,Math.Max(0,(data.Count-1)/15));
            foreach(var row in rows){if(Application.isPlaying)Destroy(row.gameObject);else DestroyImmediate(row.gameObject);}rows.Clear();
            foreach(var a in data.Skip(page*15).Take(15))
            {var row=Instantiate(rowPrefab,content);row.gameObject.SetActive(true);row.title.text=a.title;row.preview.text=a.message.Length>120?a.message.Substring(0,120)+"…":a.message;row.date.text=Date(a)+"  ·  "+(!preview&&attached?.History?.State(a).read==true?"READ":"UNREAD");row.icon.sprite=Icon(a);row.more.onClick.AddListener(()=>OpenDetails(a,false));rows.Add(row);}
            pageLabel.text=(page+1)+" / "+Math.Max(1,(data.Count+14)/15);status.text=preview?"LOCAL PREVIEW — no Firebase data or history changes":attached==null?"Sign in online to view announcements":attached.Status+(data.Count==0?"\nNo eligible announcements":"")+(string.IsNullOrEmpty(attached.LastError)?"":"\n"+attached.LastError);
        }
        async void OpenDetails(Announcement a,bool auto)
        {
            if(opening)return;opening=true;Capture();var service=AnnouncementService.Instance;string id=account;int ticket=epoch;
            try
            {
                if(!preview){a=await service.ValidateForPresentation(a);if(this==null||a==null||!service.Current(id,ticket)||auto&&!owner.AnnouncementsSafePoint)return;}
                current=a;automatic=auto;permanent.isOn=false;permanent.gameObject.SetActive(a.allowDismissPermanently);
                heading.text=a.type.ToUpperInvariant()+" ANNOUNCEMENT";title.text=a.title;message.text=a.message;date.text=Date(a);icon.sprite=Icon(a);
                acknowledge.GetComponentInChildren<TMP_Text>(true).text=string.IsNullOrWhiteSpace(a.buttonText)?"OK":a.buttonText;
                transform.SetAsLastSibling();popup.SetActive(true);if(Application.isPlaying)popup.GetComponent<PromptMotion>().Open();else EditorVisible(popup);if(auto&&!preview)service.ReserveAutomatic();message.GetComponentInParent<ScrollRect>().verticalNormalizedPosition=1;
                if(presentation!=null)StopCoroutine(presentation);if(Application.isPlaying)presentation=StartCoroutine(Presented(a,id,ticket,auto));
            }
            catch(Exception e){if(status!=null)status.text="Unable to open announcement ("+e.GetType().Name+"). Please refresh.";}
            finally{opening=false;}
        }
        IEnumerator Presented(Announcement a,string id,int ticket,bool auto)
        {yield return new WaitForSecondsRealtime(popup.GetComponent<PromptMotion>().openDuration);if(!preview&&popup.activeInHierarchy&&current==a&&attached?.Current(id,ticket)==true)Try(()=>attached.Presented(a,auto));presentation=null;}
        public void CloseDetails()
        {
            var a=current;bool dismiss=permanent.isOn;string id=account;int ticket=epoch;
            popup.GetComponent<PromptMotion>().Close(()=>{popup.SetActive(false);if(!preview&&a!=null&&attached?.Current(id,ticket)==true)Try(()=>attached.Acknowledge(a,dismiss));current=null;automatic=false;RefreshView();});
        }
        public void Back(){screen.GetComponent<PromptMotion>().Close(()=>{screen.SetActive(false);});}
        public void CloseForNavigation(){if(presentation!=null)StopCoroutine(presentation);presentation=null;foreach(var root in new[]{screen,popup,resetPrompt})if(root!=null)root.SetActive(false);current=null;automatic=false;preview=false;}
        public void AskReset(){if(!FirebasePlayerService.DevelopmentAllowed)return;Capture();transform.SetAsLastSibling();resetPrompt.SetActive(true);resetPrompt.GetComponent<PromptMotion>().Open();}
        public void ConfirmReset(){if(!preview&&FirebasePlayerService.DevelopmentAllowed&&attached?.Current(account,epoch)==true)Try(()=>attached.ResetHistory());CancelReset();}
        public void CancelReset()=>resetPrompt.GetComponent<PromptMotion>().Close(()=>resetPrompt.SetActive(false));
        public void PreviewScreen(){if(!FirebasePlayerService.DevelopmentAllowed)return;CloseForNavigation();preview=true;transform.SetAsLastSibling();screen.SetActive(true);if(Application.isPlaying)screen.GetComponent<PromptMotion>().Open();else EditorVisible(screen);page=0;RefreshView();}
        static void EditorVisible(GameObject root){var group=root.GetComponent<CanvasGroup>();if(group!=null){group.alpha=1;group.interactable=group.blocksRaycasts=true;}root.GetComponent<PromptMotion>().card.localScale=Vector3.one;}
        public void PreviewReset(){if(!FirebasePlayerService.DevelopmentAllowed)return;CloseForNavigation();preview=true;transform.SetAsLastSibling();resetPrompt.SetActive(true);if(Application.isPlaying)resetPrompt.GetComponent<PromptMotion>().Open();else EditorVisible(resetPrompt);}
        public void PreviewPopup(){if(!FirebasePlayerService.DevelopmentAllowed)return;CloseForNavigation();preview=true;OpenDetails(Examples()[previewIndex++%6],false);}
        Sprite Icon(Announcement a)=>typeIcons!=null&&typeIcons.Length==6?typeIcons[Math.Max(0,Array.IndexOf(Announcement.Types,a.type))]:null;
        static string Date(Announcement a)=>DateTimeOffset.FromUnixTimeSeconds(a.createdAt).UtcDateTime.ToString("yyyy-MM-dd 'UTC'");
        void Try(Action action){try{action();}catch(Exception e){if(status!=null)status.text="Announcement history could not be saved: "+e.GetType().Name;}}
        public static List<Announcement> Examples()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(!FirebasePlayerService.DevelopmentAllowed)return new List<Announcement>();return Announcement.Types.Select((type,i)=>new Announcement{scope="global",id="preview-"+i,title=type+" announcement",message=i==4?string.Join("\n",Enumerable.Repeat("This is a local preview. Long announcements scroll inside the popup; closing never changes gameplay.",35)):"Welcome to Flood Fill. This local example tests the "+type+" announcement layout. It is never uploaded.",type=type,enabled=true,showPopup=true,displayFrequency="Once",platform="All",priority=6-i,revision=1,createdAt=1700000000,startsAt=1700000000,buttonText="OK",allowDismissPermanently=true}).ToList();
#else
            return new List<Announcement>();
#endif
        }
        void OnDestroy(){if(attached!=null)attached.Changed-=RefreshView;}
    }
}
