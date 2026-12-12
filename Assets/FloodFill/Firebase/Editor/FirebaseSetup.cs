using System;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Economy;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
namespace FloodFill.RemoteServices.Editor
{
    public static class FirebaseSetup
    {
        const string Root="Assets/FloodFill/Firebase/",UI="Assets/FloodFill/Prefabs/UI/";
        static TMP_Text label;static Button primary,secondary;static GameObject template;static EconomyRewardCard reward;
        static RectTransform Place(Transform t,float x,float y,float w,float h)
        {var r=(RectTransform)t;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(x,y);r.sizeDelta=new Vector2(w,h);r.localScale=Vector3.one;return r;}
        static void Strip(GameObject root){foreach(var binding in root.GetComponentsInChildren<UIActionBinding>(true))UnityEngine.Object.DestroyImmediate(binding);}
        static TMP_Text Text(Transform parent,string name,string value,float x,float y,float w,float h,int font=28)
        {var t=UnityEngine.Object.Instantiate(label,parent,false);t.name=name;t.text=value;t.fontSize=font;t.enableAutoSizing=false;t.richText=false;t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;Place(t.transform,x,y,w,h);return t;}
        static Button Button(Transform parent,string name,string title,float x,float y,float w,UnityAction action,bool cyan=false)
        {
            var b=UnityEngine.Object.Instantiate(cyan?primary:secondary,parent,false);b.name=name;Strip(b.gameObject);b.onClick=new Button.ButtonClickedEvent();Place(b.transform,x,y,w,85);
            foreach(var image in b.GetComponentsInChildren<Image>(true))if(image!=b.targetGraphic)UnityEngine.Object.DestroyImmediate(image.gameObject);
            var text=b.GetComponentInChildren<TMP_Text>(true);text.text=title;text.fontSize=26;text.enableAutoSizing=false;Place(text.transform,0,0,w-20,70);if(action!=null)UnityEventTools.AddPersistentListener(b.onClick,action);return b;
        }
        static GameObject Popup(Transform parent,string name,string title,float height,out Transform card)
        {
            var root=UnityEngine.Object.Instantiate(template,parent,false);root.name=name;Strip(root);card=root.transform.Find("Content/Card");Place(card,0,0,820,height);
            foreach(var button in card.GetComponentsInChildren<Button>(true))UnityEngine.Object.DestroyImmediate(button.gameObject);
            foreach(var text in card.GetComponentsInChildren<TMP_Text>(true))UnityEngine.Object.DestroyImmediate(text.gameObject);
            Text(card,"Title",title,0,height/2-75,740,70,36);
            var motion=root.GetComponent<PromptMotion>();motion.card=(RectTransform)card;motion.componentGroups=Array.Empty<PromptMotion.ComponentGroup>();motion.buttonElements=Array.Empty<Transform>();root.SetActive(false);return root;
        }
        static RewardInboxRow Row()
        {
            var root=new GameObject("RewardInboxRow",typeof(RectTransform),typeof(Image),typeof(LayoutElement));root.layer=5;Place(root.transform,0,0,715,425);
            root.GetComponent<Image>().sprite=Resources.Load<EconomyVisuals>("FloodEconomyVisuals").panel;root.GetComponent<Image>().type=Image.Type.Sliced;root.GetComponent<LayoutElement>().preferredHeight=425;
            var row=root.AddComponent<RewardInboxRow>();row.title=Text(root.transform,"Title","A gift for you",0,165,670,55,30);row.message=Text(root.transform,"Message","Thank you for playing Flood Fill!",0,95,660,85,24);row.message.overflowMode=TextOverflowModes.Ellipsis;row.title.overflowMode=TextOverflowModes.Ellipsis;
            row.expiry=Text(root.transform,"Expiration","",0,-115,660,45,21);row.claim=Button(root.transform,"Claim","CLAIM",0,-170,360,null,true);
            row.icons=new EconomyRewardCard[7];var visuals=Resources.Load<EconomyVisuals>("FloodEconomyVisuals");
            for(int i=0;i<7;i++)
            {
                var icon=UnityEngine.Object.Instantiate(reward,root.transform,false);icon.name="Reward"+i;Place(icon.transform,(i-3)*94,-25,86,120);
                icon.icon.sprite=visuals.Icon(i);Place(icon.icon.transform,0,23,48,48);icon.quantity.fontSize=18;icon.quantity.enableAutoSizing=true;icon.quantity.fontSizeMin=10;icon.quantity.fontSizeMax=18;Place(icon.quantity.transform,0,-20,80,35);
                if(icon.RewardLabel!=null){icon.RewardLabel.fontSize=11;Place(icon.RewardLabel.transform,0,-45,80,26);}icon.gameObject.SetActive(false);row.icons[i]=icon;
            }
            var prefab=PrefabUtility.SaveAsPrefabAsset(root,Root+"Prefabs/RewardInboxRow.prefab");UnityEngine.Object.DestroyImmediate(root);return prefab.GetComponent<RewardInboxRow>();
        }
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable authoring project required.");
            template=AssetDatabase.LoadAssetAtPath<GameObject>(UI+"HomeConfirmation.prefab");primary=template.GetComponentsInChildren<Button>(true).First(b=>b.name=="CONFIRMButton");secondary=template.GetComponentsInChildren<Button>(true).First(b=>b.name=="BACKButton");label=template.GetComponentsInChildren<TMP_Text>(true).First(t=>t.name=="Message");reward=AssetDatabase.LoadAssetAtPath<GameObject>(UI+"Economy/RewardItemCard.prefab").GetComponent<EconomyRewardCard>();
            var configuration=AssetDatabase.LoadAssetAtPath<FirebaseConfiguration>(Root+"Resources/FirebaseConfiguration.asset");if(configuration==null){configuration=ScriptableObject.CreateInstance<FirebaseConfiguration>();AssetDatabase.CreateAsset(configuration,Root+"Resources/FirebaseConfiguration.asset");}
            var service=new GameObject("FirebasePlayerService");service.AddComponent<FirebasePlayerService>().configuration=configuration;PrefabUtility.SaveAsPrefabAsset(service,Root+"Resources/FirebasePlayerService.prefab");UnityEngine.Object.DestroyImmediate(service);
            var root=new GameObject("RemoteRewards",typeof(RectTransform));root.layer=5;var stretch=(RectTransform)root.transform;stretch.anchorMin=Vector2.zero;stretch.anchorMax=Vector2.one;stretch.sizeDelta=Vector2.zero;
            var view=root.AddComponent<RewardInboxUI>();view.rowPrefab=Row();view.rewardCard=reward;
            view.inbox=Popup(root.transform,"RewardInbox","REWARD INBOX",1800,out var card);view.heading=card.Find("Title").GetComponent<TMP_Text>();view.status=Text(card,"InboxStatus","Sign in while online to view rewards.",0,735,715,120,25);
            var area=new GameObject("RewardScroll",typeof(RectTransform),typeof(ScrollRect));area.layer=5;area.transform.SetParent(card,false);Place(area.transform,0,105,735,1100);
            var viewport=new GameObject("Viewport",typeof(RectTransform),typeof(RectMask2D));viewport.layer=5;viewport.transform.SetParent(area.transform,false);var viewportRect=Place(viewport.transform,0,0,735,1100);
            var content=new GameObject("Content",typeof(RectTransform),typeof(VerticalLayoutGroup),typeof(ContentSizeFitter));content.layer=5;content.transform.SetParent(viewport.transform,false);var contentRect=(RectTransform)content.transform;contentRect.anchorMin=new Vector2(0,1);contentRect.anchorMax=Vector2.one;contentRect.pivot=new Vector2(.5f,1);contentRect.sizeDelta=new Vector2(0,0);
            var layout=content.GetComponent<VerticalLayoutGroup>();layout.padding=new RectOffset(10,10,10,30);layout.spacing=25;layout.childControlWidth=true;layout.childControlHeight=true;layout.childForceExpandHeight=false;layout.childForceExpandWidth=true;
            content.GetComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;var scroll=area.GetComponent<ScrollRect>();scroll.viewport=viewportRect;scroll.content=contentRect;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;view.list=contentRect;
            view.claimAll=Button(card,"ClaimAll","CLAIM ALL",0,-520,715,view.ClaimAll,true);view.refresh=Button(card,"Refresh","REFRESH",-185,-625,345,view.RefreshRemote);view.loadMore=Button(card,"LoadMore","LOAD MORE",185,-625,345,view.More);
            Button(card,"History","PENDING / HISTORY",0,-730,715,view.ToggleHistory);Button(card,"Back","BACK",0,-825,550,view.Back);
            view.claimPopup=Popup(root.transform,"RemoteRewardClaimPopup","YOUR REWARD",1420,out var claim);view.claimTitle=Text(claim,"RewardTitle","A gift for you",0,525,715,65,32);view.claimMessage=Text(claim,"RewardMessage","Thank you for playing!",0,405,700,150,26);
            view.claimTitle.enableAutoSizing=true;view.claimTitle.fontSizeMin=16;view.claimTitle.fontSizeMax=32;
            var messageArea=new GameObject("MessageScroll",typeof(RectTransform),typeof(ScrollRect));messageArea.layer=5;messageArea.transform.SetParent(claim,false);Place(messageArea.transform,0,405,700,150);
            var messageViewport=new GameObject("Viewport",typeof(RectTransform),typeof(RectMask2D));messageViewport.layer=5;messageViewport.transform.SetParent(messageArea.transform,false);Place(messageViewport.transform,0,0,700,150);
            view.claimMessage.transform.SetParent(messageViewport.transform,false);var messageRect=view.claimMessage.rectTransform;messageRect.anchorMin=new Vector2(0,1);messageRect.anchorMax=Vector2.one;messageRect.pivot=new Vector2(.5f,1);messageRect.anchoredPosition=Vector2.zero;messageRect.sizeDelta=new Vector2(0,150);view.claimMessage.alignment=TextAlignmentOptions.Top;view.claimMessage.raycastTarget=true;
            view.claimMessage.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var messageScroll=messageArea.GetComponent<ScrollRect>();messageScroll.viewport=(RectTransform)messageViewport.transform;messageScroll.content=messageRect;messageScroll.horizontal=false;messageScroll.movementType=ScrollRect.MovementType.Clamped;

