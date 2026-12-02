using System;
using System.IO;
using UnityEngine;
using FloodFill.ThreeD.Economy;
namespace FloodFill.ThreeD.PowerUps
{
    // Write-ahead transaction: inventory and the corresponding complete attempt are durable together.
    public static class FloodPowerUpInventory3D
    {
        [Serializable] internal sealed class Store
        {
            public int version=1;
            public FloodEconomyData3D economy=new FloodEconomyData3D();
            public bool autoSolverInitialized;
            public int autoSolvers,developmentAutoSolvers;
            public int[] developmentStock=new int[4];
            public int[] quantities=new int[FloodPowerUpSettings3D.KindCount];
            public long revision;
            public FloodFillSessionSaveData3D pendingSession;
            public bool hasPendingSession;
        }
        private static Store data;
        private static string loadedPath;
        private static bool writable=true;
        private static FloodPowerUpSettings3D settings;
        public static event Action Changed;
        public static string LastError {get;private set;}
        public static string StorePath=>Path.Combine(FloodProfilePaths3D.PersistentPath,"power-up-inventory-v1.json");
        public static long Revision {get{Ensure();return data.revision;}}
        private static FloodPowerUpSettings3D Settings
        {
            get{if(settings==null)settings=Resources.Load<FloodPowerUpSettings3D>("FloodPowerUps");if(settings==null)settings=ScriptableObject.CreateInstance<FloodPowerUpSettings3D>();return settings;}
        }
        public static void Configure(FloodPowerUpSettings3D value)
        {
            settings=value;Ensure();
        }
        private static void Ensure()
        {
            if(data!=null&&loadedPath==StorePath)return;
            data=null;loadedPath=StorePath;writable=true;
            bool existed=File.Exists(StorePath)||File.Exists(StorePath+".bak");
            foreach(string path in new[]{StorePath,StorePath+".bak"})
            {
                if(!File.Exists(path))continue;
                try{var loaded=JsonUtility.FromJson<Store>(File.ReadAllText(path));if(loaded!=null&&loaded.version==1&&(loaded.quantities?.Length==3||loaded.quantities?.Length==FloodPowerUpSettings3D.KindCount)&&Array.TrueForAll(loaded.quantities,q=>q>=0)&&loaded.revision>=0){data=loaded;break;}}
                catch(Exception e){Debug.LogWarning("Power-up inventory recovery: "+e.Message);}
            }
            if(data!=null&&(data.developmentStock==null||data.developmentStock.Length!=4))Array.Resize(ref data.developmentStock,4);
            if(data!=null)
            {
                for(int i=0;i<data.quantities.Length;i++)data.developmentStock[i]=Math.Max(0,Math.Min(data.quantities[i],data.developmentStock[i]));
                data.developmentAutoSolvers=Math.Max(0,Math.Min(data.autoSolvers,data.developmentAutoSolvers));
            }
            if(data!=null&&data.quantities.Length==3)
            {
                // Append Undo once while retaining all existing stock and pending transaction data.
                Array.Resize(ref data.quantities,FloodPowerUpSettings3D.KindCount);
                data.quantities[(int)FloodPowerUpKind.Undo]=FloodEconomyConfig3D.Values.startingStock[3];
                Write();
            }
            if(data==null)
            {
                data=new Store();
                for(int i=0;i<FloodPowerUpSettings3D.KindCount;i++)data.quantities[i]=existed?0:FloodEconomyConfig3D.Values.startingStock[i];
                if(existed){writable=false;LastError="Damaged inventory could not be recovered. Original files are preserved; inventory and economy are read-only.";}
                else Write();
            }
        }
        private static bool Write()
        {
            if(!writable)return false;
            if(!Settings.saveInventory){LastError="Persistent inventory saving is disabled.";return false;}
            try
            {
                Directory.CreateDirectory(FloodProfilePaths3D.PersistentPath);
                string temporary=StorePath+".tmp";
                using(var stream=new FileStream(temporary,FileMode.Create,FileAccess.Write,FileShare.None))
                {
                    byte[] bytes=System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(data));stream.Write(bytes,0,bytes.Length);stream.Flush(true);
                }
                if(File.Exists(StorePath))File.Replace(temporary,StorePath,StorePath+".bak");else File.Move(temporary,StorePath);
                LastError=null;return true;
            }
            catch(Exception e){LastError="Power-up save failed: "+e.Message;Debug.LogWarning(LastError);return false;}
        }
        public static int Quantity(FloodPowerUpKind kind){Ensure();return Math.Max(0,data.quantities[(int)kind]);}
        public static bool Available(FloodPowerUpKind kind)=>Settings.Definition(kind).enabled&&(Settings.Unlimited||Quantity(kind)>0);
        public static bool Commit(FloodPowerUpKind kind,FloodFillSessionSaveData3D after,bool free=false)
        {
            Ensure();if(data.revision==long.MaxValue){LastError="Inventory revision limit reached.";return false;}if(!free&&!Available(kind))return false;
            int index=(int)kind,previous=data.quantities[index],previousDevelopment=data.developmentStock[index];
            long revision=data.revision;var pending=data.pendingSession;bool hadPending=data.hasPendingSession;
            bool developmentSource=!free&&!Settings.Unlimited&&previous>0&&previousDevelopment>=previous;
            if(!free&&!Settings.Unlimited){data.quantities[index]=Math.Max(0,previous-1);if(developmentSource)data.developmentStock[index]=Math.Max(0,previousDevelopment-1);}
            data.revision++;after.powerUpRevision=data.revision;
            var persisted=JsonUtility.FromJson<FloodFillSessionSaveData3D>(JsonUtility.ToJson(after));
            if(developmentSource)
            {
                if(persisted.economyAttempt==null)persisted.economyAttempt=new FloodEconomyAttempt3D{id=persisted.scoring?.id};persisted.economyAttempt.development=true;
                if(persisted.achievementAttempt!=null){persisted.achievementAttempt.eligible=persisted.economyAttempt.NormalCompletionEligible;persisted.achievementAttempt.ineligibleReason=persisted.economyAttempt.NormalCompletionEligible?null:"Development inventory source";}
            }
            data.pendingSession=persisted;data.hasPendingSession=true;
            if(!Write()){data.quantities[index]=previous;data.developmentStock[index]=previousDevelopment;data.revision=revision;data.pendingSession=pending;data.hasPendingSession=hadPending;return false;}
            if(developmentSource)
            {
                if(after.economyAttempt==null)after.economyAttempt=new FloodEconomyAttempt3D{id=after.scoring?.id};after.economyAttempt.development=true;
                if(after.achievementAttempt!=null){after.achievementAttempt.eligible=after.economyAttempt.NormalCompletionEligible;after.achievementAttempt.ineligibleReason=after.economyAttempt.NormalCompletionEligible?null:"Development inventory source";}
            }
            FloodFillSessionPersistence3D.Save(after);Changed?.Invoke();return true;
        }
        public static void Acknowledge(long revision)
        {
            Ensure();if(!data.hasPendingSession||data.pendingSession==null||revision<data.pendingSession.powerUpRevision)return;
            if(data.pendingSession.gameState==(int)FloodFillGameManager3D.GameState.Won&&data.pendingSession.numberedLevel>0)
            {
                var saved=data.pendingSession;
                try
                {
                    if((saved.economyAttempt==null||saved.economyAttempt.NormalCompletionEligible)&&FloodFillSessionPersistence3D.TryLoadLevel(saved.numberedMode,saved.difficulty,saved.numberedLevel,out var level,out _))
                    {
                        var tracker=new Goals.FloodSecondaryGoalTracker3D(level.id,level.goals,level.initialCaptured,level.palette.Length,saved.secondaryGoalAttempt);
                        FloodLevelProgression3D.RecordSecondaryGoals(saved.numberedMode,saved.difficulty,saved.numberedLevel,level.goals,tracker.Complete(true,saved.moveCount,saved.board.currentPlayerColor,saved.elapsedSeconds),saved.elapsedSeconds,saved.economyAttempt?.Eligible==false);
                    }
                    if(saved.economyAttempt?.NormalCompletionEligible==true&&!saved.economyAttempt.Eligible)FloodLevelProgression3D.RecordTestingCompletion(saved.numberedMode,saved.difficulty,saved.numberedLevel,saved.moveCount,FloodLevelProgression3D.Stars(saved));
                    else if(saved.economyAttempt==null||saved.economyAttempt.Eligible)FloodLevelProgression3D.Record(saved.numberedMode,saved.difficulty,saved.numberedLevel,saved.moveCount,FloodLevelProgression3D.Stars(saved));
                    else FloodLevelProgression3D.RecordRestrictedCompletion(saved.numberedMode,saved.difficulty,saved.numberedLevel,saved.economyAttempt.development);
                }
                catch(Exception e){LastError="Winning power-up transaction will be recovered later: "+e.Message;return;}
            }
            if(data.pendingSession.gameState==(int)FloodFillGameManager3D.GameState.Won&&(data.pendingSession.economyAttempt==null||data.pendingSession.economyAttempt.NormalCompletionEligible))
            {
                var saved=data.pendingSession;string key=saved.numberedLevel>0?FloodFillSessionPersistence3D.LevelId(saved.numberedMode,saved.difficulty,saved.numberedLevel):"custom:"+(saved.scoring?.puzzleKey??saved.achievementAttempt?.puzzleHash);
                FloodLevelProgression3D.RecordScore(key,saved.scoring?.scoringVersion??1,saved.scoring?.assisted==true&&saved.scoring?.balance?.separateAssistedRecords!=false,saved.score);
            }
            FloodEconomyService3D.RecoverCheckpoint(data.pendingSession);
            Achievements.FloodAchievementService.RecoverCheckpoint(data.pendingSession);
            var pending=data.pendingSession;data.pendingSession=null;data.hasPendingSession=false;if(!Write()){data.pendingSession=pending;data.hasPendingSession=true;}
        }
        public static void RecoverPendingSession()
        {
            Ensure();if(!data.hasPendingSession||data.pendingSession==null)return;
            FloodFillSessionSaveData3D current=null;
            try{if(File.Exists(FloodFillSessionPersistence3D.SavePath))current=JsonUtility.FromJson<FloodFillSessionSaveData3D>(File.ReadAllText(FloodFillSessionPersistence3D.SavePath));}catch(Exception){ }
            if(current!=null&&current.powerUpRevision>=data.pendingSession.powerUpRevision){Acknowledge(current.powerUpRevision);return;}
            FloodFillSessionPersistence3D.Save(data.pendingSession);
        }
        public static bool Add(FloodPowerUpKind kind,int amount)
        {
            Ensure();RecoverPendingSession();int index=(int)kind,old=data.quantities[index],oldDevelopment=data.developmentStock[index];
            data.quantities[index]=(int)Math.Max(0,Math.Min((long)Math.Max(old,FloodEconomyConfig3D.Values.maximumStock[index]),(long)old+amount));
            data.developmentStock[index]=(int)Math.Min(data.quantities[index],(long)oldDevelopment+Math.Max(0,data.quantities[index]-old));
            if(!Write()){data.quantities[index]=old;data.developmentStock[index]=oldDevelopment;return false;}Changed?.Invoke();return true;
        }
        internal static Store EconomyStore { get { Ensure();return data; } }
        internal static bool TransactEconomy(Func<Store,bool> mutate,out string error)
        {
            Ensure();error=null;if(!writable){error=LastError;return false;}
            var before=data;
            try
            {
                data=JsonUtility.FromJson<Store>(JsonUtility.ToJson(before));
                if(!mutate(data)){data=before;return false;}
                data.revision=checked(before.revision+1);
                if(!Write()){error=LastError;data=before;return false;}
            }
            catch(Exception e){data=before;error="Economy transaction failed: "+e.Message;return false;}
            Changed?.Invoke();FloodAutoSolverInventory3D.NotifyChanged();FloodEconomyService3D.NotifyChanged();return true;
        }
        internal static bool EnsureAutoSolver()
        {
            Ensure();if(data.autoSolverInitialized)return true;
            return TransactEconomy(s=>{s.autoSolvers=Math.Max(0,PlayerPrefs.GetInt(FloodProfilePaths3D.Key("FloodFill3D.AutoSolverCount.v1"),0));s.developmentAutoSolvers=s.autoSolvers;s.autoSolverInitialized=true;return true;},out _);
        }
        internal static int AutoSolverQuantity {get{EnsureAutoSolver();return data.autoSolvers;}}
        internal static bool ChangeAutoSolver(int amount)
        {
            EnsureAutoSolver();return TransactEconomy(s=>{int old=s.autoSolvers;s.autoSolvers=(int)Math.Max(0,Math.Min((long)Math.Max(s.autoSolvers,FloodEconomyConfig3D.Values.maximumStock[4]),(long)s.autoSolvers+amount));s.developmentAutoSolvers=(int)Math.Min(s.autoSolvers,(long)s.developmentAutoSolvers+Math.Max(0,s.autoSolvers-old));return true;},out _);
        }
#if UNITY_EDITOR
        private static Store ReadTestStore(string root)
        {
            if(!FloodProfilePaths3D.IsIsolatedRoot(root))throw new InvalidOperationException("An explicitly selected isolated test directory is required.");
            string path=Path.Combine(root,"power-up-inventory-v1.json");
            if(File.Exists(path))
            {
                var existing=JsonUtility.FromJson<Store>(File.ReadAllText(path));
                if(existing==null||existing.version!=1||existing.quantities?.Length!=4||existing.economy==null||!existing.economy.initialized)throw new InvalidOperationException("Test data is invalid; original files preserved.");
                return existing;
            }
            return new Store{quantities=new[]{FloodEconomyConfig3D.Values.startingStock[0],FloodEconomyConfig3D.Values.startingStock[1],FloodEconomyConfig3D.Values.startingStock[2],FloodEconomyConfig3D.Values.startingStock[3]},autoSolverInitialized=true,economy=new FloodEconomyData3D{initialized=true,profileId="test."+Guid.NewGuid().ToString("N"),coins=FloodEconomyConfig3D.Values.startingCoins,diamonds=FloodEconomyConfig3D.Values.startingDiamonds}};
        }
        public static (FloodEconomyData3D economy,int[] stock) ReadIsolatedTestProfile(string root)
        {var test=ReadTestStore(root);return (test.economy,new[]{test.quantities[0],test.quantities[1],test.quantities[2],test.quantities[3],test.autoSolvers});}
        public static bool SaveIsolatedTestProfile(string root,FloodEconomyData3D economy,int[] stock,out string error)
        {
            error=null;
            try
            {
                if(!FloodProfilePaths3D.IsIsolatedRoot(root)||economy==null||!economy.initialized||stock?.Length!=5||Array.Exists(stock,n=>n<0))throw new InvalidOperationException("Invalid isolated test profile.");
                if(Application.isPlaying&&Path.GetFullPath(root)==FloodProfilePaths3D.PersistentPath)
                    return TransactEconomy(s=>{s.economy=JsonUtility.FromJson<FloodEconomyData3D>(JsonUtility.ToJson(economy));Array.Copy(stock,s.quantities,4);s.autoSolvers=stock[4];s.developmentAutoSolvers=0;s.developmentStock=new int[4];return true;},out error);
                var test=ReadTestStore(root);test.economy=economy;Array.Copy(stock,test.quantities,4);test.autoSolvers=stock[4];test.developmentAutoSolvers=0;test.developmentStock=new int[4];test.revision++;
                Directory.CreateDirectory(root);string path=Path.Combine(root,"power-up-inventory-v1.json"),temp=path+".tmp";File.WriteAllText(temp,JsonUtility.ToJson(test));
                if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);
                if(loadedPath==path)data=null;
                return true;
            }
            catch(Exception e){error=e.Message;return false;}
        }
        public static void ResetCacheForVerification(){data=null;loadedPath=null;writable=true;settings=null;LastError=null;}
#endif
    }
}
