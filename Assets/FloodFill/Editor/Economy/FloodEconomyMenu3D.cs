using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using TMPro;
using UnityEditor;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public sealed class FloodEconomyMenu3D:EditorWindow
    {
        private FloodEconomyConfig3D asset;
        private Vector2 scroll;
        private string profile="",status="",importPath="";
        private TestProfile test;
        private long testCoins,testDiamonds;
        private int testKind,testAmount=1;
        private static readonly string[] Names={"Color Swap","Smart Hint","Color Blast","Undo","Auto Solver"};
        [Serializable]private sealed class TestProfile {public FloodEconomyData3D economy=new FloodEconomyData3D();public int[] stock=new int[5];}
        [Serializable]private sealed class InventoryImport {public FloodEconomyData3D economy;public int[] quantities;public int autoSolvers;}
        [MenuItem("Tools/Flood Fill/Economy Menu")]
        public static void Open(){var w=GetWindow<FloodEconomyMenu3D>("Economy Menu");w.minSize=new Vector2(800,650);}
        private void OnGUI()
        {
            asset=asset!=null?asset:AssetDatabase.LoadAssetAtPath<FloodEconomyConfig3D>("Assets/FloodFill/Resources/FloodEconomy.asset");
            if(asset==null){EditorGUILayout.HelpBox("Install the economy configuration and authored UI.",MessageType.Info);if(GUILayout.Button("Install Economy"))FloodEconomySetup3D.Install();return;}
            using(new EditorGUI.DisabledScope(true))EditorGUILayout.ObjectField("Configuration",asset,typeof(FloodEconomyConfig3D),false);
            var serialized=new SerializedObject(asset);serialized.Update();var v=serialized.FindProperty("values");scroll=EditorGUILayout.BeginScrollView(scroll);
            Heading("1. Starting Economy");Field(v,"startingCoins");Field(v,"startingDiamonds");DrawStock(v,"startingStock");
            Heading("2. Power-Up Prices");var coins=v.FindPropertyRelative("coinPrices");var diamonds=v.FindPropertyRelative("diamondPrices");
            for(int i=0;i<Math.Min(5,Math.Min(coins.arraySize,diamonds.arraySize));i++)
            {
                EditorGUILayout.LabelField(Names[i],EditorStyles.boldLabel);
                if(i<3)EditorGUILayout.PropertyField(coins.GetArrayElementAtIndex(i),new GUIContent("Coins"));else EditorGUILayout.LabelField("Coins","Unavailable");
                if(i<4)EditorGUILayout.PropertyField(diamonds.GetArrayElementAtIndex(i),new GUIContent("Diamonds"));else EditorGUILayout.LabelField("Diamonds","Unavailable");
            }
            EditorGUILayout.HelpBox("-1 means unavailable. Zero-cost purchases are not supported. Undo cannot cost coins; Auto Solver cannot be purchased.",MessageType.Info);
            Heading("3. Numbered Level Rewards");Field(v,"firstCompletionCoins");Field(v,"coinsPerStar");Field(v,"diamondsPerGoal");
            Heading("4. Achievement Reward Templates");Field(v,"threeTier");Field(v,"twoTier");Field(v,"singleTier");
            if(GUILayout.Button("Open Achievement Menu — Individual Overrides"))FloodAchievementMenu.Open();
            Heading("5. Random Regular Power-Up Pool");Field(v,"randomWeights");
            var weights=asset.values.randomWeights;long total=weights?.Sum(n=>(long)Math.Max(0,n))??0;
            if(weights!=null)for(int i=0;i<Math.Min(4,weights.Length);i++)EditorGUILayout.LabelField(Names[i],total>0?(weights[i]*100.0/total).ToString("0.##")+"%":"Invalid empty pool");
            EditorGUILayout.LabelField("Auto Solver","Excluded — hidden guaranteed rewards only");
            Heading("6. Future Advertisement Configuration — Not Implemented");Field(v,"futureAds");
            EditorGUILayout.HelpBox("Configuration only. No SDK, ad playback, counters, daily reset, callback or advertisement rewards are implemented.",MessageType.Info);
            Heading("7. Inventory and Economy Limits");Field(v,"maximumCoins");Field(v,"maximumDiamonds");DrawStock(v,"maximumStock");
            EditorGUILayout.HelpBox("Reducing a limit never removes existing balances or stock. Purchases exceeding capacity are blocked; full achievement rewards stay pending. Level rewards beyond capacity remain owed.",MessageType.Info);
            Heading("8. Auto Solver Completion Policy");Field(v,"autoSolverCompletionAchievements");
            EditorGUILayout.HelpBox("Player solver: unlocks the next level; maximum 1 star; no ordinary currency, new goals, score/time/move records or skill achievements. Eligible manual wins can earn rewards later. Development solver grants no claimable progress. These acquisition/reward restrictions cannot be disabled here.",MessageType.Info);
            Field(v,"version");serialized.ApplyModifiedProperties();
            foreach(string error in asset.values.Validate())EditorGUILayout.HelpBox(error,MessageType.Error);
            using(new EditorGUI.DisabledScope(asset.values.Validate().Count>0))if(GUILayout.Button("Save Configuration")){EditorUtility.SetDirty(asset);AssetDatabase.SaveAssets();status="Configuration saved.";}
            if(GUILayout.Button("Validate Configuration"))status=asset.values.Validate().Count==0?"Configuration is valid.":string.Join("\n",asset.values.Validate());
            if(GUILayout.Button("Restore Default Economy Configuration")&&EditorUtility.DisplayDialog("Restore economy defaults?","Replace configuration values only? No player balances, inventory, progression or pending rewards will be reset.","Restore Defaults","Back"))
            {Undo.RecordObject(asset,"Restore Economy Defaults");asset.values=new FloodEconomyValues3D();EditorUtility.SetDirty(asset);AssetDatabase.SaveAssets();}
            Heading("9. Isolated Development and Testing");DrawTesting();
            if(!string.IsNullOrEmpty(status))EditorGUILayout.HelpBox(status,MessageType.Info);
            EditorGUILayout.EndScrollView();
        }
        private static void Heading(string s){EditorGUILayout.Space(14);EditorGUILayout.LabelField(s,EditorStyles.boldLabel);}
        private static void Field(SerializedProperty p,string name)=>EditorGUILayout.PropertyField(p.FindPropertyRelative(name),true);
        private static void DrawStock(SerializedProperty values,string field)
        {var array=values.FindPropertyRelative(field);for(int i=0;i<Math.Min(5,array.arraySize);i++)EditorGUILayout.PropertyField(array.GetArrayElementAtIndex(i),new GUIContent(Names[i]));}
        private bool ValidProfile=>!string.IsNullOrWhiteSpace(profile)&&profile.Length<=64&&profile.All(c=>char.IsLetterOrDigit(c)||c=='_'||c=='-');
        private string TestRoot=>Path.Combine(FloodProfilePaths3D.TestBase,profile);
        private string TestPath=>Path.Combine(TestRoot,"power-up-inventory-v1.json");
        private void DrawTesting()
        {
            EditorGUILayout.HelpBox("All mutations below target an explicitly named test profile under UserSettings/FloodEconomyTests. They never write to the active player's inventory, wallet, achievements or PlayerPrefs. Import copies data for review; it does not modify its source.",MessageType.Info);
            EditorGUI.BeginChangeCheck();profile=EditorGUILayout.TextField("Selected test profile",profile);if(EditorGUI.EndChangeCheck())test=null;
            using(new EditorGUI.DisabledScope(!ValidProfile))
            {
                if(GUILayout.Button("Create / Load Isolated Test Profile"))
                {
                    try{var loaded=FloodPowerUpInventory3D.ReadIsolatedTestProfile(TestRoot);test=new TestProfile{economy=loaded.economy,stock=loaded.stock};}
                    catch(Exception e){status=e.Message;test=null;return;}
                    testCoins=test.economy.coins;testDiamonds=test.economy.diamonds;if(!File.Exists(TestPath))SaveTest();
                }
            }
            using(new EditorGUI.DisabledScope(Application.isPlaying||!ValidProfile))
            {
                if(GUILayout.Button("Use Selected Isolated Profile for Play Mode"))
                {FloodProfilePaths3D.SetEditorTestRoot(TestRoot);status="Play Mode will use only this test profile's files and prefixed progression keys.";}
                if(!string.IsNullOrEmpty(FloodProfilePaths3D.EditorTestRoot)&&GUILayout.Button("Return to Normal Player Profile"))
                {FloodProfilePaths3D.SetEditorTestRoot("");status="Normal player routing restored. Test data preserved.";}
            }
            EditorGUILayout.LabelField("Play Mode routing",string.IsNullOrEmpty(FloodProfilePaths3D.EditorTestRoot)?"Normal player":FloodProfilePaths3D.EditorTestRoot);
            if(test==null)return;
            EditorGUILayout.LabelField("Target",Path.GetFullPath(TestPath));
            testCoins=EditorGUILayout.LongField("Test coins",testCoins);testDiamonds=EditorGUILayout.LongField("Test diamonds",testDiamonds);
            if(GUILayout.Button("Set Test Wallet Balances"))
            {
                if(testCoins<0||testDiamonds<0||testCoins>asset.values.maximumCoins||testDiamonds>asset.values.maximumDiamonds)status="Invalid test balances.";
                else {test.economy.coins=testCoins;test.economy.diamonds=testDiamonds;FloodEconomyRules3D.Audit(test.economy,"test.wallet."+Guid.NewGuid().ToString("N"),"editor test balances");SaveTest();}
            }
            testKind=EditorGUILayout.Popup("Test power-up",testKind,Names);testAmount=EditorGUILayout.IntField("Add / remove test quantity",testAmount);
            if(GUILayout.Button("Apply Test Inventory Change")){test.stock[testKind]=(int)Math.Max(0,Math.Min((long)Math.Max(test.stock[testKind],asset.values.maximumStock[testKind]),(long)test.stock[testKind]+testAmount));SaveTest();}
            for(int i=0;i<5;i++)EditorGUILayout.LabelField(Names[i],test.stock[i].ToString());
            Heading("Pending and Claimed Test Rewards");foreach(var r in test.economy.rewards)EditorGUILayout.LabelField(r.id,r.legacyClaimAmbiguous?"Historical claim ambiguity":r.claimed?"Claimed":r.eligible?"Pending":"Needs review");
            Heading("Test Level Reward History");foreach(var l in test.economy.levels)EditorGUILayout.LabelField(l.id,"First: "+l.first+" · Stars: "+l.stars+" · Goals: "+l.goals.Count);
            Heading("Test Transaction History");foreach(var h in test.economy.history)EditorGUILayout.LabelField(h.revision+" · "+h.reason,"Coins "+h.coins+" · Diamonds "+h.diamonds);
            if(GUILayout.Button("Copy Inventory Snapshot Into Selected Test Profile"))
            {
                importPath=EditorUtility.OpenFilePanel("Copy inventory data for isolated testing",Application.persistentDataPath,"json");
                if(!string.IsNullOrEmpty(importPath))
                {
                    try{var imported=JsonUtility.FromJson<InventoryImport>(File.ReadAllText(importPath));if(imported.economy==null||!imported.economy.initialized||imported.quantities?.Length!=4)throw new Exception("Not an initialized economy inventory.");test.economy=imported.economy;test.stock=imported.quantities.Concat(new[]{imported.autoSolvers}).ToArray();SaveTest();testCoins=test.economy.coins;testDiamonds=test.economy.diamonds;}
                    catch(Exception e){status="Import preserved the current test profile: "+e.Message;}
                }
            }
            if(GUILayout.Button("Preview Selected Test Balances in Connected Currency UI"))
            {
                foreach(var display in UnityEngine.Object.FindObjectsByType<FloodCurrencyDisplay3D>(FindObjectsInactive.Include))
                {Undo.RecordObjects(new UnityEngine.Object[]{display.coins,display.diamonds},"Preview Isolated Currency Balances");display.coins.text=test.economy.coins.ToString("N0");display.diamonds.text=test.economy.diamonds.ToString("N0");}
                Canvas.ForceUpdateCanvases();SceneView.RepaintAll();status="Only text previews changed; no live wallet mutation.";
            }
            using(new EditorGUI.DisabledScope(Application.isPlaying))
            if(GUILayout.Button("Delete Selected Test Wallet and Inventory")&&EditorUtility.DisplayDialog("Delete isolated wallet and inventory?",Path.GetFullPath(TestPath)+" and its backup only. Test achievements and progression remain. Player data will not be touched.","Delete Test Wallet","Back"))
            {
                foreach(string suffix in new[]{"",".bak",".tmp"})if(File.Exists(TestPath+suffix))File.Delete(TestPath+suffix);
                if(FloodProfilePaths3D.EditorTestRoot==TestRoot)FloodPowerUpInventory3D.ResetCacheForVerification();test=null;
            }
        }
        private void SaveTest(){status=FloodPowerUpInventory3D.SaveIsolatedTestProfile(TestRoot,test.economy,test.stock,out var error)?"Saved isolated test profile.":error;}
    }
}
