using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using DG.Tweening;
using UnityEngine.EventSystems;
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
        private static double deadline,animationReady;
        private static long closeCoins,closeDiamonds;
        private static Vector3 closingScale;
        private static Vector3 restingPosition,restingScale;
        private static float pausedTime,attentionAngle,attentionPulse;
        private static Transform attentionIcon;
        private static Vector3 attentionScale;
        private static Quaternion attentionRotation;
        private static double attentionStart,attentionLast,attentionRest,attentionLongestRest;
        private static bool attentionRepeated;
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
        private static void CloseAndFinish(FloodEconomyUI3D view)
        {
            view.closePurchase.onClick.Invoke();
            (typeof(FloodEconomyUI3D).GetField("purchaseAnimation",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(view) as Sequence)?.Complete();
        }
        private static void OutsideClick(FloodEconomyUI3D view)
        {
            var data=new PointerEventData(EventSystem.current){position=new Vector2(2,2),button=PointerEventData.InputButton.Left};
            Canvas.ForceUpdateCanvases();var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(data,hits);Check(hits.Count>0,"Outside tap hits the modal backdrop");
            data.pointerPressRaycast=hits[0];Check(hits[0].gameObject.transform.IsChildOf(view.transform),"Backdrop blocks underlying game buttons");
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,data,ExecuteEvents.pointerClickHandler);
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
                if(stage==2)
                {
                    double now=EditorApplication.timeSinceStartup;
                    float angle=Quaternion.Angle(attentionIcon.localRotation,attentionRotation),pulse=attentionIcon.localScale.x/attentionScale.x;
                    attentionAngle=Mathf.Max(attentionAngle,angle);attentionPulse=Mathf.Max(attentionPulse,pulse);
                    if(angle<.01f&&Mathf.Abs(pulse-1)<.001f)attentionRest+=now-attentionLast;else attentionRest=0;
                    attentionLongestRest=Math.Max(attentionLongestRest,attentionRest);attentionLast=now;
                    if(now-attentionStart>1.3&&angle>.1f)attentionRepeated=true;
                    if(now<animationReady)return;
                    Check(attentionAngle>.5f&&attentionPulse>1.03f,"Ad icon shakes and pulses while scaled time is paused");
                    Check(attentionLongestRest>.3&&attentionRepeated,"Ad icon pauses at rest then repeats the burst");
                    File.WriteAllText("/tmp/FloodShopLayout.txt",string.Join("\n",new[]{view.buyCoins,view.buyDiamonds,view.watchAd}.Select(b=>b.name+" sprite="+b.image.sprite.name+" rect="+((RectTransform)b.transform).rect+" content="+((RectTransform)b.transform.Find("ButtonContent")).rect+" label="+b.GetComponentInChildren<TMPro.TMP_Text>().rectTransform.rect)));
                    Capture(ui,540,960,"/tmp/FloodInGameShop.png");
                    Check(Mathf.Approximately(Time.time,pausedTime),"Scaled clock stayed frozen");
                    Check(Vector3.Distance(view.replenishmentCard.localPosition,restingPosition)<.01f&&Vector3.Distance(view.replenishmentCard.localScale,restingScale)<.001f,"Popup finishes at authored position/scale while timeScale is zero");
                    Check(Mathf.Approximately(view.replenishmentCard.GetComponent<CanvasGroup>().alpha,1),"Popup fully visible after animation");
                    var canvas=ui.GetComponent<Canvas>();var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
                    var inside=new PointerEventData(EventSystem.current){position=RectTransformUtility.WorldToScreenPoint(camera,view.replenishmentCard.TransformPoint(view.replenishmentCard.rect.center)),button=PointerEventData.InputButton.Left};
                    view.OnPointerClick(inside);Check(view.buyCoins.interactable&&view.replenishment.activeSelf,"Inside tap keeps popup open");
                    closeCoins=FloodEconomyService3D.Coins;closeDiamonds=FloodEconomyService3D.Diamonds;closingScale=view.replenishmentCard.localScale;
                    Check(view.purchaseFeedback.text=="","Affordable popup has no unnecessary feedback");
                    OutsideClick(view);Check(view.replenishment.activeSelf&&game.IsGamePaused&&!view.buyCoins.interactable,"Outside tap starts reverse and keeps gameplay paused");
                    Check(view.purchaseFeedback.text=="","Closing does not create an insufficient-currency message");
                    OutsideClick(view);view.buyCoins.onClick.Invoke();Check(FloodEconomyService3D.Coins==closeCoins&&FloodEconomyService3D.Diamonds==closeDiamonds,"Closing cannot trigger a purchase");
                    var reverse=typeof(FloodEconomyUI3D).GetField("purchaseAnimation",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(view) as Sequence;
                    reverse.Goto(view.replenishmentOpenDuration*.5f,false);
                    Check(view.replenishment.activeSelf&&view.replenishmentCard.localScale.x<closingScale.x,"Reverse shrinks popup before disabling it");reverse.Play();
                    animationReady=EditorApplication.timeSinceStartup+view.replenishmentOpenDuration;stage=3;return;
                }
                if(stage==3)
                {
                    if(EditorApplication.timeSinceStartup<animationReady)return;
                    animationReady=EditorApplication.timeSinceStartup+view.replenishmentOpenDuration+.1;stage=4;return;
                }
                if(stage==4)
                {
                    if(EditorApplication.timeSinceStartup<animationReady)return;
                    Check(!view.replenishment.activeSelf&&!game.IsGamePaused,"Reverse finishes unscaled and resumes gameplay");
                    Check(Vector3.Distance(view.replenishmentCard.localPosition,restingPosition)<.01f&&Vector3.Distance(view.replenishmentCard.localScale,restingScale)<.001f,"Reverse close restores authored pose");
                    Check(Quaternion.Angle(attentionIcon.localRotation,attentionRotation)<.01f&&Vector3.Distance(attentionIcon.localScale,attentionScale)<.001f,"Closing resets ad icon rotation and scale");
                    var lowFunds=FloodPowerUpInventory3D.ReadIsolatedTestProfile(root);lowFunds.economy.coins=lowFunds.economy.diamonds=0;
                    Check(FloodPowerUpInventory3D.SaveIsolatedTestProfile(root,lowFunds.economy,lowFunds.stock,out _),"Isolated insufficient-funds fixture");
                    Check(view.OpenPurchase(0),"Animated popup reopens");
                    Check(view.purchaseFeedback.text=="Not enough coins or diamonds.","Required insufficient-funds warning remains visible");
                    stage=5;return;
                }
                if(stage==5)
                {
                    var position=view.replenishmentCard.localPosition;var scale=view.replenishmentCard.localScale;
                    OutsideClick(view);Check(Vector3.Distance(view.replenishmentCard.localPosition,position)<.01f&&Vector3.Distance(view.replenishmentCard.localScale,scale)<.001f,"Dismiss during opening reverses without jumping");
                    ui.OpenLevelSelection();Time.timeScale=1;
                    Check(!view.replenishment.activeSelf&&Vector3.Distance(view.replenishmentCard.localPosition,restingPosition)<.01f&&Vector3.Distance(view.replenishmentCard.localScale,restingScale)<.001f,"Navigation cancels reverse and restores authored transform");
                    Check(!errors,"No null/destroyed-reference exceptions");File.WriteAllText("/tmp/FloodReplenishmentLabelVerification.txt","PASS: "+checks+" checks; backdrop raycasts and inside taps; reverse close, duplicate outside taps, purchases blocked while closing, unscaled completion, interrupted opening/navigation; five origins, ad animation and existing purchases.\n");
                    EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);return;
                }
                if(stage==1)
                {
                    if(game.IsLoading||!game.CanChooseColor||Time.time<game.BoardManager.VisualsSettledAt)return;
                    long coins=FloodEconomyService3D.Coins,diamonds=FloodEconomyService3D.Diamonds;
                    restingPosition=view.replenishmentCard.localPosition;restingScale=view.replenishmentCard.localScale;
                    var origin=(RectTransform)(kind<3?ui.GetComponentInChildren<FloodPowerUpBar3D>(true).buttons[kind].transform:kind==3?ui.GetComponentInChildren<FloodUndoButton3D>(true).transform:ui.GetComponentsInChildren<FloodFillUIAction3D>(true).Single(a=>a.action==FloodFillUIAction.PromptAutoSolver).transform);
                    Vector3 originCenter=origin.TransformPoint(origin.rect.center);

                    if(kind<3)ui.GetComponentInChildren<FloodPowerUpBar3D>(true).buttons[kind].onClick.Invoke();
                    else if(kind==3)ui.GetComponentInChildren<FloodUndoButton3D>(true).GetComponent<Button>().onClick.Invoke();
                    else Check(view.OpenPurchase(4),"Internal solver placeholder opens only through the test harness");
                    Check(view.replenishment.activeSelf,"Zero-stock button opens popup without optional label: "+kind);
                    var panelState=view.replenishmentCard.GetComponent<FloodReplenishmentPanel3D>();var panelImage=view.replenishmentCard.GetComponent<Image>();
                    Check(panelState!=null&&panelState.IsMirrored==(kind==2),"Only Color Blast mirrors its panel artwork: "+kind);
                    Check(panelImage.sprite==(kind==3?panelState.undoSprite:kind==1?panelState.centerSprite:panelState.leftSprite),"Power-up uses its assigned pointer sprite: "+kind);
                    if(kind==2)
                    {
                        var uv=panelImage.sprite.uv[0];var vertex=UIVertex.simpleVert;vertex.position=new Vector3(7,9,0);vertex.uv0=uv;
                        using(var mesh=new VertexHelper())
                        {
                            mesh.AddVert(vertex);panelState.ModifyMesh(mesh);var flipped=new UIVertex();mesh.PopulateUIVertex(ref flipped,0);
                            float expected=panelImage.sprite.uv.Min(v=>v.x)+panelImage.sprite.uv.Max(v=>v.x)-uv.x;
                            Check(Mathf.Approximately(flipped.uv0.x,expected)&&flipped.position==vertex.position,"Panel mirroring flips UVs without changing layout geometry");
                        }
                    }
                    Check(view.coinPrice.transform.localScale.x>0&&view.adLabel.transform.localScale.x>0,"Panel mirroring keeps child text upright: "+kind);
                    Check(Vector3.Distance(view.replenishmentCard.TransformPoint(view.replenishmentCard.rect.center),originCenter)<.05f,"Popup starts within the tapped button: "+kind);
                    Check(view.replenishmentCard.localScale.magnitude<restingScale.magnitude*.5f,"Popup starts small: "+kind);
                    var purchaseButtons=new[]{view.buyCoins,view.buyDiamonds,view.watchAd};var expectedIcons=new[]{view.visuals.coin,view.visuals.diamond,view.visuals.rewardedAd};
                    for(int i=0;i<3;i++)
                    {
                        var icon=purchaseButtons[i].transform.Find("ButtonContent/Icon").GetComponent<Image>();
                        Check(icon.sprite!=null&&icon.sprite.name=="currency_panel_sprite_sheet_"+(i==0?11:i==1?12:10)&&icon.preserveAspect&&!icon.raycastTarget,"Authored price icon remains connected: "+kind+"/"+i);
                    }
                    var config=FloodEconomyService3D.Config;
                    if(kind<3)Check(view.coinPrice.text==config.coinPrices[kind].ToString("N0"),"Compact coin label: "+kind);
                    if(kind<4)Check(view.diamondPrice.text==config.diamondPrices[kind].ToString("N0"),"Compact diamond label: "+kind);
                    Check(view.adLabel.text=="WATCH AD","Reference ad button label: "+kind);
                    if(kind==3)
                    {
                        (typeof(FloodEconomyUI3D).GetField("purchaseAnimation",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(view) as Sequence)?.Complete();var panelCorners=new Vector3[4];var buttonCorners=new Vector3[4];view.replenishmentCard.GetWorldCorners(panelCorners);origin.GetWorldCorners(buttonCorners);
                        Check(Mathf.Abs(panelCorners[2].x-buttonCorners[2].x)<.05f&&panelCorners[0].y>buttonCorners[1].y,"Undo popup is right-aligned above the Undo button");
                        Check(Vector3.Distance(view.replenishmentCard.localScale,restingScale)<.001f,"Undo popup keeps the same authored scale as other power-ups");
                        Check(view.replenishmentCard.GetComponent<Image>().sprite==panelState.undoSprite&&panelState.undoSprite!=null,"Undo uses its dedicated right-pointer sprite");
                    }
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
                        view.watchAd.onClick.Invoke();Check(FloodAutoSolverInventory3D.Count==0,"Ad placeholder grants no solver");CloseAndFinish(view);
                    }
                    Check(!game.IsGamePaused,"Gameplay resumes after popup: "+kind);
                    Check(Vector3.Distance(view.replenishmentCard.localPosition,restingPosition)<.01f&&Vector3.Distance(view.replenishmentCard.localScale,restingScale)<.001f,"Early close restores transform: "+kind);kind++;
                    if(kind<5)return;
                    // Also cover an Inspector reference whose assigned Unity object was destroyed.
                    var text=new GameObject("Destroyed optional ad-progress label",typeof(RectTransform),typeof(TMPro.TextMeshProUGUI)).GetComponent<TMPro.TMP_Text>();view.adProgress=text;UnityEngine.Object.DestroyImmediate(text.gameObject);
                    Check(view.OpenPurchase(0),"Destroyed optional Unity label is safe");CloseAndFinish(view);
                    Check(view.OpenPurchase(0),"Open for unscaled timing check");Time.timeScale=0;pausedTime=Time.time;
                    attentionIcon=view.watchAd.transform.Find("ButtonContent/Icon");Check(attentionIcon.GetComponent<FloodAdIconAttention3D>()!=null,"Ad icon has authored attention component");
                    attentionScale=attentionIcon.localScale;attentionRotation=attentionIcon.localRotation;attentionStart=attentionLast=EditorApplication.timeSinceStartup;animationReady=attentionStart+2.7;stage=2;
                }
            }
            catch(Exception e){Time.timeScale=1;Debug.LogException(e);File.WriteAllText("/tmp/FloodReplenishmentLabelVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}
