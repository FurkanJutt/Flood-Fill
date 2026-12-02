using System;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Economy;
using TMPro;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    public static class FloodAchievementRewardPopupSetup3D
    {
        private const string Sheet="Assets/Images/Spritesheets/achievement_popup_sprite_sheet.png";
        private static Sprite[] sprites;
        private static TMP_FontAsset font;
        private static Sprite S(string name)=>sprites.Single(s=>s.name==name);
        private static RectTransform R(string name,Transform parent,float x,float y,float w,float h)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=5;go.transform.SetParent(parent,false);var r=(RectTransform)go.transform;r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x,y);return r;
        }
        private static Image I(string name,Transform parent,string sprite,float x,float y,float w,float h)
        {
            var r=R(name,parent,x,y,w,h);var image=r.gameObject.AddComponent<Image>();image.sprite=S(sprite);image.raycastTarget=false;return image;
        }
        private static TMP_Text T(string name,Transform parent,string text,float x,float y,float w,float h,int size)
        {
            var r=R(name,parent,x,y,w,h);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.text=text;t.fontSize=size;t.color=Color.white;t.alignment=TextAlignmentOptions.Center;t.fontStyle=FontStyles.Bold;t.raycastTarget=false;return t;
        }
        private static T Find<T>(Transform parent,string name)where T:Component=>parent.GetComponentsInChildren<Transform>(true).Single(t=>t.name==name).GetComponent<T>();
        private static void Place(Component c,float x,float y,float w,float h)
        {var r=(RectTransform)c.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);r.localScale=Vector3.one;}
        private static void Slice()
        {
            var importer=(TextureImporter)AssetImporter.GetAtPath(Sheet);importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Multiple;importer.maxTextureSize=4096;importer.alphaIsTransparency=true;importer.SaveAndReimport();
            var factories=new SpriteDataProviderFactories();factories.Init();var provider=factories.GetSpriteEditorDataProviderFromObject(importer);provider.InitSpriteEditorDataProvider();
            string[] names={"Panel","RewardsPanel","IconFrame","TierBadge","RewardCard","StarSelected","StarNormal","StarLocked","Line","GlowLine","ClaimButton","CloseIcon","GiftIcon","PlayIcon","CrownGem","Crown","FilledStar","EmptyStar","Coins"};
            int[,] boxes={{630,120,3640,3870},{3670,1390,6300,2590},{970,4100,1695,4820},{1770,4300,3050,4590},{3130,4060,3950,4860},{4050,4255,4450,4665},{4540,4300,4840,4620},{4920,4330,5170,4590},{5210,4400,5525,4500},{5560,4390,5940,4510},{2180,5080,4710,5635},{2880,5870,3140,6130},{3280,5830,3605,6165},{3775,5860,4020,6130},{2180,6430,2710,6810},{2820,6430,3350,6810},{3460,6470,3755,6765},{3850,6470,4150,6765},{4250,6555,4690,6820}};
            var slices=new SpriteRect[names.Length];
            for(int i=0;i<names.Length;i++)slices[i]=new SpriteRect{name=names[i],rect=new Rect(boxes[i,0],7074-boxes[i,3],boxes[i,2]-boxes[i,0],boxes[i,3]-boxes[i,1]),pivot=new Vector2(.5f,.5f),alignment=SpriteAlignment.Center,border=i<2?new Vector4(180,180,180,180):i==4?new Vector4(100,100,100,100):Vector4.zero,spriteID=new GUID(Hash128.Compute("AchievementRewardPopup."+names[i]).ToString())};
            provider.SetSpriteRects(slices);provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(slices.Select(s=>new SpriteNameFileIdPair(s.name,s.spriteID)));provider.Apply();importer.SaveAndReimport();
            sprites=AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().ToArray();
        }
        public static void Apply()
        {
            Slice();font=Resources.Load<FloodEconomyVisuals3D>("FloodEconomyVisuals").font;
            const string path="Assets/FloodFill/Prefabs/UI/Economy/AchievementRewardPopup.prefab";var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                if(root.GetComponent<FloodAchievementRewardPopup3D>()==null)
                {
                var p=Find<RectTransform>(root.transform,"Panel");Place(p,0,0,1000,1280);var bg=p.GetComponent<Image>();bg.sprite=S("Panel");bg.type=Image.Type.Sliced;bg.pixelsPerUnitMultiplier=3;bg.color=Color.white;
                var popup=root.GetComponent<FloodAchievementRewardPopup3D>()??root.AddComponent<FloodAchievementRewardPopup3D>();popup.filledStar=S("FilledStar");popup.emptyStar=S("EmptyStar");popup.tiers=new Button[3];popup.tierStates=new FloodFillUIState3D[3];
                var heading=Find<TMP_Text>(p,"Heading");Place(heading,0,535,760,60);heading.fontSize=37;
                I("HeadingLineLeft",p,"GlowLine",-425,535,75,8);I("HeadingLineRight",p,"GlowLine",425,535,75,8);
                var icon=Find<Image>(p,"AchievementIcon");Place(icon,-310,365,210,210);
                var name=Find<TMP_Text>(p,"AchievementName");Place(name,135,410,610,90);name.fontSize=48;name.alignment=TextAlignmentOptions.Left;
                var description=Find<TMP_Text>(p,"Description");Place(description,135,315,610,130);description.fontSize=28;description.alignment=TextAlignmentOptions.Left;description.color=new Color(.68f,.8f,.95f);description.fontStyle=FontStyles.Normal;
                var connector=I("TierConnector",p,"Line",0,175,360,6);connector.transform.SetAsFirstSibling();
                popup.tierConnectorFill=I("TierConnector Fill",connector.transform,"GlowLine",0,0,360,6);
                popup.tierConnectorFill.type=Image.Type.Filled;popup.tierConnectorFill.fillMethod=Image.FillMethod.Horizontal;popup.tierConnectorFill.fillOrigin=0;popup.tierConnectorFill.fillAmount=0;
                for(int i=0;i<3;i++)
                {
                    var tile=I("TierTile"+i,p,"StarNormal",(i-1)*180,175,110,110);tile.raycastTarget=true;tile.preserveAspect=true;
                    var state=tile.gameObject.AddComponent<FloodFillUIState3D>();state.normalSprite=S("StarNormal");state.selectedSprite=S("StarSelected");state.normalSize=state.selectedSize=new Vector2(110,110);popup.tierStates[i]=state;
                    var button=tile.gameObject.AddComponent<Button>();button.targetGraphic=tile;button.transition=Selectable.Transition.None;popup.tiers[i]=button;
                    var star=Find<Image>(p,"Star"+i);star.transform.SetParent(tile.transform,false);Place(star,0,0,68,68);star.sprite=S("EmptyStar");star.preserveAspect=true;
                }
                var tier=Find<TMP_Text>(p,"Tier");var badge=I("TierBadge",p,"TierBadge",0,65,430,64);tier.transform.SetParent(badge.transform,false);Place(tier,0,0,400,60);tier.fontSize=28;
                var rewardsBg=I("RewardsPanel",p,"RewardsPanel",0,-185,880,390);rewardsBg.transform.SetAsFirstSibling();rewardsBg.type=Image.Type.Sliced;rewardsBg.pixelsPerUnitMultiplier=3;
                var rewardsHeading=Find<TMP_Text>(p,"RewardsHeading");Place(rewardsHeading,0,-35,400,65);rewardsHeading.fontSize=42;
                I("RewardsLineLeft",p,"GlowLine",-270,-35,160,7);I("RewardsLineRight",p,"GlowLine",270,-35,160,7);
                var container=Find<RectTransform>(p,"Rewards");container.SetAsLastSibling();Place(container,0,-215,820,300);var fit=container.GetComponent<ContentSizeFitter>();if(fit!=null)UnityEngine.Object.DestroyImmediate(fit);
                var grid=container.GetComponent<GridLayoutGroup>();grid.cellSize=new Vector2(220,240);grid.spacing=new Vector2(20,12);grid.childAlignment=TextAnchor.MiddleCenter;
                var cards=container.GetComponentsInChildren<FloodEconomyRewardCard3D>(true);popup.rewardLabels=new TMP_Text[7];
                for(int i=0;i<cards.Length;i++)
                {
                    PrefabUtility.UnpackPrefabInstance(cards[i].gameObject,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                    var card=cards[i];var image=card.GetComponent<Image>();image.sprite=S("RewardCard");image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=3;image.color=Color.white;
                    popup.rewardLabels[i]=T("RewardName",card.transform,"COINS",0,-85,210,35,22);
                }
                var feedback=Find<TMP_Text>(p,"Feedback");Place(feedback,0,-410,800,55);feedback.fontSize=24;
                var claim=Find<Button>(p,"Claim");Place(claim,0,-505,850,140);claim.GetComponent<Image>().sprite=S("ClaimButton");claim.GetComponent<Image>().type=Image.Type.Simple;
                var text=claim.GetComponentInChildren<TMP_Text>();Place(text,50,0,700,100);text.text="CLAIM REWARDS";text.fontSize=40;I("GiftIcon",claim.transform,"GiftIcon",-310,0,65,65);
                var close=Find<Button>(p,"Close");Place(close,435,565,86,86);close.GetComponent<Image>().sprite=S("StarNormal");close.GetComponent<Image>().type=Image.Type.Simple;
                foreach(var label in close.GetComponentsInChildren<TMP_Text>(true))UnityEngine.Object.DestroyImmediate(label.gameObject);
                I("CloseIcon",close.transform,"CloseIcon",0,0,44,44);
                root.SetActive(false);PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                var view=root.GetComponent<FloodAchievementRewardPopup3D>();
                if(view.tierConnectorFill==null)view.tierConnectorFill=root.GetComponentsInChildren<Image>(true).FirstOrDefault(i=>i.name=="TierConnector Fill");
                var panel=Find<RectTransform>(root.transform,"Panel");Place(Find<Button>(panel,"Close"),435,590,86,86);
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            const string controllerPath="Assets/FloodFill/Prefabs/UI/Economy/EconomyUI.prefab";
            var controllerRoot=PrefabUtility.LoadPrefabContents(controllerPath);
            try
            {
                var controller=controllerRoot.GetComponent<FloodEconomyUI3D>();var popup=controllerRoot.GetComponentInChildren<FloodAchievementRewardPopup3D>(true);
                var r=popup.transform;controller.rewardPopup=popup.gameObject;controller.rewardPanel=Find<RectTransform>(r,"Panel");controller.achievementName=Find<TMP_Text>(r,"AchievementName");controller.achievementDescription=Find<TMP_Text>(r,"Description");controller.completedTier=Find<TMP_Text>(r,"Tier");controller.achievementIcon=Find<Image>(r,"AchievementIcon");controller.achievementStars=Enumerable.Range(0,3).Select(i=>Find<Image>(r,"Star"+i)).ToArray();controller.rewardCards=r.GetComponentsInChildren<FloodEconomyRewardCard3D>(true);controller.claim=Find<Button>(r,"Claim");controller.closeReward=Find<Button>(r,"Close");controller.claimFeedback=Find<TMP_Text>(r,"Feedback");
                PrefabUtility.SaveAsPrefabAsset(controllerRoot,controllerPath);
            }
            finally{PrefabUtility.UnloadPrefabContents(controllerRoot);}
            RemoveDetails();AssetDatabase.SaveAssets();
        }
        private static void RemoveDetails()
        {
            const string path="Assets/FloodFill/Prefabs/UI/Achievements/AchievementScreen.prefab";var root=PrefabUtility.LoadPrefabContents(path);
            try
            {
                foreach(var t in root.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="AchievementDetail").ToArray())UnityEngine.Object.DestroyImmediate(t.gameObject);
                PrefabUtility.SaveAsPrefabAsset(root,path);
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            var settings=Resources.Load<FloodAchievementSettings>("FloodAchievements");EditorUtility.SetDirty(settings);
            AssetDatabase.DeleteAsset("Assets/FloodFill/Prefabs/UI/Achievements/AchievementDetail.prefab");
        }
        public static void ApplyBatch(){Apply();EditorApplication.Exit(0);}
    }
}
