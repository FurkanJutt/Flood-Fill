using System;
using System.IO;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Tutorial;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class TutorialHighlightVerification
    {
        static double deadline;static int checks;
        static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            var path=Path.Combine(ProfilePaths.TestBase,"clean-highlight-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(path);ProfilePaths.SetEditorTestRoot(path);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();
            TutorialStartup.RequestFreshOnboarding();EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            deadline=EditorApplication.timeSinceStartup+120;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Highlight verification timed out.");
                if(!Application.isPlaying)return;var t=TutorialManager.Instance;if(t==null||!t.Active||!t.game.CanInteract||Time.time<t.game.BoardManager.VisualsSettledAt)return;
                switch(t.State.step)
                {
                    case "objective":t.Acknowledge();return;
                    case "choose":t.game.SelectColor(t.CurrentLesson.color);return;
                    case "recolor":t.game.ExecuteHintMove(t.game.BoardManager.CellAtLogical(t.CurrentLesson.target),t.CurrentLesson.color);return;
                    case "merge":t.game.ExecuteHintMove(t.game.BoardManager.CellAtLogical(t.CurrentLesson.target),t.CurrentLesson.mergeColor);return;
                    case "moves":break;
                    default:return;
                }
                var image=t.presenter.informationHighlight;if(image==null||!image.gameObject.activeInHierarchy)return;
                Check(!t.presenter.hand.gameObject.activeSelf,"No information pointer");Check(image.type==Image.Type.Sliced&&!image.fillCenter,"One sliced hollow frame");
                Check(image.color.r==1&&image.color.g==1&&image.color.b==1,"Neutral white frame");Check(image.sprite!=null&&image.sprite.border.sqrMagnitude>0,"Existing rounded sprite has slicing borders");
                Check(t.ui.TutorialMovesTarget.GetComponent<Outline>()==null,"Duplicated sprite Outline removed");Check(!image.raycastTarget,"Highlight cannot block input");
                Canvas.ForceUpdateCanvases();t.presenter.SendMessage("LateUpdate");
                var target=t.ui.TutorialMovesTarget;var world=new Vector3[4];target.GetWorldCorners(world);var parent=(RectTransform)image.transform.parent;
                var lo=parent.InverseTransformPoint(world[0]);var hi=parent.InverseTransformPoint(world[2]);Check(image.rectTransform.rect.width>hi.x-lo.x&&image.rectTransform.rect.height>hi.y-lo.y,"Frame sits outside card bounds");
                Capture(t.ui);
                t.Acknowledge();t.presenter.Hide();Check(!image.gameObject.activeSelf,"Frame releases after guidance");
                File.WriteAllText("/tmp/FloodTutorialCleanHighlightVerification.txt","PASS: "+checks+" checks; single white sliced frame, no sprite Outline, no hand, no input blocking, outside target bounds and release.\n");EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodTutorialCleanHighlightVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static void Capture(MobileUI ui)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)throw new Exception("A rendered visual check is required.");
            var canvas=ui.GetComponent<Canvas>();var camera=Camera.main;var mode=canvas.renderMode;var previous=canvas.worldCamera;int mask=camera.cullingMask;
            var output=new RenderTexture(800,1600,24);camera.targetTexture=output;camera.cullingMask|=1<<5;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            Canvas.ForceUpdateCanvases();foreach(var fit in ui.GetComponentsInChildren<UIFit>())fit.SendMessage("LateUpdate");Canvas.ForceUpdateCanvases();ui.GetComponentInChildren<TutorialPresenter>().SendMessage("LateUpdate");camera.Render();RenderTexture.active=output;
            var image=new Texture2D(800,1600,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,800,1600),0,0);image.Apply();File.WriteAllBytes("/tmp/FloodTutorialCleanHighlight.png",image.EncodeToPNG());RenderTexture.active=null;camera.targetTexture=null;camera.cullingMask=mask;canvas.renderMode=mode;canvas.worldCamera=previous;output.Release();UnityEngine.Object.DestroyImmediate(output);UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
