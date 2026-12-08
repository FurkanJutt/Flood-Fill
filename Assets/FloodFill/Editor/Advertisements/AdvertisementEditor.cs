using FloodFill.ThreeD;
using FloodFill.ThreeD.Advertisements;
using UnityEditor;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class AdvertisementEditor
    {
        static AdvertisementConfiguration config;
        public static void Draw()
        {
            config=config!=null?config:AdvertisementConfiguration.Asset;
            if(config==null){EditorGUILayout.HelpBox("Advertisement configuration is missing.",MessageType.Error);return;}
            var serialized=new SerializedObject(config);serialized.Update();
            var property=serialized.GetIterator();bool children=true;
            while(property.NextVisible(children))
            {
                children=false;if(property.name=="m_Script")continue;
                if(property.name=="regularRewardQuantity"||property.name=="regularDailyLimits")
                {
                    EditorGUILayout.LabelField(property.name=="regularRewardQuantity"?"Regular Reward Quantities":"Regular Daily Ad Limits",EditorStyles.boldLabel);
                    for(int i=0;i<property.arraySize;i++)EditorGUILayout.PropertyField(property.GetArrayElementAtIndex(i),new GUIContent(((RewardPlacement)i).ToString()));
                }
                else using(new EditorGUI.DisabledScope(property.name=="excludeTutorialGameplay"))EditorGUILayout.PropertyField(property,true);
            }
            serialized.ApplyModifiedProperties();
            foreach(string error in config.Validate())EditorGUILayout.HelpBox(error,MessageType.Error);
            EditorGUILayout.HelpBox("Test Ads is independent of Development Build. Production requests require BOTH Production Ads mode and Production Ready. Tutorials are always excluded from interstitials. The attempt counter is session-only.",MessageType.Info);
            using(new EditorGUI.DisabledScope(config.Validate().Count>0))if(GUILayout.Button("Save Advertisement Settings")){EditorUtility.SetDirty(config);AssetDatabase.SaveAssets();}
            var service=AdvertisementService.Instance;
            if(service==null)return;
            EditorGUILayout.HelpBox(service.Diagnostics(),MessageType.None);
            using(new EditorGUI.DisabledScope(!service.DeveloperTestingAllowed))
            {
                EditorGUILayout.HelpBox("Editor Play Mode uses Google SDK mock prefabs and isolated simulated consent. No production ads or native UMP forms are requested. Close/Cancel before earning gives no reward. Simulate Failure tests display errors. Earned rewards use your current profile and daily limits.",MessageType.Info);
                using(new EditorGUI.DisabledScope(service.FullScreenActive))
                {
                    if(GUILayout.Button("Editor Consent: Allow"))service.EditorSetConsent(true);
                    if(GUILayout.Button("Editor Consent: Block"))service.EditorSetConsent(false);
                    if(GUILayout.Button("Editor: Fail Next Load"))service.EditorFailNextLoad();
                    if(GUILayout.Button("Editor: Fail Next Display"))service.EditorFailNextDisplay();
                }
                if(GUILayout.Button("Reload Test Advertisements"))service.DeveloperReload();
                if(GUILayout.Button("Reset Daily Advertisement Counters"))service.DeveloperResetCounters(false);
                if(GUILayout.Button("Reset Solver Advertisement Progress"))service.DeveloperResetCounters(true);
                if(GUILayout.Button("Reset Session Interstitial Counter"))service.DeveloperResetInterstitial();
                if(GUILayout.Button("Reset UMP Consent for Testing"))service.DeveloperResetConsent();
                var ui=Object.FindAnyObjectByType<MobileUI>();
                for(int i=0;i<5;i++)if(GUILayout.Button("Test Rewarded: "+(RewardPlacement)i))service.DeveloperShowRewarded(i,ui);
                if(GUILayout.Button("Test Interstitial"))service.DeveloperTestInterstitial(ui);
                if(GUILayout.Button("Open Privacy Options"))service.ShowPrivacyOptions(ui);
            }
        }
    }
}
