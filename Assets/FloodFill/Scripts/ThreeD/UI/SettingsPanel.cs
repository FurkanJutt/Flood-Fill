using System;
using System.Collections.Generic;
using DG.Tweening;
using FloodFill.ThreeD.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD
{
    [DefaultExecutionOrder(-20)]
    public sealed class SettingsPanel:MonoBehaviour
    {
        [Serializable] public sealed class AudioRow
        {
            public RectTransform row,sliderGroup;
            public Toggle toggle;
            [Min(0)] public float collapseHeight=93;
            [NonSerialized] public Vector3 position,scale;
            [NonSerialized] public bool visible;
            [NonSerialized] public Sequence motion;
        }
        public enum Page {General,Sound,Camera,Cloud,Account,Notifications}
        public RectTransform generalPage,cameraPage,soundPage,cloudPage,accountPage,notificationsPage;
        public RectTransform[] generalRows,cameraRows,soundRows,cloudRows,accountRows,notificationsRows;
        public AudioRow music,sound,cameraPan;
        public Slider rotation,zoom,pan;
        public Toggle panEnabled;
        public TMP_Text rotationValue,zoomValue,panValue;
        public TMP_Text heading,description;
        [Min(.01f)] public float slideDuration=.2f,stagger=.035f;
        readonly Dictionary<RectTransform,Vector2> positions=new Dictionary<RectTransform,Vector2>();
        readonly Dictionary<RectTransform,Tween> layout=new Dictionary<RectTransform,Tween>();
        Sequence pageMotion;
        CameraPreferences preferences;
        AudioManager audioOwner;
        OrbitCameraController cameraRig;
        bool initialized,dirty;
        string normalHeading;
        public Page CurrentPage{get;private set;}
        public bool CameraPage=>CurrentPage==Page.Camera;
        RectTransform[] Pages=>new[]{generalPage,soundPage,cameraPage,cloudPage,accountPage,notificationsPage};
        RectTransform Root(Page page)=>Pages[(int)page];
        RectTransform[] Rows(Page page)=>page==Page.General?generalRows:page==Page.Sound?soundRows:page==Page.Camera?cameraRows:page==Page.Cloud?cloudRows:page==Page.Account?accountRows:notificationsRows;
        public bool IsTransitioning=>pageMotion!=null&&pageMotion.IsActive();
        void Awake()=>Initialize();
        void Initialize()
        {
            if(initialized)return;initialized=true;
            foreach(Page page in Enum.GetValues(typeof(Page)))foreach(var row in Rows(page)??Array.Empty<RectTransform>())positions[row]=row.anchoredPosition;
            foreach(var item in new[]{music,sound,cameraPan})if(item?.sliderGroup!=null){item.position=item.sliderGroup.localPosition;item.scale=item.sliderGroup.localScale;}
            normalHeading=heading.text;preferences=CameraPreferences.Load();
            rotation.onValueChanged.AddListener(v=>ChangeCamera(0,v));zoom.onValueChanged.AddListener(v=>ChangeCamera(1,v));pan.onValueChanged.AddListener(v=>ChangeCamera(2,v));
            panEnabled.onValueChanged.AddListener(v=>{preferences.panEnabled=v;ApplyCamera();});
            rotation.SetValueWithoutNotify(preferences.rotation);zoom.SetValueWithoutNotify(preferences.zoom);pan.SetValueWithoutNotify(preferences.pan);panEnabled.SetIsOnWithoutNotify(preferences.panEnabled);
            UpdateCameraLabels();SyncCameraPan(false);
        }
        void OnEnable()
        {
            PrepareOpen();audioOwner=AudioManager.Instance;if(audioOwner!=null)audioOwner.SettingsChanged+=AudioChanged;
        }
        public void PrepareOpen()
        {
            Initialize();GetComponentInParent<MobileUI>()?.RefreshDevelopmentToolsVisibility();StopMotions();CurrentPage=Page.General;
            foreach(var page in Pages)if(page!=null)page.gameObject.SetActive(page==generalPage);heading.text=normalHeading;if(description!=null)description.text=PageDescription(Page.General);
            ResetPositions();SyncAudio(false);UpdateCameraLabels();SyncCameraPan(false);
        }
        void AudioChanged()=>SyncAudio(true);
        public void SyncAudio(bool animate)
        {
            Initialize();var audio=AudioManager.Instance;if(audio==null)return;
            bool changed=music.visible!=audio.enableMusic||sound.visible!=audio.enableSoundEffects;
            SetAudioRow(music,audio.enableMusic,animate&&isActiveAndEnabled&&CurrentPage==Page.Sound&&!IsTransitioning);
            SetAudioRow(sound,audio.enableSoundEffects,animate&&isActiveAndEnabled&&CurrentPage==Page.Sound&&!IsTransitioning);
            if(changed||!animate)LayoutRows(animate&&isActiveAndEnabled&&CurrentPage==Page.Sound&&!IsTransitioning);
        }
        void SetAudioRow(AudioRow item,bool visible,bool animate)
        {
            if(animate&&item.visible==visible&&(item.sliderGroup.gameObject.activeSelf==visible||item.motion!=null))return;
            item.motion?.Kill();item.motion=null;item.visible=visible;
            var group=item.sliderGroup.GetComponent<CanvasGroup>();group.interactable=visible;group.blocksRaycasts=visible;
            Vector3 origin=item.sliderGroup.parent.InverseTransformPoint(item.toggle.transform.TransformPoint(((RectTransform)item.toggle.transform).rect.center));
            origin.x=item.position.x;origin.z=item.position.z;
            if(!animate)
            {
                item.sliderGroup.localPosition=item.position;item.sliderGroup.localScale=item.scale;group.alpha=1;item.sliderGroup.gameObject.SetActive(visible);return;
            }
            if(visible&&!item.sliderGroup.gameObject.activeSelf)
            {item.sliderGroup.localPosition=origin;item.sliderGroup.localScale=item.scale*.03f;group.alpha=0;item.sliderGroup.gameObject.SetActive(true);}
            item.motion=DOTween.Sequence().SetUpdate(true)
                .Join(item.sliderGroup.DOLocalMoveY(visible?item.position.y:origin.y,slideDuration).SetEase(Ease.OutCubic))
                .Join(item.sliderGroup.DOScale(visible?item.scale:item.scale*.03f,slideDuration).SetEase(Ease.OutCubic))
                .Join(group.DOFade(visible?1:0,slideDuration*.8f))
                .OnComplete(()=>{item.motion=null;if(!visible)item.sliderGroup.gameObject.SetActive(false);item.sliderGroup.localPosition=item.position;item.sliderGroup.localScale=item.scale;group.alpha=1;});
        }
        void LayoutRows(bool animate)
        {
            float removed=0;
            foreach(var row in soundRows??generalRows)
            {
                if(layout.TryGetValue(row,out var old))old?.Kill();
                float y=positions[row].y+removed;
                if(animate)layout[row]=row.DOAnchorPosY(y,slideDuration).SetUpdate(true).SetEase(Ease.OutCubic);
                else{var p=row.anchoredPosition;p.y=y;row.anchoredPosition=p;}
                if(row==music.row&&!music.visible)removed+=music.collapseHeight;
                if(row==sound.row&&!sound.visible)removed+=sound.collapseHeight;
            }
        }
        public static string PageDescription(Page page)=>page==Page.Notifications?"Manage notifications in Android system settings.":page==Page.Account?"View your account and edit your Flood Fill username.":page==Page.Sound?"Adjust master, music and sound effects volume.":page==Page.Cloud?"Back up and synchronize your progress with Google Play Games.":page==Page.Camera?"Adjust rotation, zoom and pan controls.":"Choose your sound, camera and cloud preferences.";
        public void PreviewPage(Page page)
        {
            if(Application.isPlaying){SwitchPage(page);return;}
            foreach(var root in Pages)if(root!=null)root.gameObject.SetActive(root==Root(page));
        }
        public void OpenCamera()=>SwitchPage(Page.Camera);
        public void OpenSound()=>SwitchPage(Page.Sound);
        public void OpenAccount()=>SwitchPage(Page.Account);
        public void OpenNotifications()=>SwitchPage(Page.Notifications);
        public void OpenCloud()=>SwitchPage(Page.Cloud);
        public bool Back()
        {
            if(CurrentPage!=Page.General){SwitchPage(Page.General);return true;}
            return IsTransitioning;
        }
        void SwitchPage(Page target)
        {
            Initialize();if(CurrentPage==target)return;
            var incomingPage=Root(target);if(incomingPage==null)return;
            GetComponent<PromptMotion>()?.FinishOpening();
            pageMotion?.Kill();pageMotion=null;SyncAudio(false);SyncCameraPan(false);
            var outgoing=Rows(CurrentPage);var incoming=Rows(target);var outgoingPage=Root(CurrentPage);
            foreach(var page in Pages)if(page!=null){SetPageInput(page,false);if(page!=outgoingPage&&page!=incomingPage)page.gameObject.SetActive(false);}
            bool wasVisible=incomingPage.gameObject.activeSelf;CurrentPage=target;
            float width=((RectTransform)generalPage.parent).rect.width+100;
            float direction=target==Page.General?-1:1;
            if(!wasVisible)foreach(var row in incoming){var p=row.anchoredPosition;p.x=positions[row].x+direction*width;row.anchoredPosition=p;}
            incomingPage.gameObject.SetActive(true);
            foreach(var row in incoming)if(!row.gameObject.activeSelf){var p=row.anchoredPosition;p.x=positions[row].x;row.anchoredPosition=p;}
            pageMotion=DOTween.Sequence().SetUpdate(true);
            int slot=0;foreach(var row in outgoing)if(row.gameObject.activeSelf)pageMotion.Insert(slot++*stagger,row.DOAnchorPosX(positions[row].x-direction*width,slideDuration).SetEase(Ease.InCubic));
            float start=slot==0?0:(slot-1)*stagger+slideDuration;
            pageMotion.InsertCallback(start,()=>outgoingPage.gameObject.SetActive(false));
            slot=0;foreach(var row in incoming)if(row.gameObject.activeSelf)pageMotion.Insert(start+slot++*stagger,row.DOAnchorPosX(positions[row].x,slideDuration).SetEase(Ease.OutCubic));
            if(description!=null)description.text=PageDescription(target);
            heading.text=target==Page.Camera?"CAMERA OPTIONS":target==Page.Sound?"SOUND SETTINGS":target==Page.Cloud?"CLOUD SETTINGS":target==Page.Account?"ACCOUNT":target==Page.Notifications?"NOTIFICATIONS":normalHeading;
            pageMotion.OnComplete(()=>{pageMotion=null;SetPageInput(incomingPage,true);foreach(var row in incoming){var p=row.anchoredPosition;p.x=positions[row].x;row.anchoredPosition=p;}foreach(var row in outgoing){var p=row.anchoredPosition;p.x=positions[row].x;row.anchoredPosition=p;}});
        }
        static void SetPageInput(RectTransform page,bool active){if(page==null)return;var group=page.GetComponent<CanvasGroup>();group.interactable=active;group.blocksRaycasts=active;}
        void ChangeCamera(int kind,float value)
        {if(kind==0)preferences.rotation=value;else if(kind==1)preferences.zoom=value;else preferences.pan=value;ApplyCamera();}
        void ApplyCamera()
        {
            dirty=true;preferences.Validate();if(cameraRig==null)cameraRig=UnityEngine.Object.FindAnyObjectByType<OrbitCameraController>();cameraRig?.ApplyUserSettings(preferences);UpdateCameraLabels();SyncCameraPan(CameraPage&&isActiveAndEnabled&&!IsTransitioning);
        }
        void SyncCameraPan(bool animate)
        {if(cameraPan?.sliderGroup!=null)SetAudioRow(cameraPan,preferences.panEnabled,animate);}
        void UpdateCameraLabels()
        {
            rotationValue.text=Mathf.RoundToInt(preferences.rotation*100)+"%";zoomValue.text=Mathf.RoundToInt(preferences.zoom*100)+"%";panValue.text=Mathf.RoundToInt(preferences.pan*100)+"%";
            pan.interactable=preferences.panEnabled;
            var ui=GetComponentInParent<MobileUI>();ui?.ExecuteCameraToggleVisual(panEnabled);
        }
        void ResetPositions(){foreach(var item in positions)item.Key.anchoredPosition=item.Value;foreach(var page in Pages)SetPageInput(page,true);}
        void StopMotions(){pageMotion?.Kill();pageMotion=null;foreach(var tween in layout.Values)tween?.Kill();layout.Clear();foreach(var item in new[]{music,sound,cameraPan})if(item!=null){item.motion?.Kill();item.motion=null;}}
        void OnDisable()
        {
            if(!initialized)return;if(audioOwner!=null)audioOwner.SettingsChanged-=AudioChanged;audioOwner=null;StopMotions();ResetPositions();
            foreach(var item in new[]{music,sound,cameraPan})if(item?.sliderGroup!=null){item.sliderGroup.localPosition=item.position;item.sliderGroup.localScale=item.scale;}
            if(dirty){preferences.Save();dirty=false;}
        }
        public void FlushPreferences(){if(dirty){preferences.Save();dirty=false;}}
        void OnApplicationPause(bool paused){if(paused&&dirty){preferences.Save();dirty=false;}}
        void OnApplicationQuit(){if(dirty)preferences.Save();}
    }
}
