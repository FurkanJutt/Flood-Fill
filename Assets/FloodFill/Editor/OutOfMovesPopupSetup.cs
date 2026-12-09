using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace FloodFill.EditorTools
{
    public static class OutOfMovesPopupSetup
    {
        const string Folder="Assets/FloodFill/Prefabs/UI/";
        static Sprite[] glossy,complete,levels;
        static UISkin skin;static TMP_FontAsset font;
        static readonly Color Muted=new Color(.67f,.8f,.96f),Cyan=new Color(.48f,.8f,1),Gold=new Color(1,.85f,.26f);
        static Sprite C(int i)=>complete.Single(s=>s.name=="level_complete_sprite_sheet_"+i);
        static Sprite L(int i)=>levels.Single(s=>s.name=="levels_sprite_sheet_"+i);
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable authoring project required");
            glossy=AssetDatabase.LoadAllAssetsAtPath("Assets/Images/Spritesheets/Glossy Blue UI Assets Sheet.png").OfType<Sprite>().OrderBy(s=>s.name).ToArray();if(glossy.Length!=3)throw new Exception("Expected the supplied hourglass, blue glow and laurel sprites");
            complete=AssetDatabase.LoadAllAssetsAtPath("Assets/Images/Spritesheets/level_complete_sprite_sheet.png").OfType<Sprite>().ToArray();levels=AssetDatabase.LoadAllAssetsAtPath("Assets/Images/Spritesheets/levels_sprite_sheet.png").OfType<Sprite>().ToArray();skin=Resources.Load<UISkin>("FloodUISkin");
            var victory=PrefabUtility.LoadPrefabContents(Folder+"VictoryPopup.prefab");font=victory.GetComponentsInChildren<TMP_Text>(true).First().font;var root=PrefabUtility.LoadPrefabContents(Folder+"GameResults.prefab");
            try
            {
                foreach(Transform child in root.transform.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
                foreach(var script in root.GetComponents<MonoBehaviour>())if(!(script is Image))Object.DestroyImmediate(script);
                var rect=(RectTransform)root.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;rect.localScale=Vector3.one;
                var shade=root.GetComponent<Image>();shade.sprite=null;shade.color=new Color(0,.005f,.02f,.88f);shade.raycastTarget=true;
                var view=root.AddComponent<OutOfMovesPopup>();var motion=root.AddComponent<PromptMotion>();
                var content=Rect("Content",rect,0,0,1080,1460);content.gameObject.AddComponent<UIFit>();
                var card=Image("PopupCard",content,C(3),0,0,920,1255,true,2.5f).rectTransform;motion.card=card;
                view.heroGlow=Image("BlueGlow",card,glossy[1],0,350,600,600);view.heroGlow.color=new Color(1,1,1,.36f);
                Image("LeftLaurel",card,glossy[2],-270,392,215,230);
                Image("RightLaurel",card,glossy[2],270,392,215,230).rectTransform.localScale=new Vector3(-1,1,1);
                Image("Hourglass",card,glossy[0],0,410,245,245);
                var banner=Image("Banner",card,C(13),0,230,820,157).rectTransform;
                view.title=Text("Title",banner,"OUT OF MOVES",54,0,8,735,90,Color.white);
                view.level=Text("Level",card,"LEVEL 29",38,0,118,300,62,Color.white);
                Image("LeftRule",card,skin.Find("SettingsFill"),-235,118,155,4,true,1).color=Cyan;
                var right=Image("RightRule",card,skin.Find("SettingsFill"),235,118,155,4,true,1);right.color=Cyan;right.rectTransform.localScale=new Vector3(-1,1,1);
                var stats=Image("Statistics",card,C(3),0,-85,830,280,true,3).rectTransform;
                foreach(var x in new[]{-135,135})Image("Divider"+x,stats,C(9),x,40,3,135,true,1).color=new Color(.3f,.45f,.68f,.8f);
                Text("MovesHeading",stats,"MOVES",29,-270,90,240,48,Muted);Text("ScoreHeading",stats,"FINAL SCORE",29,0,90,260,48,Muted);Text("CaptureHeading",stats,"CAPTURED",29,270,90,245,48,Muted);
                view.moves=Text("Moves",stats,"21 / 21",44,-270,28,260,66,Color.white);view.score=Text("Score",stats,"300",44,0,28,250,66,Gold);
                view.captured=Text("Captured",stats,"44 / 152",39,270,41,260,58,Color.white);view.capturedPercentage=Text("CapturedPercentage",stats,"28.95%",30,270,-2,240,48,Cyan);
                var trackImage=Image("CaptureTrack",stats,L(4),0,-75,734,52);trackImage.preserveAspect=false;var track=trackImage.rectTransform;
                view.captureFill=Image("CaptureFill",track,L(5),0,0,720,80);view.captureFill.type=UnityEngine.UI.Image.Type.Filled;view.captureFill.fillMethod=UnityEngine.UI.Image.FillMethod.Horizontal;view.captureFill.fillOrigin=0;view.captureFill.preserveAspect=false;
                var state=view.captureFill.gameObject.AddComponent<UIState>();state.uiType=UIState.UIType.Slider;state.sliderOverridePixelsPerUnit=true;state.sliderPixelsPerUnitMultiplier=3;state.Apply(false);
                var sourceButtons=victory.GetComponentsInChildren<Button>(true);
                var again=CloneButton(sourceButtons.Single(b=>b.name=="Replay"),card,"PlayAgain",UIAction.Result,skin.Find("Primary"),0,-355,800,145,"PLAY AGAIN",46);
                view.primaryLabel=again.GetComponentsInChildren<TMP_Text>(true).Single(t=>t.name=="Label");
                var home=CloneButton(sourceButtons.Single(b=>b.name=="Home"),card,"Home",UIAction.ReturnToMenu,skin.Find("Secondary"),-205,-510,380,110,"HOME",37);
                var select=CloneButton(sourceButtons.Single(b=>b.name=="Levels"),card,"Levels",UIAction.Levels,skin.Find("Secondary"),205,-510,380,110,"LEVELS",37);
                motion.buttonElements=new[]{again.transform,home.transform,select.transform};motion.buttonPopDuration=.16f;motion.buttonStagger=.035f;
                view.SetValues(29,21,21,300,44,152);root.SetActive(false);PrefabUtility.SaveAsPrefabAsset(root,Folder+"GameResults.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);PrefabUtility.UnloadPrefabContents(victory);}
            var canvas=PrefabUtility.LoadPrefabContents(Folder+"FloodFillCanvas.prefab");
            try
            {
                var ui=new SerializedObject(canvas.GetComponent<MobileUI>());var view=canvas.GetComponentInChildren<OutOfMovesPopup>(true);if(view==null)throw new Exception("Existing GameResults nested prefab did not resolve");
                ui.FindProperty("resultTitle").objectReferenceValue=view.title;ui.FindProperty("resultDetails").objectReferenceValue=view.captured;ui.FindProperty("resultActionLabel").objectReferenceValue=view.primaryLabel;ui.FindProperty("victoryCrown").objectReferenceValue=null;ui.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(canvas,Folder+"FloodFillCanvas.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(canvas);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h)
        {var go=new GameObject(name,typeof(RectTransform));go.layer=5;var r=(RectTransform)go.transform;r.SetParent(parent,false);r.anchorMin=r.anchorMax=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);return r;}
        static UnityEngine.UI.Image Image(string name,Transform parent,Sprite sprite,float x,float y,float w,float h,bool sliced=false,float ppu=1)
        {var r=Rect(name,parent,x,y,w,h);var image=r.gameObject.AddComponent<UnityEngine.UI.Image>();image.sprite=sprite;image.raycastTarget=false;image.preserveAspect=!sliced;image.type=sliced?UnityEngine.UI.Image.Type.Sliced:UnityEngine.UI.Image.Type.Simple;image.pixelsPerUnitMultiplier=ppu;return image;}
        static TMP_Text Text(string name,Transform parent,string value,float size,float x,float y,float w,float h,Color color)
        {var r=Rect(name,parent,x,y,w,h);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.text=value;t.fontStyle=FontStyles.Bold;t.fontSize=size;t.color=color;t.alignment=TextAlignmentOptions.Center;t.textWrappingMode=TextWrappingModes.NoWrap;t.raycastTarget=false;return t;}
        static Button CloneButton(Button source,Transform parent,string name,UIAction action,Sprite sprite,float x,float y,float w,float h,string label,float fontSize)
        {
            var button=Object.Instantiate(source,parent,false);button.name=name;var rect=(RectTransform)button.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.anchoredPosition=new Vector2(x,y);rect.sizeDelta=new Vector2(w,h);
            var image=(UnityEngine.UI.Image)button.targetGraphic;image.sprite=sprite;image.type=UnityEngine.UI.Image.Type.Sliced;image.pixelsPerUnitMultiplier=6;image.color=Color.white;
            var content=(RectTransform)button.transform.Find("ButtonContent");content.anchorMin=Vector2.zero;content.anchorMax=Vector2.one;content.offsetMin=content.offsetMax=Vector2.zero;
            var text=button.GetComponentsInChildren<TMP_Text>(true).Single(t=>t.name=="Label");text.text=label;text.fontSize=fontSize;text.rectTransform.sizeDelta=new Vector2(text.GetPreferredValues(label).x+8,h);
            var binding=button.GetComponent<UIActionBinding>();binding.action=action;binding.audioLabel=label;button.onClick=new Button.ButtonClickedEvent();UnityEventTools.AddPersistentListener(button.onClick,binding.Invoke);return button;
        }
        public static void RefineAndRenderBatch()
        {
            var root=PrefabUtility.LoadPrefabContents(Folder+"GameResults.prefab");
            try
            {
                var view=root.GetComponent<OutOfMovesPopup>();view.heroGlow.color=new Color(1,1,1,.36f);view.captureFill.rectTransform.sizeDelta=new Vector2(720,80);
                var images=root.GetComponentsInChildren<UnityEngine.UI.Image>(true);images.Single(i=>i.name=="CaptureTrack").preserveAspect=false;
                var square=AssetDatabase.LoadAllAssetsAtPath("Assets/Images/Spritesheets/level_complete_sprite_sheet.png").OfType<Sprite>().Single(s=>s.name=="level_complete_sprite_sheet_9");
                foreach(var divider in images.Where(i=>i.name.StartsWith("Divider")))divider.sprite=square;
                PrefabUtility.SaveAsPrefabAsset(root,Folder+"GameResults.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            RenderBatch();
        }
        public static void RenderBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable rendering project required");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var target=new RenderTexture(1062,1481,24);var cam=new GameObject("Preview Camera").AddComponent<Camera>();cam.transform.position=new Vector3(0,0,-10);cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.001f,.003f,.012f);cam.orthographic=true;cam.targetTexture=target;
            var canvas=new GameObject("Preview Canvas",typeof(Canvas),typeof(CanvasScaler)).GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=cam;canvas.planeDistance=1;
            var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"GameResults.prefab"),canvas.transform);root.SetActive(true);root.GetComponent<OutOfMovesPopup>().SetValues(29,21,21,300,44,152);
            Canvas.ForceUpdateCanvases();foreach(var fit in root.GetComponentsInChildren<UIFit>(true))fit.SendMessage("LateUpdate");Canvas.ForceUpdateCanvases();cam.Render();RenderTexture.active=target;
            var image=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();File.WriteAllBytes("/tmp/OutOfMovesPreview.png",image.EncodeToPNG());RenderTexture.active=null;cam.targetTexture=null;Object.DestroyImmediate(image);Object.DestroyImmediate(target);EditorApplication.Exit(0);
        }
    }
}
