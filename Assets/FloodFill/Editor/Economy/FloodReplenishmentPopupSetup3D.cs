using System;
using System.Linq;
using FloodFill.ThreeD.Economy;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    /// <summary>Authors the in-game currency shop layout without runtime layout overrides.</summary>
    public static class FloodReplenishmentPopupSetup3D
    {
        private static Sprite[] sprites;
        private static Sprite S(int number)=>sprites.Single(s=>s.name=="currency_panel_sprite_sheet_"+number);
        private static T Find<T>(Transform root,string name)where T:Component=>root.GetComponentsInChildren<Transform>(true).Single(t=>t.name==name).GetComponent<T>();
        private static void Place(Component item,float x,float y,float w,float h)
        {
            var r=(RectTransform)item.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);r.localScale=Vector3.one;
        }
        private static Image Image(string name,Transform parent,int sprite,float x,float y,float w,float h)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));go.layer=5;go.transform.SetParent(parent,false);var image=go.GetComponent<Image>();image.sprite=S(sprite);image.raycastTarget=false;Place(image,x,y,w,h);return image;
        }
        public static void Apply()
        {
            sprites=AssetDatabase.LoadAllAssetsAtPath("Assets/Images/Spritesheets/currency_panel_sprite_sheet.png").OfType<Sprite>().ToArray();
            const string path="Assets/FloodFill/Prefabs/UI/Economy/PowerUpReplenishment.prefab";var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var backdrop=root.GetComponent<Image>();if(backdrop!=null)backdrop.color=new Color(0,0,0,.12f);
                var p=Find<RectTransform>(root.transform,"Panel");
                if(p.GetComponent<FloodReplenishmentPanel3D>()==null)
                {
                    var panelState=p.gameObject.AddComponent<FloodReplenishmentPanel3D>();panelState.leftSprite=S(0);panelState.centerSprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Images/Spritesheets/currency_panel_center_spike.png");panelState.undoSprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Images/Spritesheets/currency_panel_right_spike.png");
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                var state=p.GetComponent<FloodReplenishmentPanel3D>();
                if(state.undoSprite==null){state.undoSprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Images/Spritesheets/currency_panel_right_spike.png");PrefabUtility.SaveAsPrefabAsset(root,path);}
                if(p.Find("CurrenciesHeading")!=null)return;
                Place(p,0,470,900,438);p.anchorMin=p.anchorMax=new Vector2(.5f,0);p.anchoredPosition=new Vector2(0,470);
                var panel=p.GetComponent<Image>();panel.sprite=S(0);panel.type=UnityEngine.UI.Image.Type.Simple;panel.color=Color.white;
                foreach(string name in new[]{"PowerName","Description","PowerIcon","Stock","AdProgress"})
                {var child=root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==name);if(child!=null)child.gameObject.SetActive(false);}
                var headingGO=new GameObject("CurrenciesHeading",typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI));headingGO.layer=5;headingGO.transform.SetParent(p,false);
                var heading=headingGO.GetComponent<TextMeshProUGUI>();heading.font=Resources.Load<FloodEconomyVisuals3D>("FloodEconomyVisuals").font;heading.text="YOUR CURRENCIES";heading.fontSize=28;heading.fontStyle=FontStyles.Bold;heading.alignment=TextAlignmentOptions.Center;heading.raycastTarget=false;Place(heading,0,140,430,50);
                Image("HeadingLineLeft",p,7,-280,140,165,4);Image("HeadingLineRight",p,7,280,140,165,4);Image("Divider",p,8,0,-10,805,3);
                var balance=Find<FloodCurrencyDisplay3D>(root.transform,"CurrencyBalance");balance.transform.SetParent(p,false);Place(balance,0,60,650,70);
                var texts=new[]{balance.coins,balance.diamonds};
                for(int i=0;i<2;i++)
                {
                    var plate=texts[i].transform.parent.GetComponent<Image>();Place(plate,(i==0?-1:1)*160,0,260,70);plate.sprite=S(4+i);plate.type=UnityEngine.UI.Image.Type.Simple;plate.color=Color.white;
                    var icon=plate.GetComponentsInChildren<Image>(true).First(t=>t!=plate);icon.sprite=S(11+i);icon.preserveAspect=true;Place(icon,-80,0,55,50);
                    Place(texts[i],30,0,170,55);texts[i].fontSize=34;texts[i].enableAutoSizing=false;
                }
                var options=Find<RectTransform>(p,"PurchaseOptions");Place(options,0,-95,825,92);
                foreach(var layout in options.GetComponents<LayoutGroup>())layout.enabled=false;
                var row=options.GetComponent<HorizontalLayoutGroup>()??options.gameObject.AddComponent<HorizontalLayoutGroup>();
                row.enabled=true;row.childAlignment=TextAnchor.MiddleCenter;row.childControlWidth=row.childControlHeight=false;row.childForceExpandWidth=row.childForceExpandHeight=false;row.spacing=22;
                string[] buttons={"BuyCoins","BuyDiamonds","WatchAd"};
                for(int i=0;i<3;i++)
                {
                    var button=Find<Button>(options,buttons[i]);Place(button,(i-1)*280,0,255,88);var bg=button.GetComponent<Image>();button.transition=Selectable.Transition.ColorTint;bg.overrideSprite=null;bg.sprite=S(i+1);bg.type=UnityEngine.UI.Image.Type.Simple;bg.color=Color.white;
                    var colors=button.colors;colors.disabledColor=Color.white;button.colors=colors;
                    var content=button.transform.Find("ButtonContent");foreach(var layout in content.GetComponents<LayoutGroup>())layout.enabled=false;foreach(var fitter in content.GetComponents<ContentSizeFitter>())fitter.enabled=false;
                    Place(content.GetComponent<RectTransform>(),0,0,240,80);
                    var icon=content.Find("Icon").GetComponent<Image>();icon.sprite=S(i==0?11:i==1?12:10);icon.preserveAspect=true;icon.raycastTarget=false;Place(icon,i==2?-78:-62,0,i==2?49:60,50);
                    var label=content.Find("Label").GetComponent<TMP_Text>();Place(label,i==2?28:35,0,i==2?160:130,65);label.fontSize=i==2?25:37;label.enableAutoSizing=false;label.text=i==2?"WATCH AD":i==0?"60":"2";label.color=Color.white;label.alignment=TextAlignmentOptions.Center;
                }
                var feedback=Find<TMP_Text>(p,"Feedback");Place(feedback,0,-163,790,42);feedback.fontSize=22;feedback.enableAutoSizing=false;
                var close=Find<Button>(p,"Close");close.gameObject.SetActive(true);Place(close,385,165,65,65);var closeImage=close.GetComponent<Image>();closeImage.sprite=S(6);closeImage.type=UnityEngine.UI.Image.Type.Simple;
                foreach(var label in close.GetComponentsInChildren<TMP_Text>(true))UnityEngine.Object.DestroyImmediate(label.gameObject);
                Image("CloseIcon",close.transform,9,0,0,36,36);
                root.SetActive(false);PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        private static void ClearPopupOverrides(GameObject popup)
        {
            var outer=PrefabUtility.GetOutermostPrefabInstanceRoot(popup);
            var mods=PrefabUtility.GetPropertyModifications(outer);
            if(mods==null)return;
            Func<UnityEngine.Object,bool> isShop=obj=>
            {
                var go=obj as GameObject;var component=obj as Component;
                var t=go!=null?go.transform:component!=null?component.transform:null;
                while(t!=null){if(t.name==popup.name)return true;t=t.parent;}
                return false;
            };
            var removed=mods.Where(m=>m.target!=null&&isShop(m.target)).ToArray();
            System.IO.File.AppendAllText("/tmp/FloodShopOverrideTargets.txt",string.Join("\n",removed.Select(m=>m.target.name+" : "+m.propertyPath))+"\n");
            PrefabUtility.SetPropertyModifications(outer,mods.Where(m=>m.target==null||!isShop(m.target)).ToArray());
        }
        public static void MigrateNestedOverridesBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Run this migration in an isolated /tmp project.");
            const string canvasPath="Assets/FloodFill/Prefabs/UI/FloodFillCanvas.prefab";
            var canvas=PrefabUtility.LoadPrefabContents(canvasPath);
            try
            {
                var shop=canvas.GetComponentInChildren<FloodEconomyUI3D>(true).replenishment;
                ClearPopupOverrides(shop);
                PrefabUtility.SaveAsPrefabAsset(canvas,canvasPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(canvas);}
            EditorApplication.Exit(0);
        }
        public static void ApplyBatch(){Apply();EditorApplication.Exit(0);}
    }
}
