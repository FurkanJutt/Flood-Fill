using System;
using UnityEngine;

namespace FloodFill.ThreeD
{
    /// <summary>Versioned additive catalog. Legacy campaign and session keys remain intact.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodLevelProgression3D")]
    public static class LevelProgression
    {
        public const int LevelsPerCategory = 100, PageSize = 30, PageCount = 4;
        public static int LevelCount=>Mathf.Clamp(Rules.levelsPerDifficulty,1,LevelsPerCategory);
        public static int ConfiguredPageCount=>(LevelCount+PageSize-1)/PageSize;
        private static string Key => ProfilePaths.Key("FloodFill3D.LevelCatalog.v1");
        private static string loadedCatalogKey;
        [Serializable] public sealed class Result { public bool completed,autoSolverOnly,developmentOnly; public bool hasEconomyProgress,economyCompleted; public int economyStars; public string[] economyGoalIds; public int stars; public int bestMoves; public double bestCompletionSeconds; public bool hasCompletionTime; public string[] earnedGoalIds; }
        [Serializable] public sealed class Catalog { public System.Collections.Generic.List<ScoreRecord> scoreRecords=new System.Collections.Generic.List<ScoreRecord>(); public int version = 1; public Result[] levels = new Result[1200]; public int configurationVersion; public bool[] unlockedDifficulties=new bool[12]; public bool[] unlockedCustomModes=new bool[3]; public bool customAccess; public string[] shownNotices=Array.Empty<string>(); }
        private static Catalog data;
        private static int[] completedCounts,nextLevels;
        private static LevelRules rules;
        public static LevelRules Rules => rules!=null?rules:rules=Resources.Load<LevelRules>("FloodLevelRules")??ScriptableObject.CreateInstance<LevelRules>();
        public static event Action Changed;
        public static event Action<string> MessageRequested;
        public static void Notify(string message)=>MessageRequested?.Invoke(message);
        private static void Save(){PlayerPrefs.SetString(Key,JsonUtility.ToJson(data));PlayerPrefs.Save();FloodFill.CloudSave.CloudPersistenceEvents.Notify();}
        #if UNITY_EDITOR
        public static void ClearProfileCache(){data=null;completedCounts=null;nextLevels=null;}
#endif
        public static void Reload(){data=null;completedCounts=null;var ignored=Data;Changed?.Invoke();}
        private static void RefreshUnlocks()
        {
            if(data.unlockedDifficulties==null||data.unlockedDifficulties.Length!=12)data.unlockedDifficulties=new bool[12];
            if(data.unlockedCustomModes==null||data.unlockedCustomModes.Length!=3)data.unlockedCustomModes=new bool[3];
            bool changed=data.configurationVersion!=Rules.configurationVersion;
            data.configurationVersion=Rules.configurationVersion;
            for(int m=0;m<3;m++)
            {
                for(int d=0;d<4;d++)
                {
                    var r=Rules.difficulties[d];int i=m*4+d;
                    bool grant=d<=Rules.defaultUnlockedDifficulty||completedCounts[m*4+r.prerequisiteDifficulty]>=r.requiredCompletions;
                    // Existing completed categories remain available after migration.
                    grant|=completedCounts[i]>0;
                    if(grant&&!data.unlockedDifficulties[i]){data.unlockedDifficulties[i]=true;changed=true;}
                }
                bool custom=Rules.eligibleCustomModes[m]&&completedCounts[m*4+Rules.customRequiredDifficulty]>=Rules.customRequiredCompletions;
                if(custom&&!data.unlockedCustomModes[m]){data.unlockedCustomModes[m]=true;changed=true;}
            }
            if(!data.customAccess&&Array.Exists(data.unlockedCustomModes,b=>b)){data.customAccess=true;changed=true;}
            if(changed)Save();
        }
        public static bool DifficultyUnlocked(int mode,int difficulty)=>!Rules.restrictDifficulties||Data.unlockedDifficulties[mode*4+difficulty];
        public static bool CustomUnlocked=>!Rules.restrictCustomGames||Data.customAccess;
        public static bool CustomModeUnlocked(int mode)=>Rules.eligibleCustomModes[mode]&&(!Rules.restrictCustomGames||(Rules.independentCustomModes?Data.unlockedCustomModes[mode]:Data.customAccess));
        public static bool CustomDifficultyUnlocked(int mode,int difficulty)=>CustomModeUnlocked(mode)&&(!Rules.customDifficultyFollowsNumbered||difficulty<=Rules.customRequiredDifficulty||DifficultyUnlocked(mode,difficulty));
        public static string LevelLockMessage(int mode,int difficulty,int level)
        {
            if(mode<0||mode>2||difficulty<0||difficulty>3||level<1||level>100)return "This level does not exist.";
            if(Get(mode,difficulty,level).completed)return null;
            if(level>LevelCount)return "This level does not exist.";
            if(!DifficultyUnlocked(mode,difficulty)){var r=Rules.difficulties[difficulty];return $"Clear {r.requiredCompletions} levels in {LevelRules.DifficultyName(r.prerequisiteDifficulty)} mode to unlock this mode.";}
            return level>1&&!Get(mode,difficulty,level-1).completed?"Clear the previous level to unlock this level.":null;
        }
        public static string CustomLockMessage(int mode,int difficulty,int size)
        {
            if(!CustomUnlocked)return $"Clear {Rules.customRequiredCompletions} levels in {LevelRules.DifficultyName(Rules.customRequiredDifficulty)} mode to unlock Custom games.";
            if(mode<0||mode>2||difficulty<0||difficulty>3)return "Unsupported custom game configuration.";
            if(!Rules.eligibleCustomModes[mode])return "COMING SOON";
            if(!CustomModeUnlocked(mode))return $"Clear {Rules.customRequiredCompletions} {LevelRules.ModeName(mode)} {LevelRules.DifficultyName(Rules.customRequiredDifficulty)} levels to unlock this mode in Custom games.";
            if(!CustomDifficultyUnlocked(mode,difficulty)){var r=Rules.difficulties[difficulty];return $"Clear {r.requiredCompletions} {LevelRules.ModeName(mode)} {LevelRules.DifficultyName(r.prerequisiteDifficulty)} levels to unlock {LevelRules.DifficultyName(difficulty)} difficulty.";}
            return Rules.CustomSizeAllowed(difficulty,size)?null:"This board size is not available for the selected difficulty.";
        }
        public static System.Collections.Generic.Dictionary<string,string> PendingNotices()
        {
            var result=new System.Collections.Generic.Dictionary<string,string>();var catalog=Data;
            for(int m=0;m<3;m++)
            {
                for(int d=Rules.defaultUnlockedDifficulty+1;d<4;d++)if(catalog.unlockedDifficulties[m*4+d])result[$"difficulty:{m}:{d}"]=$"{LevelRules.ModeName(m)} — {LevelRules.DifficultyName(d)} Difficulty Unlocked!";
                if(catalog.unlockedCustomModes[m])result[$"custom:{m}"]=$"Custom {LevelRules.ModeName(m)} Unlocked!";
            }
            if(catalog.customAccess)result["custom"]="Custom Games Unlocked!";
            foreach(string id in catalog.shownNotices??Array.Empty<string>())result.Remove(id);
            return result;
        }
        public static void NoticeShown(string id)
        {var seen=new System.Collections.Generic.List<string>(Data.shownNotices??Array.Empty<string>());if(seen.Contains(id))return;seen.Add(id);Data.shownNotices=seen.ToArray();Save();}
#if UNITY_EDITOR
        public static void ResetForDevelopment(){PlayerPrefs.DeleteKey(Key);PlayerPrefs.Save();FloodFill.CloudSave.CloudPersistenceEvents.Notify();Reload();}
#endif
        private static Catalog Data
        {
            get
            {
                if(data!=null&&loadedCatalogKey==Key)return data;
                data=null;loadedCatalogKey=Key;
                try { data = JsonUtility.FromJson<Catalog>(PlayerPrefs.GetString(Key, "")); }
                catch (Exception e) { Debug.LogWarning("Level catalog could not be read: " + e.Message); }
                if (data == null || data.version != 1 || data.levels == null || data.levels.Length != 1200)
                {
                    string original=PlayerPrefs.GetString(Key,"");
                    if(!string.IsNullOrEmpty(original))
                    {
                        string backup=Key+".UnreadableBackup";
                        if(!PlayerPrefs.HasKey(backup))PlayerPrefs.SetString(backup,original);
                        Debug.LogWarning("Unsupported campaign catalog preserved in "+backup+"; using a new catalog.");
                    }
                    data = new Catalog();
                }
                completedCounts=new int[12];nextLevels=new int[12];
                for(int i=0;i<1200;i++)if(i%100<LevelCount&&data.levels[i]!=null&&data.levels[i].completed)completedCounts[i/100]++;
                for(int c=0;c<12;c++)RefreshNext(c);
                RefreshUnlocks();
                return data;
            }
        }
        public static int Index(int mode, int difficulty, int level)
        {
            if (mode < 0 || mode > 2 || difficulty < 0 || difficulty > 3 || level < 1 || level > 100) throw new ArgumentOutOfRangeException("Invalid level identity");
            return (mode * 4 + difficulty) * 100 + level - 1;
        }
        public static Result Get(int mode, int difficulty, int level) => Data.levels[Index(mode, difficulty, level)] ?? new Result();
        public static bool Unlocked(int mode, int difficulty, int level) => LevelLockMessage(mode,difficulty,level)==null;
        public static int Completed(int mode, int difficulty)
        {
            var ignored=Data; return completedCounts[mode*4+difficulty];
        }
        public static int Next(int mode, int difficulty)
        {
            var ignored=Data;return nextLevels[mode*4+difficulty];
        }
        private static void RefreshNext(int category)
        {int next=1;while(next<LevelCount&&data.levels[category*100+next-1]?.completed==true)next++;nextLevels[category]=next;}
        // Retained for authored tutorials and compatibility with older definitions.
        public static int Seed(int mode, int difficulty, int level) => unchecked(0x46463344 + Index(mode, difficulty, level) * 104729);
        /// <summary>A fresh runtime seed, independent of level identity and Unity's shared RNG.</summary>
        public static int CreateBoardSeed()
        {
            var bytes=new byte[4];
            using(var random=System.Security.Cryptography.RandomNumberGenerator.Create())random.GetBytes(bytes);
            return BitConverter.ToInt32(bytes,0);
        }
        public static bool EconomyCompleted(Result r)=>r.hasEconomyProgress?r.economyCompleted:r.completed&&!r.autoSolverOnly&&!r.developmentOnly;
        public static int EconomyStars(Result r)=>r.hasEconomyProgress?r.economyStars:r.stars;
        public static string[] EconomyGoals(Result r)=>(r.hasEconomyProgress?r.economyGoalIds:r.earnedGoalIds)??Array.Empty<string>();
        private static bool CaptureEconomyProgress(Result r)
        {
            if(r.hasEconomyProgress)return false;
            r.economyCompleted=EconomyCompleted(r);r.economyStars=r.economyCompleted?r.stars:0;
            r.economyGoalIds=r.economyCompleted?(string[])(r.earnedGoalIds??Array.Empty<string>()).Clone():Array.Empty<string>();r.hasEconomyProgress=true;return true;
        }
        public static void RecordTestingCompletion(int mode,int difficulty,int level,int moves,int stars,string[] goals=null,double seconds=-1)
        {
            int index=Index(mode,difficulty,level);var result=Get(mode,difficulty,level);bool changed=CaptureEconomyProgress(result);
            if(!result.completed){if(level<=LevelCount)completedCounts[mode*4+difficulty]++;result.completed=true;changed=true;}
            int best=result.bestMoves>0?Math.Min(result.bestMoves,moves):moves;
            int rating=Math.Max(result.stars,Mathf.Clamp(stars,1,3));
            bool developmentOnly=!result.economyCompleted;
            changed|=result.bestMoves!=best||result.stars!=rating||result.developmentOnly!=developmentOnly||result.autoSolverOnly;
            result.bestMoves=best;result.stars=rating;result.developmentOnly=developmentOnly;result.autoSolverOnly=false;
            if(goals!=null){var ids=new System.Collections.Generic.List<string>(result.earnedGoalIds??Array.Empty<string>());foreach(var id in goals)if(!string.IsNullOrEmpty(id)&&!ids.Contains(id)){ids.Add(id);changed=true;}result.earnedGoalIds=ids.ToArray();}
            if(seconds>=0&&!double.IsInfinity(seconds)&&!double.IsNaN(seconds)&&(!result.hasCompletionTime||seconds<result.bestCompletionSeconds)){result.hasCompletionTime=true;result.bestCompletionSeconds=seconds;changed=true;}
            if(!changed)return;Data.levels[index]=result;RefreshNext(mode*4+difficulty);RefreshUnlocks();Save();Changed?.Invoke();
        }
        public static void Record(int mode, int difficulty, int level, int moves, int stars)
        {
            int index = Index(mode, difficulty, level); Result result = Get(mode, difficulty, level);
            CaptureEconomyProgress(result);result.economyCompleted=true;result.economyStars=Math.Max(result.economyStars,Mathf.Clamp(stars,1,3));
            if(!result.completed&&level<=LevelCount)completedCounts[mode*4+difficulty]++;
            result.bestMoves = result.completed && result.bestMoves>0 ? Mathf.Min(result.bestMoves, moves) : moves;
            result.autoSolverOnly=result.developmentOnly=false;
            result.completed = true; result.stars = Mathf.Max(result.stars, Mathf.Clamp(stars, 1, 3));
            Data.levels[index] = result;
            RefreshNext(mode*4+difficulty);
            RefreshUnlocks();Save();Changed?.Invoke();
        }
        public static void RecordRestrictedCompletion(int mode,int difficulty,int level,bool development)
        {
            int index=Index(mode,difficulty,level);var result=Get(mode,difficulty,level);CaptureEconomyProgress(result);
            if(!result.completed)
            {
                if(level<=LevelCount)completedCounts[mode*4+difficulty]++;
                result.autoSolverOnly=!development;result.developmentOnly=development;
            }
            result.completed=true;result.stars=Math.Max(result.stars,1);Data.levels[index]=result;
            RefreshNext(mode*4+difficulty);RefreshUnlocks();Save();Changed?.Invoke();
        }
        [Serializable] public sealed class ScoreRecord {public string key;public int scoringVersion;public bool assisted;public int bestScore;}
        public static void RecordScore(string key,int version,bool assisted,int score)
        {
            var catalog=Data;if(catalog.scoreRecords==null)catalog.scoreRecords=new System.Collections.Generic.List<ScoreRecord>();
            var record=catalog.scoreRecords.Find(r=>r.key==key&&r.scoringVersion==version&&r.assisted==assisted);
            if(record==null){record=new ScoreRecord{key=key,scoringVersion=version,assisted=assisted};catalog.scoreRecords.Add(record);}
            record.bestScore=Math.Max(record.bestScore,score);Save();
        }
        public static event Action<int,int,int,string> SecondaryGoalEarned;
        public static bool GoalEarned(int mode,int difficulty,int level,string id) => Array.IndexOf(Get(mode,difficulty,level).earnedGoalIds ?? Array.Empty<string>(),id)>=0;
        public static int SecondaryStars(int mode,int difficulty,int level) => Get(mode,difficulty,level).earnedGoalIds?.Length ?? 0;
        public static void RecordSecondaryGoals(int mode,int difficulty,int level,Goals.SecondaryGoalDefinition[] goals,bool[] earned,double seconds,bool testing=false)
        {
            int index=Index(mode,difficulty,level);var result=Get(mode,difficulty,level);
            CaptureEconomyProgress(result);
            if(!testing){var paid=new System.Collections.Generic.List<string>(result.economyGoalIds??Array.Empty<string>());for(int i=0;i<goals.Length;i++)if(earned[i]&&!paid.Contains(goals[i].id))paid.Add(goals[i].id);result.economyGoalIds=paid.ToArray();}
            var ids=new System.Collections.Generic.List<string>(result.earnedGoalIds ?? Array.Empty<string>());
            var newlyEarned=new System.Collections.Generic.List<string>();
            for(int i=0;i<goals.Length;i++)if(earned[i]&&!ids.Contains(goals[i].id)){ids.Add(goals[i].id);newlyEarned.Add(goals[i].id);}
            result.earnedGoalIds=ids.ToArray();result.bestCompletionSeconds=result.hasCompletionTime?Math.Min(result.bestCompletionSeconds,seconds):seconds;result.hasCompletionTime=true;
            Data.levels[index]=result;PlayerPrefs.SetString(Key,JsonUtility.ToJson(Data));PlayerPrefs.Save();FloodFill.CloudSave.CloudPersistenceEvents.Notify();
            foreach(string id in newlyEarned)SecondaryGoalEarned?.Invoke(mode,difficulty,level,id);
        }
        public static int Stars(SessionSaveData saved)=>Stars(saved,false);
        // Kept for existing callers; a testing flag cannot override an actual in-game solver use.
        public static int Stars(SessionSaveData saved,bool achievementTesting)
        {
            var score=saved.scoring;
            if(saved.economyAttempt!=null&&!saved.economyAttempt.NormalCompletionEligible)return saved.gameState==(int)GameManager.GameState.Won?1:0;
            if(score!=null&&score.scoringVersion>=2)return Solver.GameBalanceMath.Stars(saved.gameState==(int)GameManager.GameState.Won,saved.moveCount,score.referenceSolution,saved.currentMoveBudget,score.balance);
            if(saved.gameState!=(int)GameManager.GameState.Won)return 0;
            float ratio=saved.moveCount/(float)Math.Max(1,saved.currentMoveBudget);
            return score==null||string.IsNullOrEmpty(score.id)?Stars(saved.moveCount,saved.currentMoveBudget):ratio<=(float)Math.Min(score.legacyThree,score.legacyTwo)?3:ratio<=(float)Math.Max(score.legacyThree,score.legacyTwo)?2:1;
        }
        public static int Stars(int moves, int budget)
        {
            var rules = Resources.Load<LevelRules>("FloodLevelRules");
            float three = rules != null ? rules.threeStarBudgetRatio : .7f;
            float two = rules != null ? rules.twoStarBudgetRatio : .9f;
            float ratio = moves / (float)Mathf.Max(1, budget);
            return ratio <= Mathf.Min(three, two) ? 3 : ratio <= Mathf.Max(three, two) ? 2 : 1;
        }
    }
}
