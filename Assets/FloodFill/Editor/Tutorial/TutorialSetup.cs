using System;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Tutorial;
using FloodFill.ThreeD.Goals;
using FloodFill.ThreeD.Solver;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class TutorialSetup
    {
        const string Folder="Assets/FloodFill/Prefabs/UI/";
        const string ConfigPath="Assets/FloodFill/Resources/FloodTutorial.asset";
        public static void ApplyBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use a disposable project for batch authoring.");
            Install();EditorApplication.Exit(0);
        }
        static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=5;go.transform.SetParent(parent,false);
            var r=(RectTransform)go.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);return r;
        }
        static Image Image(string name,Transform parent,Sprite sprite,float x,float y,float w,float h,bool hit=false)
        {
            var r=Rect(name,parent,x,y,w,h);var image=r.gameObject.AddComponent<Image>();image.sprite=sprite;image.type=UnityEngine.UI.Image.Type.Sliced;image.raycastTarget=hit;return image;
        }
        static TMP_Text Text(string name,Transform parent,string value,TMP_FontAsset font,float x,float y,float w,float h,int size)
        {
            var r=Rect(name,parent,x,y,w,h);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.text=value;t.fontSize=size;t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;t.textWrappingMode=TextWrappingModes.Normal;return t;
        }
        static Button Button(string name,Transform parent,string label,Sprite sprite,TMP_FontAsset font,float x,float y,float w,float h)
        {
            var image=Image(name,parent,sprite,x,y,w,h,true);var b=image.gameObject.AddComponent<Button>();b.targetGraphic=image;
            Text("Label",b.transform,label,font,0,0,w-15,h,28);return b;
        }
        public static void Install()
        {
            var config=AssetDatabase.LoadAssetAtPath<TutorialConfiguration>(ConfigPath);
            if(config==null)
            {
                config=ScriptableObject.CreateInstance<TutorialConfiguration>();config.lessons=new TutorialLesson[6];
                string[] titles={"The basics","Color Swap","Smart Hint","Color Blast","Undo","Auto Solver"};
                string[] intro={"Make the entire connected board one color.","Color Swap changes a single cube. Let's use one FREE tutorial demonstration to connect two green groups.","Smart Hint recommends a useful next move. Your tutorial demonstration is FREE and you play the move yourself.","Color Blast changes a cube and its occupied face-neighbors to your color. The hollow shell can have fewer than seven targets. Try one FREE demonstration.","Undo reverses your last eligible board action and returns its move. We will make a safe move and undo it for FREE.","Auto Solver can finish a board automatically when a validated solution fits your remaining moves. It is optional: you can complete this lesson yourself."};
                var palette=new[]{new Color(.25f,.78f,.38f),new Color(.62f,.32f,.86f),new Color(.98f,.82f,.2f),new Color(1,.52f,.16f),new Color(.2f,.48f,.95f),new Color(.3f,.82f,.8f)};
                for(int n=0;n<6;n++)
                {
                    var l=new TutorialLesson{level=n+1,title=titles[n],introduction=intro[n],colors=new int[64],target=n==1||n==3?61:60,color=n==1||n==3?0:1,witnessRegions=Array.Empty<int>(),witnessColors=Array.Empty<int>()};
                    for(int i=0;i<64;i++){int x=i%4,y=i/4%4,z=i/16;l.colors[i]=(x==1||x==2)&&(y==1||y==2)&&(z==1||z==2)?-1:n==1&&x==2?0:x;}
                    config.lessons[n]=l;
                    // Build a temporary snapshot to calculate, then persist the validated witness in the asset.
                    var voxels=Enumerable.Range(0,64).Where(i=>l.colors[i]>=0).ToArray();var bytes=voxels.Select(i=>(byte)l.colors[i]).ToArray();
                    var snapshot=new BoardSnapshot(4,4,4,6,voxels,bytes,Array.IndexOf(voxels,60));
                    if(!RegionGraph.TryBuild(snapshot,out var graph))throw new Exception("Invalid teaching board.");
                    var solution=MoveSolver.Solve(graph,new MoveSolverSettings(),false);
                    if(!solution.SolutionValidated||solution.BestMoveCount<2)throw new Exception("Teaching solution not validated.");
                    l.witnessRegions=solution.BestRegionSequence;l.witnessColors=solution.BestColorSequence;
                    int budget=solution.BudgetProfile.GetMoves(Difficulty.Easy);
                    l.goals=new[]{new SecondaryGoalDefinition{id="tutorial.v1."+(n+1)+".moves",type=SecondaryGoalType.MoveSaver,target=budget},new SecondaryGoalDefinition{id="tutorial.v1."+(n+1)+".color",type=SecondaryGoalType.FinalColor,color=l.witnessColors.Last()},new SecondaryGoalDefinition{id="tutorial.v1."+(n+1)+".paint",type=SecondaryGoalType.LimitedColorUsage,color=5,target=3}};
                    config.Definition(n+1,palette);
                }
                AssetDatabase.CreateAsset(config,ConfigPath);
            }
            var canvas=PrefabUtility.LoadPrefabContents(Folder+"FloodFillCanvas.prefab");
            try
            {
                var mobile=canvas.GetComponent<MobileUI>();var so=new SerializedObject(mobile);var safe=(Transform)so.FindProperty("safeRoot").objectReferenceValue;
                if(canvas.GetComponentInChildren<TutorialManager>(true)==null)
                {
                    var skin=Resources.Load<UISkin>("FloodUISkin");var font=canvas.GetComponentInChildren<TMP_Text>(true).font;
                    var root=Rect("TutorialGuidance",safe,0,0,0,0);root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.offsetMin=root.offsetMax=Vector2.zero;
                    var controller=root.gameObject.AddComponent<TutorialManager>();controller.configuration=config;
                    var view=root.gameObject.AddComponent<TutorialPresenter>();controller.presenter=view;
                    var overlay=root.gameObject.AddComponent<Canvas>();overlay.overrideSorting=true;overlay.sortingOrder=1500;root.gameObject.AddComponent<GraphicRaycaster>();
                    // Use existing sprites only. No generated texture, material, mesh or custom Graphic.
                    var content=Rect("Content",root,0,0,1080,1840);content.gameObject.AddComponent<UIFit>();
                    var panel=Image("InstructionPanel",content,skin.Find("Secondary"),0,560,940,270,true);view.panel=panel.gameObject;view.group=panel.gameObject.AddComponent<CanvasGroup>();
                    view.instruction=Text("Instruction",panel.transform,"",font,0,25,870,165,30);view.instruction.color=new Color(.8f,.94f,1);
                    view.acknowledge=Button("Acknowledge",panel.transform,"CONTINUE",skin.Find("Primary"),font,235,-90,380,60);
                    view.exit=Button("ExitPractice",panel.transform,"BACK",skin.Find("Secondary"),font,-270,-90,240,60);
                    var hand=Image("TouchHand",content,AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Images/Icons/touch_hand_icon_512.png"),0,0,86,86);hand.type=UnityEngine.UI.Image.Type.Simple;hand.preserveAspect=true;view.hand=hand.rectTransform;hand.gameObject.SetActive(false);
                    panel.gameObject.SetActive(false);
                    var asset=PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"TutorialGuidance.prefab");UnityEngine.Object.DestroyImmediate(root.gameObject);
                    PrefabUtility.InstantiatePrefab(asset,safe);
                }
                foreach(var binding in canvas.GetComponentsInChildren<UIActionBinding>(true))
                    if(binding.action==UIAction.Home||binding.action==UIAction.Menu||binding.action==UIAction.Levels||binding.action==UIAction.ReturnToMenu)
                        if(binding.GetComponent<TutorialNavigationGate>()==null)binding.gameObject.AddComponent<TutorialNavigationGate>();
                PrefabUtility.SaveAsPrefabAsset(canvas,Folder+"FloodFillCanvas.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(canvas);}
            // Author lesson links in the existing How to Play prefab, preserving its screen controller.
            var help=PrefabUtility.LoadPrefabContents(Folder+"HowToPlay.prefab");
            try
            {
                foreach(var t in help.GetComponentsInChildren<TMP_Text>(true))
                    if(t.text.Contains("Select one")||t.text.Contains("Recolor any connected"))
                    {t.text="Recolor any connected same-color region. Merge neighboring regions and make the whole board one color before moves run out.\n\nReplay a guided lesson below. Practice preserves your Continue game and awards no rewards.";t.rectTransform.anchoredPosition=new Vector2(0,300);t.rectTransform.sizeDelta=new Vector2(760,300);}
                if(help.GetComponentInChildren<TutorialLessonLinks>(true)==null)
                {
                    var content=help.GetComponentsInChildren<UIFit>(true).FirstOrDefault()?.transform??help.transform;
                    foreach(var t in help.GetComponentsInChildren<TMP_Text>(true))if(t.text.Contains("Select one"))t.text="Recolor any connected same-color region. Merge neighboring regions and make the whole board one color before moves run out.\n\nReplay a guided lesson below. Practice preserves your Continue game and awards no rewards.";
                    var links=Rect("TutorialLessons",content,0,-150,820,500).gameObject.AddComponent<TutorialLessonLinks>();links.buttons=new Button[6];
                    var font=help.GetComponentInChildren<TMP_Text>(true).font;var skin=Resources.Load<UISkin>("FloodUISkin");
                    for(int i=0;i<6;i++)links.buttons[i]=Button("Lesson"+(i+1),links.transform,(i+1)+". "+config.lessons[i].title,skin.Find("Secondary"),font,0,210-i*78,760,65);
                }
                PrefabUtility.SaveAsPrefabAsset(help,Folder+"HowToPlay.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(help);}
            AssetDatabase.SaveAssets();
        }
    }
}
