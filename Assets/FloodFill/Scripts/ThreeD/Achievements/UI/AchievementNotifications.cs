using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using FloodFill.ThreeD.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace FloodFill.ThreeD.Achievements
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Achievements", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodAchievementNotifications")]
    public sealed class AchievementNotifications:MonoBehaviour
    {
        public CanvasGroup panel;
        public TMP_Text title,body;
        public Image icon;
        public Image[] stars=new Image[3];
        public GameObject menuIndicator;
        private readonly HashSet<string> queuedTierIds=new HashSet<string>();
        private readonly Queue<AchievementUnlock> queue=new Queue<AchievementUnlock>();
        private AchievementService service;
        private Coroutine showing;
        private AchievementUnlock? currentUnlock;
        private bool currentIsPreview;
        private Vector3[] starScales;
        private int shownFrame;
        private bool bound,progressionBound;
        private readonly Queue<KeyValuePair<string,string>> contentNotices=new Queue<KeyValuePair<string,string>>();
        private readonly HashSet<string> queuedNoticeIds=new HashSet<string>();
        private float contentNoticeAfter;
        private string currentMessage,currentNoticeId;
        private MobileUI owner;
        [System.Serializable] private sealed class PendingMessages {public List<string> messages=new List<string>();}
        private PendingMessages pendingMessages;
        private static string PendingMessagesKey=>ProfilePaths.Key("FloodFill.Notifications.PendingMessages.v1");
        private void SaveMessages(){PlayerPrefs.SetString(PendingMessagesKey,JsonUtility.ToJson(pendingMessages));PlayerPrefs.Save();FloodFill.CloudSave.CloudPersistenceEvents.Notify();}
        private void LoadMessages()
        {
            if(pendingMessages!=null)return;
            try{pendingMessages=JsonUtility.FromJson<PendingMessages>(PlayerPrefs.GetString(PendingMessagesKey,""));}catch(System.ArgumentException){}
            if(pendingMessages==null)pendingMessages=new PendingMessages();
            if(pendingMessages.messages==null)pendingMessages.messages=new List<string>();
            foreach(var message in pendingMessages.messages)contentNotices.Enqueue(new KeyValuePair<string,string>(null,message));
        }
        private bool CanPresent=>owner!=null&&owner.NotificationsAllowed;
        private void QueueUnreadAchievements()
        {
            if(service==null||!service.Ready||!service.settings.enableNotifications)return;
            foreach(var definition in service.Engine.Catalog.achievements)
                foreach(var tier in definition.tiers)
                {
                    if(queue.Count>=service.settings.maximumQueuedNotifications)return;
                    var progress=service.Engine.Progress(definition,tier);
                    if(progress.completed&&!progress.seen&&queuedTierIds.Add(tier.id))queue.Enqueue(new AchievementUnlock(definition,tier));
                }
        }
        private void ProgressionChanged(){contentNoticeAfter=Time.unscaledTime+4f;QueueContentNotices();}
        private void QueueContentNotices()
        {
            foreach(var pair in LevelProgression.PendingNotices())
                if(queuedNoticeIds.Add(pair.Key))contentNotices.Enqueue(pair);
        }
        private void ShowContentMessage(string message)
        {
            if(panel==null||string.IsNullOrEmpty(message))return;
            LoadMessages();
            if(pendingMessages.messages.Contains(message))return;
            pendingMessages.messages.Add(message);SaveMessages();
            contentNotices.Enqueue(new KeyValuePair<string,string>(null,message));
        }
        private IEnumerator DisplayContent(string message,string noticeId)
        {
            currentMessage=message;currentNoticeId=noticeId;currentUnlock=null;currentIsPreview=false;shownFrame=Time.frameCount;
            title.text=noticeId==null?"CONTENT LOCKED":"CONTENT UNLOCKED";body.text=message;
            icon.gameObject.SetActive(false);foreach(var star in stars)star.gameObject.SetActive(false);
            panel.gameObject.SetActive(true);panel.alpha=0;panel.blocksRaycasts=false;panel.interactable=false;panel.transform.SetAsLastSibling();
            float fade=service!=null?service.settings.notificationAnimationDuration:.2f;
            panel.DOFade(1,fade).SetUpdate(true);
            yield return new WaitForSecondsRealtime(service!=null?service.settings.notificationDuration:4f);
            yield return panel.DOFade(0,fade).SetUpdate(true).WaitForCompletion();CompleteCurrent();
        }
        public void ConfigureOverlay()
        {
            var parentCanvas=transform.parent!=null?transform.parent.GetComponentInParent<Canvas>():null;
            var overlay=GetComponent<Canvas>();
            if(overlay==null)overlay=gameObject.AddComponent<Canvas>();
            overlay.overrideSorting=true;
            if(parentCanvas!=null)overlay.sortingLayerID=parentCanvas.rootCanvas.sortingLayerID;
            // TMP dropdowns use 30000; notifications must also stay above their lists.
            overlay.sortingOrder=32767;
        }
        private void Awake()
        {
            owner=GetComponentInParent<MobileUI>();LoadMessages();ConfigureOverlay();BindProgression();
        }
        private void BindProgression()
        {
            if(progressionBound)return;progressionBound=true;
            LevelProgression.MessageRequested+=ShowContentMessage;
            LevelProgression.Changed+=ProgressionChanged;QueueContentNotices();
        }
        public void Initialize()
        {
            if(!gameObject.activeSelf)gameObject.SetActive(true);
            BindProgression();
            if(bound)return;service=AchievementService.Instance;if(service==null)return;bound=true;
            service.Unlocked+=Enqueue;service.Changed+=OnChanged;FloodFill.ThreeD.Economy.EconomyService.Changed+=RefreshIndicator;panel.gameObject.SetActive(false);RefreshIndicator();QueueUnreadAchievements();
        }
        private void Start()=>Initialize();
        private void OnDestroy(){FloodFill.ThreeD.Economy.EconomyService.Changed-=RefreshIndicator;LevelProgression.MessageRequested-=ShowContentMessage;LevelProgression.Changed-=ProgressionChanged;if(service!=null){service.Unlocked-=Enqueue;service.Changed-=OnChanged;}}
        private void OnChanged(string id)=>RefreshIndicator();
        private void RefreshIndicator(){if(menuIndicator!=null)menuIndicator.SetActive(service!=null&&service.HasAttention());}
        private void Enqueue(AchievementUnlock unlock)
        {
            RefreshIndicator();
            // Overflow stays durable as completed/unseen tiers and is refilled as slots open.
            QueueUnreadAchievements();
        }
        public void DeferForNavigation()
        {
            if(showing==null)return;
            if(currentUnlock.HasValue&&!currentIsPreview)queue.Enqueue(currentUnlock.Value);
            else if(!string.IsNullOrEmpty(currentMessage))contentNotices.Enqueue(new KeyValuePair<string,string>(currentNoticeId,currentMessage));
            StopCoroutine(showing);showing=null;currentUnlock=null;currentMessage=currentNoticeId=null;currentIsPreview=false;
            HidePanel();
        }
        private void OnDisable()=>DeferForNavigation();
        private void Update()
        {
            if(!bound)Initialize();
            if(!CanPresent){DeferForNavigation();return;}
            if(showing!=null)
            {
                if(Time.frameCount>shownFrame&&PointerPressed())DismissCurrent();
                return;
            }
            QueueUnreadAchievements();
            if(contentNotices.Count>0&&Time.unscaledTime>=contentNoticeAfter)
            {var notice=contentNotices.Dequeue();showing=StartCoroutine(DisplayContent(notice.Value,notice.Key));return;}
            if(queue.Count>0&&service!=null&&service.Ready)showing=StartCoroutine(Display(queue.Dequeue()));
        }
        private static bool PointerPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if(Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame)return true;
            if(Touchscreen.current!=null)foreach(var touch in Touchscreen.current.touches)if(touch.press.wasPressedThisFrame)return true;
            return false;
#else
            if(Input.GetMouseButtonDown(0))return true;
            for(int i=0;i<Input.touchCount;i++)if(Input.GetTouch(i).phase==TouchPhase.Began)return true;
            return false;
#endif
        }
        public void DismissCurrent()
        {
            if(showing==null)return;
            StopCoroutine(showing);
            CompleteCurrent();
        }