            var grid=new GameObject("RewardIcons",typeof(RectTransform),typeof(GridLayoutGroup));grid.layer=5;grid.transform.SetParent(claim,false);Place(grid.transform,0,-15,680,670);var cells=grid.GetComponent<GridLayoutGroup>();cells.cellSize=new Vector2(200,200);cells.spacing=new Vector2(30,20);cells.constraint=GridLayoutGroup.Constraint.FixedColumnCount;cells.constraintCount=3;cells.childAlignment=TextAnchor.MiddleCenter;view.rewardIcons=grid.transform;
            view.claimConfirm=Button(claim,"Confirm","CLAIM REWARD",0,-535,715,view.ConfirmClaim,true);Button(claim,"Back","BACK",0,-640,550,view.Back);
            view.resultPopup=Popup(root.transform,"RemoteRewardResultPopup","REWARD STATUS",650,out var result);view.resultMessage=Text(result,"ResultMessage","Your rewards have been added and saved.",0,25,715,290,28);Button(result,"OK","OK",0,-225,550,view.Back,true);
            PrefabUtility.SaveAsPrefabAsset(root,Root+"Prefabs/RemoteRewards.prefab");UnityEngine.Object.DestroyImmediate(root);
            var canvas=PrefabUtility.LoadPrefabContents(UI+"FloodFillCanvas.prefab");
            try
            {
                var safe=canvas.transform.Find("SafeArea");foreach(var old in canvas.GetComponentsInChildren<RewardInboxUI>(true))UnityEngine.Object.DestroyImmediate(old.gameObject);
                var instance=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Prefabs/RemoteRewards.prefab"),safe);instance.name="RemoteRewards";var inbox=instance.GetComponent<RewardInboxUI>();
                var ui=canvas.GetComponent<MobileUI>();
                // Keep the authored Main Menu prefab and its existing button layout.
                var menu=canvas.GetComponent<MobileUI>();var serialized=new SerializedObject(menu);var mainMenu=(GameObject)serialized.FindProperty("menu").objectReferenceValue;
                var existing=mainMenu.GetComponentsInChildren<Button>(true).FirstOrDefault(b=>b.name=="RewardInboxButton");if(existing!=null)UnityEngine.Object.DestroyImmediate(existing.gameObject);
                var quit=mainMenu.GetComponentsInChildren<UIActionBinding>(true).First(b=>b.action==UIAction.Quit).GetComponent<Button>();
                var entry=Button(quit.transform.parent,"RewardInboxButton","REWARD INBOX",0,0,700,ui.OpenRewardInbox);entry.transform.SetSiblingIndex(quit.transform.GetSiblingIndex());
                var entrance=mainMenu.GetComponent<MainMenuEntrance>();if(entrance!=null)entrance.elements=(entrance.elements??Array.Empty<Transform>()).Concat(new[]{entry.transform}).ToArray();
                // Explicitly size the new authored row; the existing menu layout owns placement.
                var sizing=entry.GetComponent<LayoutElement>()??entry.gameObject.AddComponent<LayoutElement>();sizing.preferredHeight=82;sizing.preferredWidth=700;
                var badge=Text(entry.transform,"PendingIndicator","",290,0,80,65,26);badge.color=Color.cyan;badge.gameObject.SetActive(false);inbox.indicator=badge;
                var tools=safe.Find("DevelopmentTools");var toolContent=tools.GetComponentInChildren<ScrollRect>(true).content;var oldSection=toolContent.Find("FirebaseSection");if(oldSection!=null)UnityEngine.Object.DestroyImmediate(oldSection.gameObject);
                var section=new GameObject("FirebaseSection",typeof(RectTransform),typeof(VerticalLayoutGroup),typeof(ContentSizeFitter));section.layer=5;section.transform.SetParent(toolContent,false);Place(section.transform,0,0,1050,1000);var stack=section.GetComponent<VerticalLayoutGroup>();stack.spacing=20;stack.childAlignment=TextAnchor.UpperCenter;stack.childControlWidth=false;stack.childControlHeight=true;stack.childForceExpandHeight=false;section.GetComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
                var dev=section.AddComponent<FirebaseDevelopment>();dev.diagnostics=Text(section.transform,"Diagnostics","FIREBASE\nAndroid device authentication required.",0,0,1000,620,25);dev.diagnostics.alignment=TextAlignmentOptions.TopLeft;dev.diagnostics.gameObject.AddComponent<LayoutElement>().preferredHeight=620;
                foreach(var action in new[]{("RetryFirebase","RETRY FIREBASE AUTH",(UnityAction)dev.Retry),("SyncFirebase","SYNC PLAYER SUMMARY",(UnityAction)dev.Synchronize),("RefreshFirebaseRewards","REFRESH REWARD INBOX",(UnityAction)dev.RefreshInbox)})Button(section.transform,action.Item1,action.Item2,0,0,1000,action.Item3).gameObject.AddComponent<LayoutElement>().preferredHeight=85;
                PrefabUtility.SaveAsPrefabAsset(canvas,UI+"FloodFillCanvas.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(canvas);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
    }
}
