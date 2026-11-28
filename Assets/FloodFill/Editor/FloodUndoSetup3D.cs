using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class FloodUndoSetup3D
    {
        public const string HudPath="Assets/FloodFill/Prefabs/UI/GameplayHUD.prefab";
        [MenuItem("Tools/Flood Fill/Power-Ups/Install Undo Button")]
        public static void Install()
        {
            var powerSettings=Resources.Load<FloodPowerUpSettings3D>("FloodPowerUps");
            powerSettings.Definition(FloodPowerUpKind.Undo);EditorUtility.SetDirty(powerSettings);AssetDatabase.SaveAssets();
            var root=PrefabUtility.LoadPrefabContents(HudPath);
            try
            {
                var row=root.GetComponentInChildren<FloodPowerUpBar3D>(true).GetComponent<RectTransform>();
                var existing=root.GetComponentInChildren<FloodUndoButton3D>(true);
                if(existing==null)
                {
                    var go=new GameObject("UndoButton",typeof(RectTransform),typeof(Image),typeof(Button),typeof(FloodUndoButton3D));go.layer=5;go.transform.SetParent(row.parent,false);
                    existing=go.GetComponent<FloodUndoButton3D>();
                    var image=go.GetComponent<Image>();var skin=Resources.Load<FloodUISkin>("FloodUISkin");image.sprite=skin.Find("HudButton");image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=Mathf.Max(1,image.sprite.rect.height/82f);
                    var state=go.AddComponent<FloodFillUIState3D>();state.normalSprite=state.selectedSprite=state.disabledSprite=image.sprite;state.disabledColor=new Color(.5f,.55f,.65f,.6f);
                    var icon=new GameObject("UndoIcon",typeof(RectTransform),typeof(Image));icon.layer=5;icon.transform.SetParent(go.transform,false);
                    var rect=icon.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(46,46);
                    var importer=(TextureImporter)AssetImporter.GetAtPath("Assets/Images/Spritesheets/undo_icon_2048.png");
                    importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.alphaIsTransparency=true;importer.SaveAndReimport();
                    var graphic=icon.GetComponent<Image>();graphic.sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Images/Spritesheets/undo_icon_2048.png");graphic.preserveAspect=true;graphic.raycastTarget=false;
                }
                var reference=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FloodFill/Prefabs/UI/LevelSelectionPanel.prefab").GetComponent<FloodLevelSelection3D>().previous.image;
                var background=existing.GetComponent<Image>();background.sprite=reference.sprite;background.type=reference.type;background.pixelsPerUnitMultiplier=reference.pixelsPerUnitMultiplier;
                var visualState=existing.GetComponent<FloodFillUIState3D>();visualState.normalSprite=visualState.selectedSprite=visualState.disabledSprite=reference.sprite;
                if(existing.quantity==null)
                {
                    existing.quantity=UnityEngine.Object.Instantiate(row.GetComponent<FloodPowerUpBar3D>().quantities[0],existing.transform,false);
                    existing.quantity.name="Quantity";
                    var rect=existing.quantity.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(.82f,.8f);rect.sizeDelta=new Vector2(32,32);rect.anchoredPosition=Vector2.zero;
                    existing.quantity.raycastTarget=false;existing.quantity.text=powerSettings.Definition(FloodPowerUpKind.Undo).startingQuantity.ToString();
                }
                var undoIcon=existing.transform.Find("UndoIcon") as RectTransform;
                if(undoIcon!=null){undoIcon.sizeDelta=new Vector2(40,40);undoIcon.anchoredPosition=new Vector2(-5,-4);}
                existing.powerUpRow=row;existing.Position();
                if(existing.transform.parent!=row.parent)throw new Exception("Undo must be outside the power-up row.");
                PrefabUtility.SaveAsPrefabAsset(root,HudPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use an isolated verification project.");
            Install();File.WriteAllText("/tmp/FloodUndoInstallation.txt","PASS: standalone Undo button authored beside power-up row using supplied icon.");
        }
    }
}
