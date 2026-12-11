using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class DevelopmentToolsScrollSetup
    {
        static Button Back(GameObject panel)=>panel.GetComponentsInChildren<Button>(true).First(b=>Enumerable.Range(0,b.onClick.GetPersistentEventCount()).Any(i=>b.onClick.GetPersistentMethodName(i)==nameof(MobileUI.CloseDevelopmentTools)));
        static RectTransform Rect(Transform value)=>(RectTransform)value;
        static void KeepFixed(RectTransform item,RectTransform card)
        {
            if(item.parent==card)return;
            // Hidden panels can have zero world scale from their entrance animation.
            // Preserve geometry in Card space without inverting that world transform.
            var matrix=Matrix4x4.identity;
            for(Transform current=item;current!=card;current=current.parent)
                matrix=Matrix4x4.TRS(current.localPosition,current.localRotation,current.localScale)*matrix;
            Vector3 pivot=matrix.MultiplyPoint3x4(Vector3.zero);
            item.SetParent(card,false);item.localRotation=matrix.rotation;item.localScale=matrix.lossyScale;
            item.anchorMin=item.anchorMax=new Vector2(.5f,.5f);item.anchoredPosition=new Vector2(pivot.x,pivot.y);
        }
        static LayoutElement Height(RectTransform row,float preferred)
        {
            var element=row.GetComponent<LayoutElement>()??row.gameObject.AddComponent<LayoutElement>();element.preferredHeight=preferred;element.minHeight=0;return element;
        }
        static VerticalLayoutGroup Stack(RectTransform rect,float spacing)
        {
            var layout=rect.GetComponent<VerticalLayoutGroup>()??rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment=TextAnchor.UpperCenter;layout.childControlWidth=false;layout.childControlHeight=true;
            layout.childForceExpandWidth=layout.childForceExpandHeight=false;layout.childScaleHeight=true;layout.childScaleWidth=true;layout.spacing=spacing;
            return layout;
        }
        public static void Configure(GameObject panel)
        {
            var old=panel.GetComponentInChildren<ScrollRect>(true);if(old==null)throw new InvalidOperationException("Development Tools viewport is missing.");
            var viewport=old.viewport;var content=old.content;var card=Rect(viewport.parent);var back=Rect(Back(panel).transform);
            var title=panel.GetComponentsInChildren<TMP_Text>(true).First(t=>t.text=="DEVELOPMENT TOOLS").rectTransform;
            KeepFixed(back,card);KeepFixed(title,card);
            float bottom=back.localPosition.y+back.rect.yMax*back.localScale.y+24;
            float top=title.localPosition.y+title.rect.yMin*title.localScale.y-24;
            float width=content.rect.width;
            viewport.anchorMin=Vector2.zero;viewport.anchorMax=Vector2.one;viewport.offsetMin=new Vector2(32,bottom-card.rect.yMin);viewport.offsetMax=new Vector2(-32,top-card.rect.yMax);
            var mask=viewport.GetComponent<RectMask2D>()??viewport.gameObject.AddComponent<RectMask2D>();
            var hit=viewport.GetComponent<Image>()??viewport.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
            var scroll=viewport.GetComponent<ScrollRect>();
            if(scroll==null){scroll=viewport.gameObject.AddComponent<ScrollRect>();EditorUtility.CopySerialized(old,scroll);}
            if(old!=scroll)UnityEngine.Object.DestroyImmediate(old);
            scroll.content=content;scroll.viewport=viewport;scroll.horizontal=false;scroll.vertical=true;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=50;
            var fit=content.GetComponent<UIFit>();if(fit!=null)fit.enabled=false;
            content.anchorMin=content.anchorMax=new Vector2(.5f,1);content.pivot=new Vector2(.5f,1);content.sizeDelta=new Vector2(width,content.sizeDelta.y);content.anchoredPosition=Vector2.zero;
            var layout=Stack(content,36);layout.padding=new RectOffset(0,0,0,20);
            foreach(RectTransform row in content)Height(row,(row.name=="AdvertisementDiagnostics"||row.name=="ApplicationUpdatesSection")?-1:row.rect.height);
            var ads=content.Find("AdvertisementDiagnostics") as RectTransform;
            if(ads!=null)
            {
                Stack(ads,36);
                foreach(RectTransform row in ads)
                {
                    if(row.GetComponent<TMP_Text>()!=null){var element=Height(row,-1);element.minHeight=170;}
                    else Height(row,row.rect.height);
                }
            }
            var size=content.GetComponent<ContentSizeFitter>()??content.gameObject.AddComponent<ContentSizeFitter>();size.horizontalFit=ContentSizeFitter.FitMode.Unconstrained;size.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);scroll.verticalNormalizedPosition=1;scroll.StopMovement();
        }
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable authoring project required.");
            var root=PrefabUtility.LoadPrefabContents(UIPrefabSetup.CanvasPath);
            try
            {
                var panel=root.transform.Find("SafeArea/DevelopmentTools").gameObject;var back=Back(panel).transform;
                var position=back.position;var scale=back.lossyScale;
                Configure(panel);Configure(panel);
                if(Vector3.Distance(position,back.position)>.001f||Vector3.Distance(scale,back.lossyScale)>.001f)throw new InvalidOperationException("Back moved or changed size.");
                PrefabUtility.SaveAsPrefabAsset(root,UIPrefabSetup.CanvasPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        static int stage,checks;static double deadline;static MobileUI ui;static ScrollRect view;static Vector3 backPosition;static Button backButton;
        static void Check(bool value,string message){if(!value)throw new Exception(message);checks++;}
        public static void VerifyBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable project required.");
            var root=Path.Combine(ProfilePaths.TestBase,"dev-scroll-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();FloodFill.ThreeD.Economy.EconomyService.Ensure();FloodFill.ThreeD.Tutorial.TutorialStartup.Store(new FloodFill.ThreeD.Tutorial.TutorialProfile{completed=true,migrated=true});
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorSceneManager.playModeStartScene=null;EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+90;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Development Tools scrolling test timed out.");if(!Application.isPlaying)return;EditorApplication.QueuePlayerLoopUpdate();
                if(stage==0)
                {
                    ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>();var game=UnityEngine.Object.FindAnyObjectByType<GameManager>();if(ui==null||!ui.IsBuilt||game==null||!game.IsReady)return;
                    ui.OpenDevelopmentTools();stage=1;return;
                }
                var panel=ui.transform.Find("SafeArea/DevelopmentTools").gameObject;
                if(stage==1)
                {
                    view=panel.GetComponentInChildren<ScrollRect>(true);backButton=Back(panel);backPosition=backButton.transform.position;
                    LayoutRebuilder.ForceRebuildLayoutImmediate(view.content);Canvas.ForceUpdateCanvases();stage=2;return;
                }
                Check(view.vertical&&!view.horizontal&&view.viewport.GetComponent<RectMask2D>()!=null,"Vertical scrolling is clipped by its viewport");
                Check(!backButton.transform.IsChildOf(view.content)&&!backButton.transform.IsChildOf(view.viewport)&&backButton.GetComponentInParent<ScrollRect>()==null,"Back is outside the content and scroll event hierarchy");
                Check(view.content.rect.height*view.content.localScale.y>view.viewport.rect.height,"Content is tall enough to scroll");
                view.verticalNormalizedPosition=1;Canvas.ForceUpdateCanvases();float top=view.content.anchoredPosition.y;
                view.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();Check(view.content.anchoredPosition.y>top+1,"Bottom content can be reached");
                Check(Vector3.Distance(backButton.transform.position,backPosition)<.001f&&backButton.interactable,"Back remains fixed and clickable while scrolling");
                var target=view.content.GetComponentsInChildren<Button>(true).Last().transform as RectTransform;var corners=new Vector3[4];target.GetWorldCorners(corners);
                Check(corners.All(p=>view.viewport.rect.Contains(view.viewport.InverseTransformPoint(p))),"Last Development Tools button is visible at the bottom: viewport="+view.viewport.rect+" corners="+string.Join(",",corners.Select(p=>view.viewport.InverseTransformPoint(p).ToString()))+" content="+view.content.rect+" position="+view.content.anchoredPosition);
                view.verticalNormalizedPosition=1;Canvas.ForceUpdateCanvases();var pointer=new PointerEventData(EventSystem.current){scrollDelta=new Vector2(0,-3)};view.OnScroll(pointer);Check(view.content.anchoredPosition.y>top,"Mouse wheel scrolls the tools");
                view.verticalNormalizedPosition=1;Canvas.ForceUpdateCanvases();var point=RectTransformUtility.WorldToScreenPoint(null,view.viewport.TransformPoint(view.viewport.rect.center));pointer=new PointerEventData(EventSystem.current){position=point,button=PointerEventData.InputButton.Left};view.OnBeginDrag(pointer);pointer.position=point+new Vector2(0,100);view.OnDrag(pointer);view.OnEndDrag(pointer);Check(view.content.anchoredPosition.y>top,"Touch-style drag scrolls the tools");
                var status=view.content.GetComponentsInChildren<TMP_Text>(true).First(t=>t.name=="AdvertisementStatus");string original=status.text;float height=view.content.rect.height;status.text=string.Join("\n",Enumerable.Repeat("Diagnostic line",40));LayoutRebuilder.ForceRebuildLayoutImmediate(view.content);Canvas.ForceUpdateCanvases();Check(view.content.rect.height>height,"Content expands for longer live diagnostics");status.text=original;
                Check(Vector3.Distance(backButton.transform.position,backPosition)<.001f,"Dragging and dynamic text do not move Back");
                backButton.onClick.Invoke();Check(!panel.activeSelf,"Back keeps its existing close action");
                File.WriteAllText("/tmp/DevelopmentToolsScrollVerification.txt","PASS: "+checks+" checks; viewport, content overflow, bottom reachability, wheel, drag, dynamic text, fixed Back and close action.");EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
            }
            catch(Exception error){Debug.LogException(error);File.WriteAllText("/tmp/DevelopmentToolsScrollVerification.txt","FAIL: "+error);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}
