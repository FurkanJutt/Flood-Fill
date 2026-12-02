using System;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Economy;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    /// <summary>Authors a separate rewards-only popup from the existing claim popup artwork.</summary>
    public static class FloodRewardsSummarySetup3D
    {
        const string Folder="Assets/FloodFill/Prefabs/UI/Economy/";
        static T Find<T>(Transform root,string name)where T:Component=>root.GetComponentsInChildren<Transform>(true).First(t=>t.name==name).GetComponent<T>();
        static void Place(Component c,float x,float y,float w,float h)
        {var r=(RectTransform)c.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);r.localScale=Vector3.one;}
        static Image Image(string name,Transform parent,Image source,float x,float y,float w,float h)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));go.layer=5;go.transform.SetParent(parent,false);var image=go.GetComponent<Image>();image.sprite=source.sprite;image.color=source.color;image.type=source.type;image.pixelsPerUnitMultiplier=source.pixelsPerUnitMultiplier;image.raycastTarget=false;Place(image,x,y,w,h);return image;
        }
        static TMP_Text Text(string name,Transform parent,string value,TMP_FontAsset font,float x,float y,float w,float h,int size)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI));go.layer=5;go.transform.SetParent(parent,false);var text=go.GetComponent<TMP_Text>();text.text=value;text.font=font;text.fontSize=size;text.fontStyle=FontStyles.Bold;text.alignment=TextAlignmentOptions.Center;text.raycastTarget=false;Place(text,x,y,w,h);return text;
        }
        static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
        public static void ApplyBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Use an isolated /tmp project for prefab authoring.");
            var source=PrefabUtility.LoadPrefabContents(Folder+"AchievementRewardPopup.prefab");
            try
            {
                if(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"AchievementRewardsSummary.prefab")==null)
                {
                    var root=new GameObject("AchievementRewardsSummary",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(FloodAchievementRewardsSummary3D));root.layer=5;
                    try
                    {
                        Stretch((RectTransform)root.transform);var backdrop=root.GetComponent<Image>();backdrop.color=new Color(.005f,.015f,.035f,.85f);backdrop.raycastTarget=true;
                        var content=new GameObject("Content",typeof(RectTransform),typeof(FloodFillUIFit3D));content.layer=5;content.transform.SetParent(root.transform,false);Place(content.GetComponent<RectTransform>(),0,0,1080,1840);
                        var panel=Image("Panel",content.transform,Find<Image>(source.transform,"Panel"),0,0,950,1320);panel.raycastTarget=true;
                        var view=root.GetComponent<FloodAchievementRewardsSummary3D>();view.panel=panel.rectTransform;
                        var font=Find<TMP_Text>(source.transform,"AchievementName").font;
                        Text("Heading",panel.transform,"AVAILABLE REWARDS",font,0,510,710,75,40);
                        Image("HeadingLineLeft",panel.transform,Find<Image>(source.transform,"HeadingLineLeft"),-360,510,90,8);
                        Image("HeadingLineRight",panel.transform,Find<Image>(source.transform,"HeadingLineRight"),360,510,90,8);
                        Image("RewardsPanel",panel.transform,Find<Image>(source.transform,"RewardsPanel"),0,-10,880,900);
                        var rewards=new GameObject("Rewards",typeof(RectTransform),typeof(GridLayoutGroup));rewards.layer=5;rewards.transform.SetParent(panel.transform,false);Place(rewards.GetComponent<RectTransform>(),0,-10,830,800);
                        var grid=rewards.GetComponent<GridLayoutGroup>();grid.cellSize=new Vector2(240,240);grid.spacing=new Vector2(25,22);grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;grid.constraintCount=3;grid.childAlignment=TextAnchor.MiddleCenter;
                        var template=source.GetComponentInChildren<FloodEconomyRewardCard3D>(true);view.cards=new FloodEconomyRewardCard3D[7];
                        for(int i=0;i<7;i++){var card=UnityEngine.Object.Instantiate(template,rewards.transform);card.name="RewardSlot"+i;card.transform.localScale=Vector3.one;card.gameObject.SetActive(true);view.cards[i]=card;}
                        view.empty=Text("Empty",panel.transform,"No rewards available to claim.",font,0,0,800,120,32);view.empty.gameObject.SetActive(false);
                        view.feedback=Text("Feedback",panel.transform,"",font,0,-470,830,65,24);
                        view.claimAll=UnityEngine.Object.Instantiate(Find<Button>(source.transform,"Claim"),panel.transform);view.claimAll.name="ClaimAll";view.claimAll.onClick=new Button.ButtonClickedEvent();Place(view.claimAll,0,-555,850,140);view.claimAll.GetComponentInChildren<TMP_Text>(true).text="CLAIM ALL REWARDS";
                        view.close=UnityEngine.Object.Instantiate(Find<Button>(source.transform,"Close"),panel.transform);view.close.name="Close";view.close.onClick=new Button.ButtonClickedEvent();Place(view.close,430,585,86,86);
                        root.SetActive(false);PrefabUtility.SaveAsPrefabAsset(root,Folder+"AchievementRewardsSummary.prefab");
                    }
                    finally{UnityEngine.Object.DestroyImmediate(root);}
                }
            }
            finally{PrefabUtility.UnloadPrefabContents(source);}
            var economy=PrefabUtility.LoadPrefabContents(Folder+"EconomyUI.prefab");
            try
            {
                var controller=economy.GetComponent<FloodEconomyUI3D>();
                if(controller.rewardsSummary==null)
                {
                    var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder+"AchievementRewardsSummary.prefab"),economy.transform);
                    controller.rewardsSummary=instance.GetComponent<FloodAchievementRewardsSummary3D>();Stretch((RectTransform)instance.transform);instance.SetActive(false);
                    PrefabUtility.SaveAsPrefabAsset(economy,Folder+"EconomyUI.prefab");
                }
            }
            finally{PrefabUtility.UnloadPrefabContents(economy);}
            EditorApplication.Exit(0);
        }
    }
}
