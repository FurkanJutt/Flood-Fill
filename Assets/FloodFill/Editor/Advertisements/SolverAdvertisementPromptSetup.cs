using System;
using System.Linq;
using FloodFill.ThreeD;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class SolverAdvertisementPromptSetup
    {
        const string Folder="Assets/FloodFill/Prefabs/UI/";
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable authoring project required.");
            const string path=Folder+"SolverAdvertisementConfirmation.prefab";
            var root=PrefabUtility.LoadPrefabContents(Folder+"AutoSolverConfirmation.prefab");
            try
            {
                root.name="SolverAdvertisementConfirmation";
                var card=(RectTransform)root.transform.Find("Content/Card");
                if(card==null)card=root.GetComponentsInChildren<RectTransform>(true).First(t=>t.name=="Card");
                card.sizeDelta=new Vector2(710,520);
                var texts=root.GetComponentsInChildren<TMP_Text>(true);
                var title=texts.First(t=>t.name=="Title");title.text="GET A SOLVER";Place(title.rectTransform,0,180,650,60);
                var message=texts.First(t=>t.name=="Message");message.text="Watch 2 ads to receive a Solver";Place(message.rectTransform,0,90,620,90);
                var sprites=AssetDatabase.LoadAllAssetsAtPath("Assets/Images/Spritesheets/gameplay_sprite_sheet.png").OfType<Sprite>().ToArray();
                var background=Image("AdsProgress",card,sprites.Single(s=>s.name=="gameplay_sprite_sheet_4"));Place(background.rectTransform,0,0,560,32);background.type=UnityEngine.UI.Image.Type.Sliced;
                var fill=Image("Fill",background.transform,sprites.Single(s=>s.name=="gameplay_sprite_sheet_5"));Place(fill.rectTransform,0,0,560,32);fill.type=UnityEngine.UI.Image.Type.Filled;fill.fillMethod=UnityEngine.UI.Image.FillMethod.Horizontal;fill.fillOrigin=0;fill.fillAmount=0;
                var status=UnityEngine.Object.Instantiate(message,card,false);status.name="AdsWatched";status.text="0 / 2 ads watched";status.fontSize=26;Place(status.rectTransform,0,-55,620,50);
                foreach(var binding in root.GetComponentsInChildren<UIActionBinding>(true))
                {
                    bool confirm=binding.action==UIAction.ConfirmAutoSolver;
                    binding.action=confirm?UIAction.ConfirmSolverAdvertisement:UIAction.CancelSolverAdvertisement;
                    binding.audioLabel=confirm?"CONFIRM":"BACK";binding.GetComponentInChildren<TMP_Text>(true).text=binding.audioLabel;
                    Place((RectTransform)binding.transform,confirm?-153:153,-165,280,82);
                }
                root.SetActive(false);PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            var canvas=PrefabUtility.LoadPrefabContents(Folder+"FloodFillCanvas.prefab");
            try
            {
                var serialized=new SerializedObject(canvas.GetComponent<MobileUI>());
                var safe=(Transform)serialized.FindProperty("safeRoot").objectReferenceValue;
                var prompt=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path),safe);prompt.SetActive(false);
                serialized.FindProperty("solverAdvertisementConfirmation").objectReferenceValue=prompt;
                serialized.FindProperty("solverAdvertisementProgress").objectReferenceValue=prompt.GetComponentsInChildren<UnityEngine.UI.Image>(true).Single(i=>i.name=="Fill");
                serialized.FindProperty("solverAdvertisementWatched").objectReferenceValue=prompt.GetComponentsInChildren<TMP_Text>(true).Single(t=>t.name=="AdsWatched");
                serialized.FindProperty("solverAdvertisementConfirm").objectReferenceValue=prompt.GetComponentsInChildren<UIActionBinding>(true).Single(b=>b.action==UIAction.ConfirmSolverAdvertisement).GetComponent<Button>();
                serialized.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.SaveAsPrefabAsset(canvas,Folder+"FloodFillCanvas.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(canvas);}
            UpdateIndicators();AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        public static void UpdateBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable authoring project required.");
            UpdateIndicators();AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        static void UpdateIndicators()
        {
            const string path=Folder+"SolverAdvertisementConfirmation.prefab";
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var card=root.GetComponentsInChildren<RectTransform>(true).Single(t=>t.name=="Card");
                var size=card.sizeDelta;
                var bars=root.GetComponentsInChildren<UnityEngine.UI.Image>(true);
                var first=bars.Single(i=>i.name=="AdsProgress");Place(first.rectTransform,-145,-20,260,32);
                var firstFill=first.transform.Find("Fill").GetComponent<UnityEngine.UI.Image>();Place(firstFill.rectTransform,0,0,260,32);firstFill.fillAmount=0;
                var second=bars.FirstOrDefault(i=>i.name=="AdsProgress2");
                if(second==null){second=UnityEngine.Object.Instantiate(first,card,false);second.name="AdsProgress2";}
                Place(second.rectTransform,145,-20,260,32);
                var icon=bars.FirstOrDefault(i=>i.name=="SolverIcon");
                var menu=AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"MainMenu.prefab");
                var sprite=menu.GetComponentsInChildren<UnityEngine.UI.Image>(true).First(i=>i.name=="AutoSolverIcon").sprite;
                if(icon==null)icon=Image("SolverIcon",card,sprite);
                icon.sprite=sprite;icon.preserveAspect=true;Place(icon.rectTransform,0,185,76,76);
                foreach(var text in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if(text.name=="Title")Place(text.rectTransform,0,112,650,50);
                    if(text.name=="Message")Place(text.rectTransform,0,49,620,64);
                    if(text.name=="AdsWatched")Place(text.rectTransform,0,-65,620,40);
                }
                if(card.sizeDelta!=size)throw new Exception("Prompt size must remain unchanged.");
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            var canvas=PrefabUtility.LoadPrefabContents(Folder+"FloodFillCanvas.prefab");
            try
            {
                var serialized=new SerializedObject(canvas.GetComponent<MobileUI>());
                var prompt=(GameObject)serialized.FindProperty("solverAdvertisementConfirmation").objectReferenceValue;
                serialized.FindProperty("solverAdvertisementSecondProgress").objectReferenceValue=prompt.GetComponentsInChildren<UnityEngine.UI.Image>(true).Single(i=>i.name=="AdsProgress2").transform.Find("Fill").GetComponent<UnityEngine.UI.Image>();
                serialized.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.SaveAsPrefabAsset(canvas,Folder+"FloodFillCanvas.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(canvas);}
        }
        public static void RewardBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable authoring project required.");
            const string path=Folder+"SolverAdvertisementReward.prefab";
            var root=PrefabUtility.LoadPrefabContents(Folder+"SolverAdvertisementConfirmation.prefab");
            try
            {
                root.name="SolverAdvertisementReward";
                foreach(var text in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if(text.name=="Title"){text.text="CONGRATULATIONS!";Place(text.rectTransform,0,55,650,60);}
                    if(text.name=="Message"){text.text="You received 1 Solver!";Place(text.rectTransform,0,-30,620,90);}
                    if(text.name=="AdsWatched")UnityEngine.Object.DestroyImmediate(text.gameObject);
                }
                foreach(var image in root.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                    if(image!=null&&(image.name=="AdsProgress"||image.name=="AdsProgress2"))UnityEngine.Object.DestroyImmediate(image.gameObject);
                var icon=root.GetComponentsInChildren<UnityEngine.UI.Image>(true).Single(i=>i.name=="SolverIcon");Place(icon.rectTransform,0,155,110,110);
                foreach(var binding in root.GetComponentsInChildren<UIActionBinding>(true))
                {
                    if(binding.action==UIAction.CancelSolverAdvertisement){UnityEngine.Object.DestroyImmediate(binding.gameObject);continue;}
                    binding.action=UIAction.AcknowledgeSolverAdvertisement;binding.audioLabel="OK";binding.GetComponentInChildren<TMP_Text>(true).text="OK";
                    Place((RectTransform)binding.transform,0,-165,400,82);binding.GetComponent<Button>().interactable=true;
                }
                root.SetActive(false);PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            var canvas=PrefabUtility.LoadPrefabContents(Folder+"FloodFillCanvas.prefab");
            try
            {
                var serialized=new SerializedObject(canvas.GetComponent<MobileUI>());
                var safe=(Transform)serialized.FindProperty("safeRoot").objectReferenceValue;
                var prompt=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path),safe);prompt.SetActive(false);
                serialized.FindProperty("solverAdvertisementReward").objectReferenceValue=prompt;serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(canvas,Folder+"FloodFillCanvas.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(canvas);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        public static void MotionBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable authoring project required.");
            foreach(var name in new[]{"SolverAdvertisementConfirmation","SolverAdvertisementReward"})
            {
                string path=Folder+name+".prefab";var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var motion=root.GetComponent<FloodFill.ThreeD.Advertisements.SolverAdvertisementPromptMotion>();
                    if(motion==null)motion=root.AddComponent<FloodFill.ThreeD.Advertisements.SolverAdvertisementPromptMotion>();
                    motion.card=root.GetComponentsInChildren<RectTransform>(true).Single(t=>t.name=="Card");
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        static UnityEngine.UI.Image Image(string name,Transform parent,Sprite sprite)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(UnityEngine.UI.Image));go.layer=5;go.transform.SetParent(parent,false);
            var image=go.GetComponent<UnityEngine.UI.Image>();image.sprite=sprite;image.raycastTarget=false;return image;
        }
        static void Place(RectTransform rect,float x,float y,float width,float height)
        {rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);rect.anchoredPosition=new Vector2(x,y);rect.sizeDelta=new Vector2(width,height);}
    }
}
