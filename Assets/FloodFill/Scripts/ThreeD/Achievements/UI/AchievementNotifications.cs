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
        private string currentMessage;
        private float lastMessageTime;
        private void ProgressionChanged(){contentNoticeAfter=Time.unscaledTime+4f;QueueContentNotices();}
        private void QueueContentNotices()
        {
            foreach(var pair in LevelProgression.PendingNotices())
                if(queuedNoticeIds.Add(pair.Key))contentNotices.Enqueue(pair);
        }
        private void ShowContentMessage(string message)
        {
            if(panel==null)return;
            if(Tutorial.TutorialPolicy.Mandatory){contentNotices.Enqueue(new System.Collections.Generic.KeyValuePair<string,string>(null,message));return;}
            if(currentMessage==message&&showing!=null&&Time.unscaledTime-lastMessageTime<.4f)return;
            lastMessageTime=Time.unscaledTime;
            DismissCurrent();showing=StartCoroutine(DisplayContent(message,null));
        }
        private IEnumerator DisplayContent(string message,string noticeId)
        {
            currentMessage=message;currentUnlock=null;currentIsPreview=false;shownFrame=Time.frameCount;
            title.text=noticeId==null?"CONTENT LOCKED":"CONTENT UNLOCKED";body.text=message;
            icon.gameObject.SetActive(false);foreach(var star in stars)star.gameObject.SetActive(false);
            panel.gameObject.SetActive(true);panel.alpha=0;panel.blocksRaycasts=false;panel.interactable=false;panel.transform.SetAsLastSibling();
            float fade=service!=null?service.settings.notificationAnimationDuration:.2f;
            panel.DOFade(1,fade).SetUpdate(true);
            if(noticeId!=null)LevelProgression.NoticeShown(noticeId);
            yield return new WaitForSecondsRealtime(service!=null?service.settings.notificationDuration:4f);
            yield return panel.DOFade(0,fade).SetUpdate(true).WaitForCompletion();CompleteCurrent();
        }
        private GameManager game;
        private VictoryPopup victory;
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
            ConfigureOverlay();BindProgression();
        }
        private void BindProgression()
        {
            if(progressionBound)return;progressionBound=true;
            victory=GetComponentInParent<MobileUI>()?.GetComponentInChildren<VictoryPopup>(true);
            LevelProgression.MessageRequested+=ShowContentMessage;
            LevelProgression.Changed+=ProgressionChanged;QueueContentNotices();
        }
        public void Initialize()
        {
            if(!gameObject.activeSelf)gameObject.SetActive(true);
            BindProgression();
            if(bound)return;service=AchievementService.Instance;if(service==null)return;bound=true;game=FindAnyObjectByType<GameManager>();
            service.Unlocked+=Enqueue;service.Changed+=OnChanged;FloodFill.ThreeD.Economy.EconomyService.Changed+=RefreshIndicator;panel.gameObject.SetActive(false);RefreshIndicator();
        }
        private void Start()=>Initialize();
        private void OnDestroy(){FloodFill.ThreeD.Economy.EconomyService.Changed-=RefreshIndicator;LevelProgression.MessageRequested-=ShowContentMessage;LevelProgression.Changed-=ProgressionChanged;if(service!=null){service.Unlocked-=Enqueue;service.Changed-=OnChanged;}}
        private void OnChanged(string id)=>RefreshIndicator();
        private void RefreshIndicator(){if(menuIndicator!=null)menuIndicator.SetActive(service!=null&&service.HasAttention());}
        private void Enqueue(AchievementUnlock unlock)
        {
            RefreshIndicator();if(!service.settings.enableNotifications)return;
            // Notifications use a bounded queue; the menu indicator tracks claimable rewards independently.
            if(Tutorial.TutorialPolicy.Mandatory||queue.Count<service.settings.maximumQueuedNotifications)queue.Enqueue(unlock);
        }
        private void Update()
        {
            if(!bound)Initialize();
            if(Tutorial.TutorialPolicy.Mandatory)
            {
                if(showing!=null)
                {
                    if(currentUnlock.HasValue&&!currentIsPreview)queue.Enqueue(currentUnlock.Value);
                    else if(!string.IsNullOrEmpty(currentMessage))contentNotices.Enqueue(new System.Collections.Generic.KeyValuePair<string,string>(null,currentMessage));
                    StopCoroutine(showing);showing=null;currentUnlock=null;currentMessage=null;currentIsPreview=false;
                    panel.DOKill();panel.alpha=0;panel.gameObject.SetActive(false);
                    for(int i=0;i<stars.Length;i++){stars[i].transform.DOKill();if(starScales!=null&&i<starScales.Length)stars[i].transform.localScale=starScales[i];}
                }
                return;
            }
            if(showing!=null)
            {
                if(Time.frameCount>shownFrame&&PointerPressed())DismissCurrent();
                return;
            }
            if(queue.Count==0&&contentNotices.Count==0)return;
            if(game==null)game=FindAnyObjectByType<GameManager>();
            bool victoryVisible=victory!=null&&victory.gameObject.activeInHierarchy;
            // The board remains active behind the popup. Wait for its reveal/intro, not for board deactivation.
            if(game!=null&&(game.State==GameManager.GameState.Won||game.State==GameManager.GameState.Lost)&&game.BoardManager.PowerUpBoardRoot.gameObject.activeInHierarchy&&!victoryVisible)return;
            if(victoryVisible&&victory.IsAnimating)return;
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
            if(service==null||!service.Ready||showing!=null)return;
            foreach(var definition in service.Engine.Catalog.achievements)
                if(definition.enabled&&!definition.hidden&&definition.tiers.Count>0)
                {
                    showing=StartCoroutine(Display(new AchievementUnlock(definition,definition.tiers[0]),true));
                    return;
                }
        }
#endif
        private void CompleteCurrent()
        {
            panel.DOKill();panel.alpha=0;panel.gameObject.SetActive(false);
            for(int i=0;i<stars.Length;i++)
            {
                stars[i].transform.DOKill();
                if(starScales!=null&&i<starScales.Length)stars[i].transform.localScale=starScales[i];
            }
            var unlock=currentUnlock;currentUnlock=null;showing=null;
            if(unlock.HasValue&&!currentIsPreview)service.Engine.MarkTierSeen(unlock.Value.definition,unlock.Value.tier);
            currentIsPreview=false;currentMessage=null;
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
