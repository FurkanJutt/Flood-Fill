using System;
using System.Linq;
using FloodFill.ThreeD;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

namespace FloodFill.EditorTools
{
    // Explicit prefab authoring only. Runtime selection continues to use the saved controls.
    public static class FloodCustomModeSetup3D
    {
        const string Path="Assets/FloodFill/Prefabs/UI/GameSetup.prefab";
        static Sprite[] sprites;
        static Sprite S(int index)=>sprites.Single(s=>s.name=="custom_mode_sprite_sheet_"+index);
        static void Place(Component c,float x,float y,float w,float h)
        {
            var r=(RectTransform)c.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);r.localScale=Vector3.one;
        }
        static Image Art(string name,Transform parent,int sprite,float x,float y,float w,float h)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));go.layer=5;go.transform.SetParent(parent,false);
            var image=go.GetComponent<Image>();image.sprite=S(sprite);image.raycastTarget=false;Place(image,x,y,w,h);return image;
        }
        static TMP_Text Text(string name,Transform parent,string value,float x,float y,float w,float h,float size,TMP_FontAsset font)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI));go.layer=5;go.transform.SetParent(parent,false);
            var text=go.GetComponent<TMP_Text>();text.font=font;text.text=value;text.fontSize=size;text.fontStyle=FontStyles.Bold;text.alignment=TextAlignmentOptions.Center;text.raycastTarget=false;Place(text,x,y,w,h);return text;
        }
        static void DisableLayouts(Transform parent)
        {
            foreach(var layout in parent.GetComponentsInChildren<LayoutGroup>(true))layout.enabled=false;
            foreach(var fitter in parent.GetComponentsInChildren<ContentSizeFitter>(true))fitter.enabled=false;
        }
        static void State(Button b,int normal,int selected,float w,float h,float sw,float sh)
        {
            var state=b.GetComponent<FloodFillUIState3D>()??b.gameObject.AddComponent<FloodFillUIState3D>();
            state.normalSprite=S(normal);state.selectedSprite=S(selected);state.disabledSprite=S(normal);state.normalColor=state.selectedColor=state.disabledColor=Color.white;
            state.normalOverrideSize=state.selectedOverrideSize=true;state.normalSize=new Vector2(w,h);state.selectedSize=new Vector2(sw,sh);
            state.normalOverridePixelsPerUnit=state.selectedOverridePixelsPerUnit=false;b.image.overrideSprite=null;b.image.type=Image.Type.Simple;b.transition=Selectable.Transition.None;state.Apply(false);
        }
        static void Slice(Button b,float pixels)
        {var state=b.GetComponent<FloodFillUIState3D>();state.normalOverridePixelsPerUnit=state.selectedOverridePixelsPerUnit=true;state.normalPixelsPerUnitMultiplier=state.selectedPixelsPerUnitMultiplier=pixels;b.image.type=Image.Type.Sliced;state.Apply(false);}
        static void Label(Button b,string text,float x,float y,float w,float h,float size)
        {
            DisableLayouts(b.transform);var label=b.GetComponentInChildren<TMP_Text>(true);label.transform.SetParent(b.transform,false);
            label.text=text;label.fontSize=size;label.enableAutoSizing=false;label.color=Color.white;label.fontStyle=FontStyles.Bold;label.alignment=TextAlignmentOptions.Center;Place(label,x,y,w,h);
            foreach(var icon in b.GetComponentsInChildren<Image>(true))if(icon!=b.image&&icon.name=="Icon")icon.gameObject.SetActive(false);
            var content=b.transform.Find("ButtonContent");if(content!=null)content.gameObject.SetActive(false);
        }
        static void Section(TMP_Text label,string name,int icon,float headerY,float centerY,float height)
        {
            label.name=name+"Heading";label.text=name;label.fontSize=32;label.color=Color.white;label.fontStyle=FontStyles.Bold;label.alignment=TextAlignmentOptions.Center;Place(label,20,headerY,320,66);
            var panel=Art(name+"Frame",label.transform,0,-20,centerY-headerY,980,height);panel.transform.SetAsFirstSibling();
            var plate=Art("HeadingPlate",label.transform,1,-20,0,400,72);plate.transform.SetSiblingIndex(1);panel.type=Image.Type.Sliced;panel.pixelsPerUnitMultiplier=3;plate.type=Image.Type.Sliced;plate.pixelsPerUnitMultiplier=2.5f;
            Art("HeadingIcon",label.transform,icon,-140,0,38,38);
            label.enabled=false;Text("HeadingText",label.transform,name,15,0,290,60,32,label.font);
        }
        public static void Apply()
        {
            sprites=AssetDatabase.LoadAllAssetsAtPath("Assets/Images/Spritesheets/custom_mode_sprite_sheet.png").OfType<Sprite>().ToArray();
            var root=PrefabUtility.LoadPrefabContents(Path);
            try
            {
                var content=root.transform.Find("Content");if(content.Find("CustomSubtitle")!=null)return;
                Place(content.GetComponent<RectTransform>(),0,0,1080,2160);
                var labels=content.GetComponentsInChildren<TMP_Text>(true);
                Func<string,TMP_Text> find=value=>labels.First(t=>t.text==value);
                var title=find("GAME SETUP");title.text="CUSTOM MODE";title.fontSize=58;title.fontStyle=FontStyles.Bold;title.color=Color.white;Place(title,65,770,610,90);
                Art("TitleCube",content,11,-245,770,62,62);Art("TitleLineLeft",content,9,-365,770,80,5);Art("TitleLineRight",content,9,365,770,80,5);
                Text("CustomSubtitle",content,"SET UP YOUR OWN GAME",0,700,800,58,32,title.font).color=new Color(.7f,.77f,.86f);
                Section(find("GAME MODE"),"GAME MODE",12,550,415,260);
                Section(find("BOARD SIZE"),"BOARD SIZE",18,200,95,210);
                Section(find("DIFFICULTY"),"DIFFICULTY",20,-100,-210,220);
                var actions=content.GetComponentsInChildren<FloodFillUIAction3D>(true);
                foreach(var action in actions.Where(a=>a.action==FloodFillUIAction.Mode))
                {
                    var b=action.GetComponent<Button>();int column=action.index==0?1:action.index==1?0:2;Place(b,(column-1)*315,400,290,138);State(b,3,2,290,138,348,196);
                    Label(b,action.index==0?"RANDOM SHAPE":action.index==1?"FULL GRID":"ITEM",0,-40,280,45,25);
                    Art("ModeIcon",b.transform,action.index==0?17:action.index==1?13:11,0,20,62,62);
                }
                int[] sizes={6,8,10,12,15,18,20,4};
                foreach(var action in actions.Where(a=>a.action==FloodFillUIAction.Size))
                {
                    var b=action.GetComponent<Button>();int column=action.index==7?0:action.index+1;Place(b,-405+column*116,85,100,82);State(b,4,5,100,82,138,116);Label(b,sizes[action.index].ToString(),0,0,90,70,32);
                    var lockState=b.GetComponent<FloodContentLockState3D>();if(lockState!=null&&lockState.lockIcon!=null){Place(lockState.lockIcon.GetComponent<RectTransform>(),33,-24,18,25);}
                }
                foreach(var action in actions.Where(a=>a.action==FloodFillUIAction.Difficulty))
                {
                    var b=action.GetComponent<Button>();Place(b,-354+action.index*236,-225,216,86);State(b,7,6,216,86,282,145);Label(b,new[]{"EASY","MEDIUM","HARD","EXPERT"}[action.index],0,0,210,75,27);
                    var locked=b.GetComponent<FloodContentLockState3D>();if(locked!=null&&locked.lockIcon!=null){Place(locked.lockIcon.GetComponent<RectTransform>(),84,0,24,33);}
                }
                var start=actions.Single(a=>a.action==FloodFillUIAction.StartGame).GetComponent<Button>();Place(start,0,-555,800,190);State(start,6,6,800,190,800,190);Label(start,"START GAME",40,0,570,100,46);var skin=Resources.Load<FloodUISkin>("FloodUISkin");Slice(start,2.7f);var play=Art("StartIcon",start.transform,10,-190,0,48,48);play.sprite=skin.Find("Play");
                var back=actions.Single(a=>a.action==FloodFillUIAction.Menu).GetComponent<Button>();Place(back,0,-735,540,94);State(back,7,7,540,94,540,94);Label(back,"BACK",25,0,350,80,34);Slice(back,2);var arrow=Art("BackIcon",back.transform,10,-55,0,36,36);arrow.sprite=skin.Find("Back");
                var home=UnityEngine.Object.Instantiate(back.gameObject,content);home.name="CustomHomeButton";var homeButton=home.GetComponent<Button>();Place(homeButton,-430,935,120,90);State(homeButton,8,8,120,90,120,90);foreach(var t in home.GetComponentsInChildren<TMP_Text>(true))t.gameObject.SetActive(false);foreach(var i in home.GetComponentsInChildren<Image>(true))if(i!=homeButton.image)i.gameObject.SetActive(false);Art("HomeIcon",home.transform,10,0,0,49,49);
                Slice(homeButton,2.5f);var homeAction=home.GetComponent<FloodFillUIAction3D>();homeAction.action=FloodFillUIAction.Menu;homeAction.audioLabel="HOME";homeButton.onClick=new Button.ButtonClickedEvent();UnityEventTools.AddPersistentListener(homeButton.onClick,homeAction.Invoke);
                var soon=labels.FirstOrDefault(t=>t.text=="COMING SOON");if(soon!=null)Place(soon,0,20,850,110);
                PrefabUtility.SaveAsPrefabAsset(root,Path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        public static void ApplyBatch(){Apply();EditorApplication.Exit(0);}
        public static void VerifyBatch()
        {
            var root=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FloodFill/Prefabs/UI/FloodFillCanvas.prefab"));root.SetActive(true);
            try
            {
                var ui=root.GetComponent<FloodFillMobileUI3D>();var serialized=new SerializedObject(ui);var setup=(GameObject)serialized.FindProperty("setup").objectReferenceValue;
                foreach(var screen in ui.EditorScreens)screen.SetActive(screen==setup);
                setup.SetActive(true);var content=setup.transform.Find("Content");
                System.IO.File.WriteAllText("/tmp/FloodCustomHierarchy.txt",string.Join("\n",content.Cast<Transform>().Select(t=>t.name+" "+((RectTransform)t).anchoredPosition+" "+((RectTransform)t).sizeDelta)));
                var actions=setup.GetComponentsInChildren<FloodFillUIAction3D>(true);
                if(actions.Count(a=>a.action==FloodFillUIAction.Mode)!=3||actions.Count(a=>a.action==FloodFillUIAction.Size)!=8||actions.Count(a=>a.action==FloodFillUIAction.Difficulty)!=4)throw new Exception("Custom controls were lost");
                foreach(var a in actions.Where(a=>a.action==FloodFillUIAction.Mode||a.action==FloodFillUIAction.Size||a.action==FloodFillUIAction.Difficulty))
                {if(a.GetComponent<Button>().onClick.GetPersistentTarget(0)!=a)throw new Exception("Button lost persistent action: "+a.name);a.GetComponent<FloodFillUIState3D>().Apply(a.action==FloodFillUIAction.Mode?a.index==1:a.action==FloodFillUIAction.Size?a.index==4:a.index==0);}
                foreach(var locked in setup.GetComponentsInChildren<FloodContentLockState3D>(true))locked.SetLocked(locked.GetComponent<FloodFillUIAction3D>()?.action==FloodFillUIAction.Difficulty&&locked.GetComponent<FloodFillUIAction3D>().index>1);
                var canvas=root.GetComponent<Canvas>();var cameraGO=new GameObject("PreviewCamera",typeof(Camera));var camera=cameraGO.GetComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.002f,.009f,.025f);camera.transform.position=new Vector3(0,0,-10);
                var target=new RenderTexture(540,1080,24);camera.targetTexture=target;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
                Canvas.ForceUpdateCanvases();foreach(var fit in root.GetComponentsInChildren<FloodFillUIFit3D>())fit.SendMessage("LateUpdate");Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=target;
                var picture=new Texture2D(540,1080,TextureFormat.RGB24,false);picture.ReadPixels(new Rect(0,0,540,1080),0,0);picture.Apply();System.IO.File.WriteAllBytes("/tmp/FloodCustomMode.png",picture.EncodeToPNG());RenderTexture.active=null;camera.targetTexture=null;target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(picture);UnityEngine.Object.DestroyImmediate(cameraGO);
                System.IO.File.WriteAllText("/tmp/FloodCustomVerification.txt","PASS: all 15 selection controls retain persistent actions; source prefab rendered in main canvas.");
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
            EditorApplication.Exit(0);
        }
    }
}
