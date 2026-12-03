using System;
using System.Linq;
using FloodFill.ThreeD.Tutorial;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class TutorialHighlightSetup
    {
        public static void ApplyBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");
            Install();EditorApplication.Exit(0);
        }
        public static void Install()
        {
            const string guidance="Assets/FloodFill/Prefabs/UI/TutorialGuidance.prefab";
            var root=PrefabUtility.LoadPrefabContents(guidance);
            try
            {
                var view=root.GetComponent<TutorialPresenter>();
                if(view.informationHighlight==null)
                {
                    var go=new GameObject("InformationHighlight",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));go.layer=5;go.transform.SetParent(view.hand.parent,false);go.transform.SetAsFirstSibling();
                    var image=go.GetComponent<Image>();
                    // Reuse Unity's existing neutral rounded UI sprite. No artwork is generated.
                    image.sprite=AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");image.type=Image.Type.Sliced;image.fillCenter=false;image.color=Color.white;image.raycastTarget=false;
                    var rect=image.rectTransform;rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);rect.sizeDelta=new Vector2(330,140);
                    view.informationHighlight=image;go.SetActive(false);
                }
                PrefabUtility.SaveAsPrefabAsset(root,guidance);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            const string hudPath="Assets/FloodFill/Prefabs/UI/GameplayHUD.prefab";var hud=PrefabUtility.LoadPrefabContents(hudPath);
            try
            {
                foreach(string name in new[]{"MOVESCard","ProgressTrack"})
                {
                    var target=hud.GetComponentsInChildren<Transform>(true).First(t=>t.name==name);
                    var outline=target.GetComponent<Outline>();if(outline!=null)UnityEngine.Object.DestroyImmediate(outline);
                }
                PrefabUtility.SaveAsPrefabAsset(hud,hudPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(hud);}
            AssetDatabase.SaveAssets();
        }
    }
}
