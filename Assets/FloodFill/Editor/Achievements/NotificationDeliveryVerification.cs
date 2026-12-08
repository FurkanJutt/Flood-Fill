using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Tutorial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace FloodFill.EditorTools
{
public static class NotificationDeliveryVerification
{
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static int checks;static bool ran;static double deadline;static string profile;
    static void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
    static void Set(object target,string field,object value)=>target.GetType().GetField(field,Flags).SetValue(target,value);
    static void TickNotification(AchievementNotifications view)=>typeof(AchievementNotifications).GetMethod("Update",Flags).Invoke(view,null);
    public static void BeginBatch()
    {
        if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required");
        profile=Path.Combine(ProfilePaths.TestBase,"notifications-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(profile);ProfilePaths.SetEditorTestRoot(profile);PowerUpInventory.ResetCacheForVerification();
        TutorialStartup.Store(new TutorialProfile{completed=true,migrated=true});
        EditorSceneManager.playModeStartScene=null;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        deadline=EditorApplication.timeSinceStartup+90;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
    }
    static AchievementNotifications Spawn(Transform parent)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FloodFill/Prefabs/UI/Achievements/AchievementNotification.prefab");
        var view=UnityEngine.Object.Instantiate(prefab,parent).GetComponent<AchievementNotifications>();view.Initialize();return view;
    }
    static void Tick()
    {
        try
        {
            if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Timeout entering isolated notification fixture");
            if(!Application.isPlaying||ran)return;ran=true;
            var root=new GameObject("Notification test host",typeof(RectTransform),typeof(Canvas));root.SetActive(false);
            var ui=root.AddComponent<MobileUI>();ui.enabled=false;Set(ui,"built",true);
            var menu=new GameObject("MainMenu");menu.transform.SetParent(root.transform);menu.SetActive(false);Set(ui,"menu",menu);
            var victoryObject=new GameObject("Victory");victoryObject.transform.SetParent(root.transform);victoryObject.SetActive(false);
            var victory=victoryObject.AddComponent<VictoryPopup>();victory.enabled=false;Set(ui,"victoryPopup",victory);
            root.SetActive(true);
            var service=AchievementService.Instance;Check(service.Ready,"Achievement service ready in disposable profile");
            service.settings.maximumQueuedNotifications=1;service.settings.notificationDuration=100;
            var tiers=service.Engine.Catalog.achievements.Where(d=>d.enabled&&!d.hidden).SelectMany(d=>d.tiers.Select(t=>new AchievementUnlock(d,t))).Take(3).ToArray();
            foreach(var tier in tiers){var p=service.Engine.Progress(tier.definition,tier.tier);p.completed=true;p.seen=false;}
            service.EconomyRewardsChanged();
            var pendingDisk=new AchievementPersistence(Path.Combine(ProfilePaths.PersistentPath,Path.GetFileName(service.settings.saveFileName))).Load();
            Check(tiers.All(t=>pendingDisk.tiers.Single(p=>p.tierId==t.tier.id).completed&&!pendingDisk.tiers.Single(p=>p.tierId==t.tier.id).seen),"Unseen unlocks are durable before any banner is shown");
            var view=Spawn(root.transform);
            TickNotification(view);Check(!view.panel.gameObject.activeSelf,"No achievement banner during gameplay/other screens");
            view.Preview();Check(!view.panel.gameObject.activeSelf,"Editor preview also respects gameplay suppression");
            menu.SetActive(true);Time.timeScale=0;TickNotification(view);Check(!view.panel.gameObject.activeSelf,"Startup reveal cannot consume unseen notifications behind its curtain");Time.timeScale=1;menu.SetActive(false);
            LevelProgression.Notify("Deferred content test");TickNotification(view);Check(!view.panel.gameObject.activeSelf,"Content request also stays hidden during gameplay");
            victoryObject.SetActive(true);TickNotification(view);Check(view.panel.gameObject.activeSelf&&view.body.text=="Deferred content test","Content banner appears on victory");
            view.DeferForNavigation();victoryObject.SetActive(false);TickNotification(view);Check(!view.panel.gameObject.activeSelf,"Next-level navigation instantly hides active banner");
            Check(PlayerPrefs.GetString(ProfilePaths.Key("FloodFill.Notifications.PendingMessages.v1")).Contains("Deferred content test"),"Interrupted content remains durable");
            UnityEngine.Object.DestroyImmediate(view.gameObject);view=Spawn(root.transform);TickNotification(view);Check(!view.panel.gameObject.activeSelf,"Restored queue stays hidden during gameplay");
            menu.SetActive(true);TickNotification(view);Check(view.panel.gameObject.activeSelf&&view.body.text=="Deferred content test","Unseen content restores on the next main menu");
            view.DismissCurrent();Check(!PlayerPrefs.GetString(ProfilePaths.Key("FloodFill.Notifications.PendingMessages.v1")).Contains("Deferred content test"),"Dismissed content is acknowledged durably");
            TickNotification(view);Check(view.panel.gameObject.activeSelf,"Unseen achievement restores on menu");
            var shown=(AchievementUnlock?)typeof(AchievementNotifications).GetField("currentUnlock",Flags).GetValue(view);Check(shown.HasValue,"Achievement is the active banner");
            view.DeferForNavigation();menu.SetActive(false);TickNotification(view);Check(!service.Engine.Progress(shown.Value.definition,shown.Value.tier).seen,"Navigating away does not acknowledge the interrupted achievement");
            UnityEngine.Object.DestroyImmediate(view.gameObject);view=Spawn(root.transform);menu.SetActive(true);
            for(int i=0;i<3;i++){TickNotification(view);Check(view.panel.gameObject.activeSelf,"Bounded queue refills unseen tier "+i);view.DismissCurrent();}
            Check(tiers.All(t=>service.Engine.Progress(t.definition,t.tier).seen),"All tiers acknowledged without dropping overflow");
            TickNotification(view);Check(!view.panel.gameObject.activeSelf,"Acknowledged tiers do not replay");
            var disk=new AchievementPersistence(Path.Combine(ProfilePaths.PersistentPath,Path.GetFileName(service.settings.saveFileName))).Load();
            Check(tiers.All(t=>disk.tiers.Single(p=>p.tierId==t.tier.id).seen),"Acknowledgements survive a cold disk reload");
            File.WriteAllText("/tmp/FloodNotificationDelivery.txt","PASS: "+checks+" checks. Gameplay suppression, victory delivery, interrupted banners, durable menu restore, bounded queue refill and disk acknowledgements.");
            EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
        }
        catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodNotificationDelivery.txt","FAIL after "+checks+": "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
    }
}

}
