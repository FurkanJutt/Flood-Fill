#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Tutorial;
using FloodFill.RemoteServices.Messaging;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.RemoteServices.Announcements.Verification
{
    public static class AnnouncementPresentationVerification
    {
        static IEnumerator routine;static int checks;static double deadline;static readonly BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        static void Check(bool value,string name){checks++;if(!value)throw new Exception(name);}
        public static void BeginBatch(){EditorApplication.delayCall+=Begin;}
        static void Begin()
        {
            if(!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required");string root=Path.Combine(ProfilePaths.TestBase,"announcement-ui-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();TutorialStartup.Store(new TutorialProfile{completed=true,migrated=true});EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorSceneManager.playModeStartScene=null;EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");routine=Run();deadline=EditorApplication.timeSinceStartup+150;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick(){try{if(EditorApplication.timeSinceStartup>deadline)throw new Exception("UI timeout");if(!Application.isPlaying)return;EditorApplication.QueuePlayerLoopUpdate();if(routine.Current is CustomYieldInstruction waiting&&waiting.keepWaiting)return;if(routine.MoveNext())return;File.WriteAllText("/tmp/FloodAnnouncementPresentationVerification.txt","PASS: "+checks+" checks: Main Menu-only safe points, tutorial/settings/dev/gameplay/modal/push gates, preview dismissal, scrolling, portrait renders.");Finish(0);}catch(Exception e){File.WriteAllText("/tmp/FloodAnnouncementPresentationVerification.txt","FAIL: "+e);Debug.LogException(e);Finish(1);}}
        static void Finish(int code){EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(code);}
        static void Show(MobileUI ui,string name){var screen=ui.transform.Find("SafeArea/"+name).gameObject;typeof(MobileUI).GetMethod("Show",Hidden).Invoke(ui,new object[]{screen});DG.Tweening.DOTween.CompleteAll();}
        sealed class Fake: IAnnouncementProvider
        {
            public Announcement row=AnnouncementsUI.Examples()[0];
            public System.Threading.Tasks.Task<bool> Tester(string id)=>System.Threading.Tasks.Task.FromResult(false);
            public System.Threading.Tasks.Task<AnnouncementPage> Fetch(string scope,string uid,int max)=>System.Threading.Tasks.Task.FromResult(new AnnouncementPage{items=scope=="global"?new System.Collections.Generic.List<Announcement>{row}:new System.Collections.Generic.List<Announcement>()});
            public System.Threading.Tasks.Task<Announcement> Get(string scope,string uid,string id)=>System.Threading.Tasks.Task.FromResult(row);
        }
        static IEnumerator Run()
        {
            MobileUI ui;while((ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>())==null||!ui.IsBuilt||!UnityEngine.Object.FindAnyObjectByType<GameManager>().IsReady)yield return null;
            var view=ui.GetComponentInChildren<AnnouncementsUI>(true);Check(view!=null,"configured scene prefab");Show(ui,"MainMenu");yield return null;Check(ui.AnnouncementsSafePoint,"unobstructed post onboarding menu");
            foreach(string page in new[]{"Settings","DevelopmentTools","GameplayHUD","LevelSelectionPanel"}){Show(ui,page);yield return null;Check(!ui.AnnouncementsSafePoint,"no automatic popup on "+page);}
            Show(ui,"MainMenu");TutorialStartup.Store(new TutorialProfile{completed=false,migrated=false});Check(!ui.AnnouncementsSafePoint,"no automatic popup in onboarding");TutorialStartup.Store(new TutorialProfile{completed=true,migrated=true});
            var confirmation=ui.transform.Find("SafeArea/HomeConfirmation").gameObject;confirmation.SetActive(true);yield return null;Check(!ui.AnnouncementsSafePoint&&!ui.AnnouncementPresentationStable,"existing prompt prevents overlap");confirmation.SetActive(false);
            var push=ui.GetComponentInChildren<MessagingNotificationView>(true);push.enabled=false;push.panel.gameObject.SetActive(true);Check(!ui.AnnouncementsSafePoint,"visible push prevents automatic popup");push.panel.gameObject.SetActive(false);push.enabled=true;
            view.PreviewScreen();yield return new WaitForSecondsRealtime(.4f);Check(view.IsOpen&&ui.FirebaseBlocking&&!ui.NotificationsAllowed&&!ui.AppUpdateSafePoint,"announcement blocks existing notifications and other modals");Check(view.content.childCount==6,"six bounded rows");Capture(ui,view.screen,"AnnouncementScreenPortrait",432,960);view.Back();yield return new WaitForSecondsRealtime(.5f);Check(!view.IsOpen&&ui.AnnouncementsSafePoint,"screen back restores modal gates");
            for(int i=0;i<5;i++)view.PreviewPopup();yield return new WaitForSecondsRealtime(.4f);Canvas.ForceUpdateCanvases();Check(view.message.preferredHeight>view.message.GetComponentInParent<ScrollRect>().viewport.rect.height,"long text requires scroll");Capture(ui,view.popup,"AnnouncementLongPopupPortrait",432,960);Capture(ui,view.popup,"AnnouncementLongPopupShortPortrait",432,768);view.CloseDetails();yield return new WaitForSecondsRealtime(.5f);Check(!view.IsOpen&&ui.AnnouncementsSafePoint,"details close hides blocker and restores menu");view.PreviewReset();yield return new WaitForSecondsRealtime(.35f);Capture(ui,view.resetPrompt,"AnnouncementResetPortrait",432,960);view.CancelReset();yield return new WaitForSecondsRealtime(.5f);Check(!view.IsOpen,"reset cancellation dismisses");
            Show(ui,"MainMenu");var announcements=AnnouncementService.Instance;var fake=new Fake();announcements.VerifyWith(fake,"presentation-alice");announcements.Refresh();yield return new WaitForSecondsRealtime(.4f);Check(view.popup.activeSelf&&announcements.AutomaticPresented,"automatic popup presented once at safe menu");Check(announcements.History.State(fake.row).read&&!announcements.History.State(fake.row).acknowledged,"successful presentation read but not acknowledged");view.CloseForNavigation();yield return null;Check(!view.IsOpen&&!announcements.History.State(fake.row).acknowledged,"interruption does not acknowledge or open second automatic popup");announcements.configuration=UnityEngine.Object.Instantiate(announcements.configuration);announcements.configuration.automaticAnnouncementPopupsEnabled=false;
            Show(ui,"MainMenu");Capture(ui,ui.transform.Find("SafeArea/MainMenu").gameObject,"AnnouncementMainMenuPortrait",432,960);
        }
        static void Capture(MobileUI ui,GameObject screen,string file,int width,int height)
        {
            var canvas=ui.GetComponent<Canvas>();var mode=canvas.renderMode;var old=canvas.worldCamera;var go=new GameObject("Announcement test camera",typeof(Camera));var camera=go.GetComponent<Camera>();camera.cullingMask=1<<5;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.005f,.018f,.045f);var target=new RenderTexture(width,height,24);camera.targetTexture=target;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;Canvas.ForceUpdateCanvases();foreach(var fit in screen.GetComponentsInChildren<UIFit>(true))fit.SendMessage("LateUpdate");Canvas.ForceUpdateCanvases();camera.Render();var card=screen.GetComponent<PromptMotion>()?.card;if(card!=null){var corners=new Vector3[4];card.GetWorldCorners(corners);foreach(var corner in corners){var p=camera.WorldToViewportPoint(corner);Check(p.x>=-.01f&&p.x<=1.01f&&p.y>=-.01f&&p.y<=1.01f,"portrait card inside viewport");}}
            RenderTexture.active=target;var image=new Texture2D(width,height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes("/tmp/"+file+".png",image.EncodeToPNG());RenderTexture.active=null;canvas.renderMode=mode;canvas.worldCamera=old;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(go);target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
#endif
