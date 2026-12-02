using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class FloodEconomySetup3D
    {
        public const string Folder="Assets/FloodFill/Prefabs/UI/Economy";
        private const string CanvasPath="Assets/FloodFill/Prefabs/UI/FloodFillCanvas.prefab";
        private static FloodUISkin skin;
        private static FloodEconomyVisuals3D visuals;
        private static TMP_FontAsset font;
        [MenuItem("Tools/Flood Fill/Economy/Install or Repair Authored UI")]
        public static void Install()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode before authoring economy UI.");
            Directory.CreateDirectory(Folder);AssetDatabase.Refresh();skin=Resources.Load<FloodUISkin>("FloodUISkin");
            var canvas=AssetDatabase.LoadAssetAtPath<GameObject>(CanvasPath);
            font=canvas.GetComponentsInChildren<TMP_Text>(true).First(t=>t.font!=null).font;
            var config=AssetDatabase.LoadAssetAtPath<FloodEconomyConfig3D>("Assets/FloodFill/Resources/FloodEconomy.asset");
            if(config==null)
            {
                config=ScriptableObject.CreateInstance<FloodEconomyConfig3D>();
                var power=Resources.Load<FloodPowerUpSettings3D>("FloodPowerUps");
                for(int i=0;i<4;i++)config.values.maximumStock[i]=power.Definition((FloodPowerUpKind)i).maximumQuantity;
                AssetDatabase.CreateAsset(config,"Assets/FloodFill/Resources/FloodEconomy.asset");
            }
            visuals=AssetDatabase.LoadAssetAtPath<FloodEconomyVisuals3D>("Assets/FloodFill/Resources/FloodEconomyVisuals.asset");
            if(visuals==null)
            {
                visuals=ScriptableObject.CreateInstance<FloodEconomyVisuals3D>();
                var victory=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FloodFill/Prefabs/UI/VictoryPopup.prefab");
                var images=victory.GetComponentsInChildren<Image>(true);
                visuals.coin=images.Single(i=>i.name=="Coins").sprite;visuals.diamond=images.Single(i=>i.name=="Gem").sprite;
                visuals.rewardCard=images.Single(i=>i.name=="CoinRewardCard").sprite;
                var hud=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FloodFill/Prefabs/UI/GameplayHUD.prefab");
                var bar=hud.GetComponentInChildren<FloodPowerUpBar3D>(true);
                for(int i=0;i<3;i++)visuals.powerUps[i]=bar.iconStates[i].normalSprite;
                var undo=hud.GetComponentInChildren<FloodUndoButton3D>(true);
                visuals.powerUps[3]=undo.GetComponentsInChildren<Image>(true).First(i=>i.name.IndexOf("Icon",StringComparison.OrdinalIgnoreCase)>=0).sprite;
                var solver=hud.GetComponentsInChildren<FloodFillUIAction3D>(true).Single(a=>a.action==FloodFillUIAction.PromptAutoSolver);
                visuals.powerUps[4]=solver.GetComponentsInChildren<Image>(true).First(i=>i.name.IndexOf("Icon",StringComparison.OrdinalIgnoreCase)>=0).sprite;
                visuals.panel=skin.Find("ResultPanel");visuals.button=skin.Find("Secondary");visuals.primaryButton=skin.Find("Primary");visuals.font=font;
                if(visuals.powerUps.Any(s=>s==null)||visuals.coin==null||visuals.diamond==null)throw new Exception("Required existing economy icons were not found.");
                AssetDatabase.CreateAsset(visuals,"Assets/FloodFill/Resources/FloodEconomyVisuals.asset");
            }
            font=visuals.font;
            if(!File.Exists(Folder+"/CurrencyBalance.prefab"))CreateBalance();
            var balanceContents=PrefabUtility.LoadPrefabContents(Folder+"/CurrencyBalance.prefab");
            try
            {
                foreach(var text in balanceContents.GetComponentsInChildren<TMP_Text>(true)){text.textWrappingMode=TextWrappingModes.NoWrap;text.overflowMode=TextOverflowModes.Ellipsis;}
                PrefabUtility.SaveAsPrefabAsset(balanceContents,Folder+"/CurrencyBalance.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(balanceContents);}
            if(!File.Exists(Folder+"/RewardItemCard.prefab"))CreateRewardCard();
            if(!File.Exists(Folder+"/PowerUpReplenishment.prefab"))CreatePurchase();
            UpgradeReplenishmentButtonIcons();
            FloodReplenishmentPopupSetup3D.Apply();
            if(!File.Exists(Folder+"/AchievementRewardPopup.prefab"))CreateRewardPopup();
            if(!File.Exists(Folder+"/EconomyUI.prefab"))CreateController();
            foreach(string path in new[]{Folder+"/PowerUpReplenishment.prefab",Folder+"/AchievementRewardPopup.prefab"})
            {
                var authored=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach(var button in authored.GetComponentsInChildren<Button>(true))
                    {
                        var image=button.targetGraphic as Image;
                        if(image!=null&&Mathf.Approximately(image.pixelsPerUnitMultiplier,1))image.pixelsPerUnitMultiplier=image.sprite==visuals.primaryButton?4.9104385f:3.0976372f;
                    }
                    PrefabUtility.SaveAsPrefabAsset(authored,path);
                }
                finally{PrefabUtility.UnloadPrefabContents(authored);}
            }
            AddBalance("Assets/FloodFill/Prefabs/UI/MainMenu.prefab",750);
            AddBalance("Assets/FloodFill/Prefabs/UI/LevelSelectionPanel.prefab",870);
            var achievementPath="Assets/FloodFill/Prefabs/UI/Achievements/AchievementScreen.prefab";
            var achievementRoot=PrefabUtility.LoadPrefabContents(achievementPath);
            try
            {
                var screen=achievementRoot.GetComponent<FloodAchievementScreen>();
                if(screen.pendingRewardsButton==null)
                {
                    var content=achievementRoot.GetComponentsInChildren<RectTransform>(true).First(t=>t.name=="Content");
                    screen.pendingRewardsButton=Button("PendingRewards",content,"REWARDS",400,853,180,84);
                    screen.pendingRewardsButton.GetComponentInChildren<TMP_Text>().fontSizeMax=22;
                    PrefabUtility.SaveAsPrefabAsset(achievementRoot,achievementPath);
                }
            }
            finally{PrefabUtility.UnloadPrefabContents(achievementRoot);}
            FloodAchievementRewardPopupSetup3D.Apply();
            var root=PrefabUtility.LoadPrefabContents(CanvasPath);
            try
            {
                var ui=root.GetComponent<FloodFillMobileUI3D>();var serialized=new SerializedObject(ui);
                var safe=(Transform)serialized.FindProperty("safeRoot").objectReferenceValue;
                var controller=root.GetComponentInChildren<FloodEconomyUI3D>(true);
                if(controller==null){var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/EconomyUI.prefab"),safe);instance.name="EconomyUI";controller=instance.GetComponent<FloodEconomyUI3D>();Stretch((RectTransform)instance.transform);}
                serialized.FindProperty("economyUI").objectReferenceValue=controller;serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root,CanvasPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            var achievements=Resources.Load<FloodAchievementSettings>("FloodAchievements");achievements.enableRewardUI=true;EditorUtility.SetDirty(achievements);
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();Debug.Log("Economy UI installed using existing project sprites/fonts; result prefabs and scenes were not modified.");
        }
        private static RectTransform Rect(string name,Transform parent,float x,float y,float w,float h)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=5;var rect=(RectTransform)go.transform;rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);rect.sizeDelta=new Vector2(w,h);rect.anchoredPosition=new Vector2(x,y);return rect;
        }
        private static void Stretch(RectTransform rect){rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;}
        private static Image Image(string name,Transform parent,Sprite sprite,float x,float y,float w,float h)
        {var image=Rect(name,parent,x,y,w,h).gameObject.AddComponent<Image>();image.sprite=sprite;image.type=sprite!=null&&sprite.border.sqrMagnitude>0?UnityEngine.UI.Image.Type.Sliced:UnityEngine.UI.Image.Type.Simple;image.raycastTarget=false;return image;}
        private static TMP_Text Text(string name,Transform parent,string value,float x,float y,float w,float h,float size=28)
        {var t=Rect(name,parent,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.text=value;t.fontSize=size;t.enableAutoSizing=true;t.fontSizeMin=12;t.fontSizeMax=size;t.fontStyle=FontStyles.Bold;t.color=Color.white;t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;return t;}
        private static Button Button(string name,Transform parent,string label,float x,float y,float w,float h,bool primary=false)
        {
            var img=Image(name,parent,primary?visuals.primaryButton:visuals.button,x,y,w,h);img.raycastTarget=true;img.pixelsPerUnitMultiplier=primary?4.9104385f:3.0976372f;var b=img.gameObject.AddComponent<Button>();b.targetGraphic=img;
            var c=b.colors;c.disabledColor=new Color(.45f,.52f,.65f,.6f);b.colors=c;
            Text("Label",b.transform,label,0,0,w-40,h-12,30);return b;
        }
        private static void Save(RectTransform root,string name){try{PrefabUtility.SaveAsPrefabAsset(root.gameObject,Folder+"/"+name+".prefab");}finally{UnityEngine.Object.DestroyImmediate(root.gameObject);}}
        private static void CreateBalance()
        {
            var root=Rect("CurrencyBalance",null,0,0,500,60);var display=root.gameObject.AddComponent<FloodCurrencyDisplay3D>();
            for(int i=0;i<2;i++)
            {
                var plate=Image(i==0?"CoinBalance":"DiamondBalance",root,skin.Find("Stat"),(i==0?-1:1)*126,0,240,60);
                var icon=Image("Icon",plate.transform,i==0?visuals.coin:visuals.diamond,-85,0,42,42);icon.preserveAspect=true;
                var t=Text("Amount",plate.transform,i==0?"200":"5",23,0,170,44,28);t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Ellipsis;
                if(i==0)display.coins=t;else display.diamonds=t;
            }
            Save(root,"CurrencyBalance");
        }
        private static void CreateRewardCard()
        {
            var root=Rect("RewardItemCard",null,0,0,240,160);var background=root.gameObject.AddComponent<Image>();background.sprite=visuals.rewardCard;background.type=UnityEngine.UI.Image.Type.Sliced;background.raycastTarget=false;
            var card=root.gameObject.AddComponent<FloodEconomyRewardCard3D>();card.icon=Image("Icon",root,visuals.coin,0,26,92,80);card.icon.preserveAspect=true;card.quantity=Text("Quantity",root,"+15",0,-48,200,48,32);
            var layout=root.gameObject.AddComponent<LayoutElement>();layout.preferredWidth=240;layout.preferredHeight=160;Save(root,"RewardItemCard");
        }
        public static void UpgradeReplenishmentButtonIcons()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play Mode before editing UI prefabs.");
            var art=AssetDatabase.LoadAssetAtPath<FloodEconomyVisuals3D>("Assets/FloodFill/Resources/FloodEconomyVisuals.asset");
            if(art.rewardedAd==null)
            {
                art.rewardedAd=AssetDatabase.LoadAllAssetsAtPath("Assets/Images/Icons/Ads Icon.png").OfType<Sprite>().Single(s=>s.name=="Ads Icon_1");
                EditorUtility.SetDirty(art);AssetDatabase.SaveAssets();
            }
            string path=Folder+"/PowerUpReplenishment.prefab";var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                string[] names={"BuyCoins","BuyDiamonds","WatchAd"};var sprites=new[]{art.coin,art.diamond,art.rewardedAd};
                for(int i=0;i<names.Length;i++)
                {
                    var button=Find<Button>(root.transform,names[i]);var label=button.GetComponentInChildren<TMP_Text>(true);
                    if(button.transform.Find("ButtonContent")!=null)continue;
                    var row=Rect("ButtonContent",button.transform,0,0,240,60);
                    var group=row.gameObject.AddComponent<HorizontalLayoutGroup>();group.spacing=14;group.childAlignment=TextAnchor.MiddleCenter;
                    group.childControlWidth=group.childControlHeight=true;group.childForceExpandWidth=group.childForceExpandHeight=false;
                    var fit=row.gameObject.AddComponent<ContentSizeFitter>();fit.horizontalFit=ContentSizeFitter.FitMode.PreferredSize;
                    var icon=Image("Icon",row,sprites[i],0,0,44,44);icon.preserveAspect=true;
                    var size=icon.gameObject.AddComponent<LayoutElement>();size.minWidth=size.preferredWidth=44;size.minHeight=size.preferredHeight=44;
                    label.transform.SetParent(row,false);label.rectTransform.anchoredPosition=Vector2.zero;
                    var config=FloodEconomyConfig3D.Values;label.text=(i==0?config.coinPrices[0]:i==1?config.diamondPrices[0]:1)+" - ×1";
                }
                var adIcon=Find<Button>(root.transform,"WatchAd").transform.Find("ButtonContent/Icon");
                if(adIcon.GetComponent<FloodAdIconAttention3D>()==null)adIcon.gameObject.AddComponent<FloodAdIconAttention3D>();
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
        private static RectTransform Overlay(string name,out RectTransform panel,float height)
        {
            var root=Rect(name,null,0,0,1080,1920);var shade=root.gameObject.AddComponent<Image>();shade.sprite=visuals.panel;shade.type=UnityEngine.UI.Image.Type.Sliced;shade.color=new Color(.02f,.035f,.06f,.96f);shade.raycastTarget=true;
            var frame=Rect("Content",root,0,0,1080,1840);frame.gameObject.AddComponent<FloodFillUIFit3D>();
            var plate=Image("Panel",frame,visuals.panel,0,0,950,height);plate.raycastTarget=true;panel=(RectTransform)plate.transform;return root;
        }
        private static void CreatePurchase()
        {
            var root=Overlay("PowerUpReplenishment",out var panel,1320);
            Text("PowerName",panel,"Color Swap",0,530,820,72,42);
            var icon=Image("PowerIcon",panel,visuals.powerUps[0],0,390,150,150);icon.preserveAspect=true;
            Text("Description",panel,"Add one power-up to your inventory.",0,235,820,140,26);
            Text("Stock",panel,"AVAILABLE: 0",0,130,760,44,28);
            var balance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/CurrencyBalance.prefab"),panel);((RectTransform)balance.transform).anchoredPosition=new Vector2(0,50);
            var column=Rect("PurchaseOptions",panel,0,-165,780,330);column.pivot=new Vector2(.5f,1);column.anchoredPosition=new Vector2(0,-20);
            var layout=column.gameObject.AddComponent<VerticalLayoutGroup>();layout.spacing=18;layout.childAlignment=TextAnchor.UpperCenter;layout.childControlHeight=layout.childControlWidth=false;layout.childForceExpandHeight=layout.childForceExpandWidth=false;
            Button("BuyCoins",column,"Purchase ×1 — 60 coins",0,0,760,82,true);Button("BuyDiamonds",column,"Purchase ×1 — 2 diamonds",0,0,760,82);Button("WatchAd",column,"Watch Ad — Get ×1",0,0,760,82).interactable=false;
            Text("AdProgress",panel,"Advertisements coming later",0,-365,820,70,24);
            Text("Feedback",panel,"",0,-455,820,70,24);
            Button("Close",panel,"Back",0,-560,760,82);Save(root,"PowerUpReplenishment");
        }
        private static void CreateRewardPopup()
        {
            var root=Overlay("AchievementRewardPopup",out var panel,1700);
            Text("Heading",panel,"ACHIEVEMENT COMPLETED",0,750,850,70,36);
            var icon=Image("AchievementIcon",panel,visuals.powerUps[0],0,620,140,140);icon.preserveAspect=true;
            Text("AchievementName",panel,"Achievement",0,490,850,100,38);Text("Description",panel,"A new milestone completed.",0,380,850,100,26);Text("Tier",panel,"Tier 1 Completed",0,285,800,50,28);
            var settings=Resources.Load<FloodAchievementSettings>("FloodAchievements");for(int i=0;i<3;i++){var star=Image("Star"+i,panel,settings.emptyStar,(i-1)*60,220,48,48);star.preserveAspect=true;}
            Text("RewardsHeading",panel,"REWARDS",0,145,800,50,34);
            var container=Rect("Rewards",panel,0,105,800,520);container.pivot=new Vector2(.5f,1);container.anchoredPosition=new Vector2(0,105);
            var grid=container.gameObject.AddComponent<GridLayoutGroup>();grid.cellSize=new Vector2(240,160);grid.spacing=new Vector2(20,20);grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;grid.constraintCount=3;grid.childAlignment=TextAnchor.UpperCenter;
            var fit=container.gameObject.AddComponent<ContentSizeFitter>();fit.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            for(int i=0;i<7;i++){var card=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/RewardItemCard.prefab"),container);card.name="Reward"+i;card.GetComponent<FloodEconomyRewardCard3D>().icon.sprite=visuals.Icon(i);}
            Text("Feedback",panel,"",0,-530,800,70,24);Button("Claim",panel,"Claim Rewards",0,-640,800,96,true);Button("Close",panel,"Back",0,-750,800,80);Save(root,"AchievementRewardPopup");
        }
        private static T Find<T>(Transform root,string name) where T:Component=>root.GetComponentsInChildren<Transform>(true).Single(t=>t.name==name).GetComponent<T>();
        private static void CreateController()
        {
            var root=Rect("EconomyUI",null,0,0,1080,1920);var controller=root.gameObject.AddComponent<FloodEconomyUI3D>();controller.visuals=visuals;
            var purchase=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/PowerUpReplenishment.prefab"),root);Stretch((RectTransform)purchase.transform);controller.replenishment=purchase;
            var p=purchase.transform;controller.replenishmentCard=Find<RectTransform>(p,"Panel");controller.powerName=Find<TMP_Text>(p,"PowerName");controller.description=Find<TMP_Text>(p,"Description");controller.stock=Find<TMP_Text>(p,"Stock");controller.powerIcon=Find<Image>(p,"PowerIcon");
            controller.buyCoins=Find<Button>(p,"BuyCoins");controller.buyDiamonds=Find<Button>(p,"BuyDiamonds");controller.watchAd=Find<Button>(p,"WatchAd");controller.closePurchase=Find<Button>(p,"Close");controller.coinPrice=controller.buyCoins.GetComponentInChildren<TMP_Text>();controller.diamondPrice=controller.buyDiamonds.GetComponentInChildren<TMP_Text>();controller.adLabel=controller.watchAd.GetComponentInChildren<TMP_Text>();controller.adProgress=Find<TMP_Text>(p,"AdProgress");controller.purchaseFeedback=Find<TMP_Text>(p,"Feedback");purchase.SetActive(false);
            var reward=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/AchievementRewardPopup.prefab"),root);Stretch((RectTransform)reward.transform);controller.rewardPopup=reward;var r=reward.transform;
            controller.rewardPanel=Find<RectTransform>(r,"Panel");controller.achievementName=Find<TMP_Text>(r,"AchievementName");controller.achievementDescription=Find<TMP_Text>(r,"Description");controller.completedTier=Find<TMP_Text>(r,"Tier");controller.achievementIcon=Find<Image>(r,"AchievementIcon");controller.achievementStars=Enumerable.Range(0,3).Select(i=>Find<Image>(r,"Star"+i)).ToArray();controller.rewardCards=reward.GetComponentsInChildren<FloodEconomyRewardCard3D>(true);controller.claim=Find<Button>(r,"Claim");controller.closeReward=Find<Button>(r,"Close");controller.claimFeedback=Find<TMP_Text>(r,"Feedback");reward.SetActive(false);
            Save(root,"EconomyUI");
        }
        private static void AddBalance(string path,float y)
        {
            var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                var existing=root.GetComponentInChildren<FloodCurrencyDisplay3D>(true);
                if(existing!=null)
                {
                    var rect=(RectTransform)existing.transform;
                    if(path.EndsWith("/MainMenu.prefab",StringComparison.Ordinal)&&Mathf.Approximately(rect.anchoredPosition.y,920)){rect.anchoredPosition=new Vector2(rect.anchoredPosition.x,y);PrefabUtility.SaveAsPrefabAsset(root,path);}
                    return;
                }
                var content=root.GetComponentsInChildren<RectTransform>(true).First(t=>t.name=="Content");
                var widget=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"/CurrencyBalance.prefab"),content);((RectTransform)widget.transform).anchoredPosition=new Vector2(0,y);
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }
    }
}
