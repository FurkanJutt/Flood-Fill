using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Achievements;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace FloodFill.RemoteServices.Messaging.Editor
{
    public static class MessagingSetup
    {
        const string Root="Assets/FloodFill/Firebase/Messaging/",UI="Assets/FloodFill/Prefabs/UI/";
        static void Place(Transform t,float y,float width,float height)
        {var r=(RectTransform)t;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,.5f);r.anchoredPosition=new Vector2(0,y);r.sizeDelta=new Vector2(width,height);r.localScale=Vector3.one;}
        static TMP_Text Text(TMP_Text source,Transform parent,string name,string value,float y,float height)
        {var t=UnityEngine.Object.Instantiate(source,parent,false);t.name=name;t.text=value;t.richText=false;t.fontSize=28;t.alignment=TextAlignmentOptions.Center;t.enableAutoSizing=false;t.raycastTarget=false;Place(t.transform,y,715,height);return t;}
        static Button Button(Button source,Transform parent,string name,string value,float y,UnityAction action)
        {
            var b=UnityEngine.Object.Instantiate(source,parent,false);b.name=name;
            foreach(var binding in b.GetComponentsInChildren<UIActionBinding>(true))UnityEngine.Object.DestroyImmediate(binding);
            b.onClick=new Button.ButtonClickedEvent();UnityEventTools.AddPersistentListener(b.onClick,action);Place(b.transform,y,715,88);
            var label=b.GetComponentInChildren<TMP_Text>(true);label.text=value;label.richText=false;label.fontSize=26;Place(label.transform,0,680,70);return b;
        }
        public static void InstallBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable authoring project required.");
            var config=FirebaseConfiguration.Asset;config.messagingEnabled=config.notificationPermissionRequestEnabled=config.foregroundNotificationDisplayEnabled=true;EditorUtility.SetDirty(config);
            var serviceObject=new GameObject("FirebaseMessagingService");serviceObject.AddComponent<MessagingService>().configuration=config;
            PrefabUtility.SaveAsPrefabAsset(serviceObject,Root+"Resources/FirebaseMessagingService.prefab");UnityEngine.Object.DestroyImmediate(serviceObject);

            var original=AssetDatabase.LoadAssetAtPath<GameObject>(UI+"Achievements/AchievementNotification.prefab");
            var notice=UnityEngine.Object.Instantiate(original);notice.name="MessagingNotification";
            var old=notice.GetComponent<AchievementNotifications>();
            var view=notice.AddComponent<MessagingNotificationView>();view.panel=old.panel;view.title=old.title;view.body=old.body;
            view.title.text="FLOOD FILL";view.body.text="Notification message";view.title.richText=view.body.richText=false;
            view.title.overflowMode=view.body.overflowMode=TextOverflowModes.Ellipsis;view.title.maxVisibleLines=1;view.body.maxVisibleLines=2;
            old.icon.gameObject.SetActive(false);foreach(var star in old.stars)star.gameObject.SetActive(false);
            UnityEngine.Object.DestroyImmediate(old);var overlay=notice.GetComponent<Canvas>()??notice.AddComponent<Canvas>();overlay.overrideSorting=true;overlay.sortingOrder=32766;
            PrefabUtility.SaveAsPrefabAsset(notice,Root+"Prefabs/MessagingNotification.prefab");UnityEngine.Object.DestroyImmediate(notice);

            var settings=PrefabUtility.LoadPrefabContents(UI+"Settings.prefab");
            try{ConfigureSettings(settings);PrefabUtility.SaveAsPrefabAsset(settings,UI+"Settings.prefab");}finally{PrefabUtility.UnloadPrefabContents(settings);}
            var canvas=PrefabUtility.LoadPrefabContents(UI+"FloodFillCanvas.prefab");
            try
            {
                var safe=canvas.transform.Find("SafeArea");
                if(canvas.GetComponentInChildren<MessagingNotificationView>(true)==null)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Prefabs/MessagingNotification.prefab"),safe);
                ConfigureSettings(canvas.GetComponentInChildren<SettingsPanel>(true).gameObject);
                var dev=canvas.GetComponentInChildren<FirebaseDevelopment>(true);
                dev.diagnostics.rectTransform.sizeDelta=new Vector2(dev.diagnostics.rectTransform.sizeDelta.x,1250);
                dev.diagnostics.GetComponent<LayoutElement>().preferredHeight=1250;dev.diagnostics.richText=false;
                var source=dev.GetComponentInChildren<Button>(true);
                foreach(var item in new[]{("CopyMessagingIdentifier","COPY FCM REGISTRATION ID",(UnityAction)dev.CopyMessagingIdentifier),("RetryMessaging","RETRY MESSAGING REGISTRATION",(UnityAction)dev.RetryMessaging),("PreviewMessaging","PREVIEW NOTIFICATION",(UnityAction)dev.PreviewMessaging)})
                {
                    var existing=dev.transform.Find(item.Item1);
                    if(existing==null){var b=Button(source,dev.transform,item.Item1,item.Item2,0,item.Item3);var layout=b.GetComponent<LayoutElement>()??b.gameObject.AddComponent<LayoutElement>();layout.preferredHeight=85;Place(b.transform,0,1000,85);}
                    else existing.GetComponentInChildren<TMP_Text>(true).text=item.Item2;
                }
                PrefabUtility.SaveAsPrefabAsset(canvas,UI+"FloodFillCanvas.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(canvas);}
            AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
        public static void FinalizePresentationBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Disposable project required.");
            var root=PrefabUtility.LoadPrefabContents(Root+"Prefabs/MessagingNotification.prefab");
            try
            {
                var view=root.GetComponent<MessagingNotificationView>();view.title.overflowMode=view.body.overflowMode=TextOverflowModes.Ellipsis;
                view.title.maxVisibleLines=1;view.body.maxVisibleLines=2;PrefabUtility.SaveAsPrefabAsset(root,Root+"Prefabs/MessagingNotification.prefab");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            FloodFill.EditorTools.SettingsPanelSetup.RenderSettingsPagesBatch();
        }
        static void ConfigureSettings(GameObject root)
        {
            var settings=root.GetComponent<SettingsPanel>();
            if(settings.notificationsPage==null)
            {
                var page=new GameObject("NotificationsPage",typeof(RectTransform),typeof(CanvasGroup));page.layer=5;page.transform.SetParent(settings.generalPage.parent,false);Place(page.transform,0,820,1100);settings.notificationsPage=(RectTransform)page.transform;
                var view=page.AddComponent<NotificationSettingsPage>();
                var source=settings.cloudPage.GetComponent<FloodFill.CloudSave.CloudSettingsPage>();
                view.status=Text(source.status,page.transform,"NotificationStatus","ANDROID NOTIFICATION PERMISSION\nChecking system settings",240,350);
                view.enable=Button(source.sync,page.transform,"EnableNotifications","ENABLE NOTIFICATIONS",-30,view.Enable);
                view.manage=Button(source.retry,page.transform,"ManageNotifications","OPEN ANDROID NOTIFICATION SETTINGS",-170,view.Manage);
                var info=Text(source.status,page.transform,"NotificationExplanation","Notifications are optional. If permission was denied, enable it in Android settings. You can continue playing offline.",-365,170);info.fontSize=25;
                settings.notificationsRows=new[]{view.status.rectTransform,(RectTransform)view.enable.transform,(RectTransform)view.manage.transform,info.rectTransform};
                page.SetActive(false);
            }
            var entry=settings.generalPage.Find("NotificationsButton");
            if(entry==null)
            {
                var source=settings.generalRows.Select(r=>r.GetComponent<Button>()).First(b=>b!=null);
                var button=Button(source,settings.generalPage,"NotificationsButton","NOTIFICATIONS",0,settings.OpenNotifications);
                foreach(var icon in button.GetComponentsInChildren<Image>(true))if(icon!=button.targetGraphic&&!icon.name.Contains("Arrow"))icon.gameObject.SetActive(false);
                var rows=settings.generalRows.ToList();int index=rows.FindIndex(r=>r.name.Contains("Privacy")||r.GetComponent<UIActionBinding>()?.action==UIAction.PrivacyOptions);rows.Insert(index<0?rows.Count:index,(RectTransform)button.transform);settings.generalRows=rows.ToArray();
            }
            else if(!settings.generalRows.Contains((RectTransform)entry))settings.generalRows=settings.generalRows.Concat(new[]{(RectTransform)entry}).ToArray();
            // The existing Development Tools entry uses a bottom anchor and was
            // serialized between navigation rows. Keep its visual place at the end.
            settings.generalRows=settings.generalRows.Where(r=>r.GetComponent<UIActionBinding>()?.action!=UIAction.DevelopmentTools)
                .Concat(settings.generalRows.Where(r=>r.GetComponent<UIActionBinding>()?.action==UIAction.DevelopmentTools)).ToArray();
            float top=470;
            foreach(var row in settings.generalRows)
            {
                float height=row.name=="ApplicationUpdatesSection"?200:row.GetComponent<Button>()!=null?88:80;
                row.anchorMin=row.anchorMax=row.pivot=new Vector2(.5f,.5f);
                row.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,height);
                if(row.name=="ApplicationUpdatesSection")
                {
                    var texts=row.GetComponentsInChildren<TMP_Text>(true).Where(t=>t.GetComponentInParent<Button>()==null).ToArray();
                    for(int i=0;i<texts.Length;i++)Place(texts[i].transform,70-i*45,715,45);
                    foreach(var button in row.GetComponentsInChildren<Button>(true))Place(button.transform,-65,715,88);
                }
                var p=row.anchoredPosition;p.y=top-height*.5f;row.anchoredPosition=p;top-=height+12;
            }
            Debug.Log("[Messaging Setup] Settings rows="+settings.generalRows.Length+" bottom="+top+" cardHeight="+((RectTransform)settings.generalPage.parent).rect.height);
            root.GetComponent<PromptMotion>().componentGroups=settings.generalRows.Select(r=>new PromptMotion.ComponentGroup{label=r.name,elements=new Transform[]{r}}).ToArray();
        }
    }
}