#if UNITY_EDITOR
        public void Preview()
        {
            if(!Application.isPlaying)return;
            Initialize();
            if(!CanPresent||service==null||!service.Ready||showing!=null)return;
            foreach(var definition in service.Engine.Catalog.achievements)
                if(definition.enabled&&!definition.hidden&&definition.tiers.Count>0)
                {
                    showing=StartCoroutine(Display(new AchievementUnlock(definition,definition.tiers[0]),true));
                    return;
                }
        }
#endif
        private void HidePanel()
        {
            panel.DOKill();panel.alpha=0;panel.gameObject.SetActive(false);
            for(int i=0;i<stars.Length;i++)
            {
                stars[i].transform.DOKill();
                if(starScales!=null&&i<starScales.Length)stars[i].transform.localScale=starScales[i];
            }
        }
        private void CompleteCurrent()
        {
            HidePanel();
            var unlock=currentUnlock;currentUnlock=null;showing=null;
            if(unlock.HasValue&&!currentIsPreview)
            {
                service.Engine.MarkTierSeen(unlock.Value.definition,unlock.Value.tier);
                queuedTierIds.Remove(unlock.Value.tier.id);service.Flush();
            }
            if(!string.IsNullOrEmpty(currentMessage))
            {
                if(currentNoticeId!=null){LevelProgression.NoticeShown(currentNoticeId);queuedNoticeIds.Remove(currentNoticeId);}
                else {pendingMessages.messages.Remove(currentMessage);SaveMessages();}
            }
            currentIsPreview=false;currentMessage=currentNoticeId=null;
            RefreshIndicator();
        }
        private IEnumerator Display(AchievementUnlock unlock,bool preview=false)
        {
            currentMessage=null;icon.gameObject.SetActive(true);foreach(var star in stars)star.gameObject.SetActive(true);
            currentUnlock=unlock;currentIsPreview=preview;shownFrame=Time.frameCount;
            var d=unlock.definition;title.text=d.tiers.Count==1?"ACHIEVEMENT COMPLETED":"ACHIEVEMENT UNLOCKED";
            body.text=d.name+"  ·  TIER "+(d.tiers.IndexOf(unlock.tier)+1);icon.sprite=service.Icon(d);
            int completed=0;
            if(preview)completed=d.tiers.IndexOf(unlock.tier)+1;
            else foreach(var t in d.tiers)if(service.Engine.Progress(d,t).completed)completed++;
            int filled=AchievementValidation.FilledStars(d.tiers.Count,completed);
            for(int i=0;i<3;i++)stars[i].sprite=(d.tiers.Count==3&&!preview?service.Engine.Progress(d,d.tiers[i]).completed:i<filled)?service.settings.filledStar:service.settings.emptyStar;
            panel.gameObject.SetActive(true);panel.alpha=0;panel.blocksRaycasts=false;panel.interactable=false;panel.transform.SetAsLastSibling();
            panel.DOFade(1,service.settings.notificationAnimationDuration).SetUpdate(true);
            starScales=new Vector3[stars.Length];
            for(int i=0;i<stars.Length;i++){starScales[i]=stars[i].transform.localScale;stars[i].transform.DOPunchScale(Vector3.one*.12f,.25f,3,.6f).SetUpdate(true);}
            var clip=d.tiers.Count==1?service.settings.achievementUnlockClip:service.settings.tierCompletionClip;if(clip!=null)AudioManager.Instance?.PlayPowerUpClip(clip);
            yield return new WaitForSecondsRealtime(service.settings.notificationDuration);
            yield return panel.DOFade(0,service.settings.notificationAnimationDuration).SetUpdate(true).WaitForCompletion();
            CompleteCurrent();
        }
    }
}
