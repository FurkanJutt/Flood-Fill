using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class FloodReplenishmentLabelVerification3D
    {
        private static string root;
        private static double deadline;
        private static int stage,checks,kind;
        private static bool errors;
        private static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use isolated /tmp project.");
            root=Path.Combine(FloodProfilePaths3D.TestBase,"replenishment-label-"+Guid.NewGuid().ToString("N"));FloodProfilePaths3D.SetEditorTestRoot(root);FloodPowerUpInventory3D.ResetCacheForVerification();FloodLevelProgression3D.Reload();
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+100;Application.logMessageReceived+=Log;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static void Log(string message,string trace,LogType type)
        {if(type==LogType.Exception&&(message.Contains("NullReferenceException")||message.Contains("MissingReferenceException")))errors=true;}
        private static void Capture(FloodFillMobileUI3D ui,int width,int height,string path)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var canvas=ui.GetComponent<Canvas>();var camera=Camera.main;var mode=canvas.renderMode;var oldCamera=canvas.worldCamera;int mask=camera.cullingMask;
            var target=new RenderTexture(width,height,24);camera.targetTexture=target;camera.cullingMask|=1<<5;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            Canvas.ForceUpdateCanvases();foreach(var fit in ui.GetComponentsInChildren<FloodFillUIFit3D>())fit.SendMessage("LateUpdate");Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
            var picture=new Texture2D(width,height,TextureFormat.RGB24,false);picture.ReadPixels(new Rect(0,0,width,height),0,0);picture.Apply();File.WriteAllBytes(path,picture.EncodeToPNG());
            RenderTexture.active=null;camera.targetTexture=null;camera.cullingMask=mask;canvas.renderMode=mode;canvas.worldCamera=oldCamera;target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(picture);
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Replenishment test timed out at "+stage);
                if(!Application.isPlaying)return;
                var ui=UnityEngine.Object.FindAnyObjectByType<FloodFillMobileUI3D>();var game=UnityEngine.Object.FindAnyObjectByType<FloodFillGameManager3D>();if(ui==null||!ui.IsBuilt||game==null)return;
                var view=ui.GetComponentInChildren<FloodEconomyUI3D>(true);if(view==null)return;
                if(stage==0)
                {
                    // Use the current customized scene, including its empty optional label reference.
                    view.adProgress=null;Check(view.adProgress==null,"Optional ad-progress label is absent");
                    var profile=FloodPowerUpInventory3D.ReadIsolatedTestProfile(root);Array.Clear(profile.stock,0,5);profile.economy.coins=2000;profile.economy.diamonds=200;
                    Check(FloodPowerUpInventory3D.SaveIsolatedTestProfile(root,profile.economy,profile.stock,out var error),"Isolated empty inventory fixture: "+error);
                    ui.StartSelectedLevel(0,0,1);stage=1;return;
                }
                if(stage==1)
                {
                    if(game.IsLoading||!game.CanChooseColor||Time.time<game.BoardManager.VisualsSettledAt)return;
                    long coins=FloodEconomyService3D.Coins,diamonds=FloodEconomyService3D.Diamonds;
                    if(kind<3)ui.GetComponentInChildren<FloodPowerUpBar3D>(true).buttons[kind].onClick.Invoke();
                    else if(kind==3)ui.GetComponentInChildren<FloodUndoButton3D>(true).GetComponent<Button>().onClick.Invoke();
                    else ui.ExecuteAuthoredAction(FloodFillUIAction.PromptAutoSolver,0);
                    Check(view.replenishment.activeSelf,"Zero-stock button opens popup without optional label: "+kind);
                    var purchaseButtons=new[]{view.buyCoins,view.buyDiamonds,view.watchAd};var expectedIcons=new[]{view.visuals.coin,view.visuals.diamond,view.visuals.rewardedAd};
                    for(int i=0;i<3;i++)
                    {
                        var icon=purchaseButtons[i].transform.Find("ButtonContent/Icon").GetComponent<Image>();
                        Check(icon.sprite!=null&&icon.sprite==expectedIcons[i]&&icon.preserveAspect&&!icon.raycastTarget,"Authored price icon remains connected: "+kind+"/"+i);
                    }
                    var config=FloodEconomyService3D.Config;
                    if(kind<3)Check(view.coinPrice.text==config.coinPrices[kind].ToString("N0")+" - ×1","Compact coin label: "+kind);
                    if(kind<4)Check(view.diamondPrice.text==config.diamondPrices[kind].ToString("N0")+" - ×1","Compact diamond label: "+kind);
                    Check(view.adLabel.text==(kind==4?config.futureAds.adsPerAutoSolver:1)+" - ×"+(kind==3?config.futureAds.undoFirst:kind==4?1:kind==0?config.futureAds.swapReward:kind==1?config.futureAds.hintReward:config.futureAds.blastReward),"Compact ad label: "+kind);
                    if(kind==0){Capture(ui,432,936,"/tmp/FloodReplenishmentIcons.png");Capture(ui,768,1024,"/tmp/FloodReplenishmentIconsTablet.png");}
                    Check(game.IsGamePaused&&!game.CanInteract,"Popup pauses gameplay: "+kind);Check(!view.watchAd.interactable,"Ads remain disabled: "+kind);
                    if(kind<4)
                    {
                        bool useCoins=kind<3;(useCoins?view.buyCoins:view.buyDiamonds).onClick.Invoke();
                        Check(!view.replenishment.activeSelf&&FloodPowerUpInventory3D.Quantity((FloodPowerUpKind)kind)==1,"Purchase succeeds and closes: "+kind);
                        Check(FloodEconomyService3D.Coins==coins-(useCoins?FloodEconomyService3D.Config.coinPrices[kind]:0)&&FloodEconomyService3D.Diamonds==diamonds-(useCoins?0:FloodEconomyService3D.Config.diamondPrices[kind]),"Purchase charges exact price: "+kind);
                    }
                    else
                    {
                        Check(!view.buyCoins.gameObject.activeSelf&&!view.buyDiamonds.gameObject.activeSelf,"Auto Solver cannot be purchased");
                        view.watchAd.onClick.Invoke();Check(FloodAutoSolverInventory3D.Count==0,"Ad placeholder grants no solver");view.closePurchase.onClick.Invoke();
                    }
                    Check(!game.IsGamePaused,"Gameplay resumes after popup: "+kind);kind++;
                    if(kind<5)return;
                    // Also cover an Inspector reference whose assigned Unity object was destroyed.
                    var text=new GameObject("Destroyed optional ad-progress label",typeof(RectTransform),typeof(TMPro.TextMeshProUGUI)).GetComponent<TMPro.TMP_Text>();view.adProgress=text;UnityEngine.Object.DestroyImmediate(text.gameObject);
                    Check(view.OpenPurchase(0),"Destroyed optional Unity label is safe");view.closePurchase.onClick.Invoke();
                    Check(!errors,"No null/destroyed-reference exceptions");File.WriteAllText("/tmp/FloodReplenishmentLabelVerification.txt","PASS: "+checks+" checks; current customized scene with missing ad-progress label; all five zero-stock buttons; four purchases and exact charges; pause/resume; disabled ads; destroyed optional label.\n");
                    EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
                }
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodReplenishmentLabelVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}
