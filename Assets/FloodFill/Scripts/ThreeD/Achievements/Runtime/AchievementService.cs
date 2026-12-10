using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
namespace FloodFill.ThreeD.Achievements
{
    /// <summary>One offline service; runtime catalog may later be supplied by another provider.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Achievements", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodAchievementService")]
    public sealed class AchievementService:MonoBehaviour
    {
        private static AchievementService instance;
        private static bool shuttingDown;
        public static AchievementService Instance
        {
            get
            {
                if(instance==null&&Application.isPlaying&&!shuttingDown)
                {
                    var go=new GameObject("FloodAchievementService");instance=go.AddComponent<AchievementService>();
                }
                return instance;
            }
        }
        public AchievementSettings settings;
        public AchievementEngine Engine {get;private set;}
        public AchievementPersistence Persistence {get;private set;}
        public IAchievementRewardService RewardService {get;set;}
        // Tutorial outcomes/actions must never enter the reducer, including recovered saves.
        // A completed/migrated profile can track ordinary play and development testing normally.
        public static bool AllowsTracking(Tutorial.TutorialState state=null)
        {
            if(state?.context==Tutorial.TutorialContext.Onboarding||state?.context==Tutorial.TutorialContext.Practice)return false;
            return Tutorial.TutorialStartup.Profile?.completed!=false;
        }
        public bool CloudCheckpointDurable=>!dirty&&Persistence?.Writable==true;
        public bool Ready=>Engine!=null&&Persistence!=null&&Persistence.Writable&&settings!=null&&settings.enableAchievementSystem;
        private bool dirty,important,applicationPaused,applicationQuitting;
        private readonly Dictionary<string,int> durableSequences=new Dictionary<string,int>();
        private readonly HashSet<string> changedAttempts=new HashSet<string>();
        private float saveAt;
        public event Action<AchievementUnlock> Unlocked;
        public event Action<string> Changed;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance=null;shuttingDown=false;
            Application.quitting-=StopCreatingInstances;
            Application.quitting+=StopCreatingInstances;
        }
        private static void StopCreatingInstances(){shuttingDown=true;}
        private void Awake()
        {
            if(instance!=null&&instance!=this){Destroy(gameObject);return;}instance=this;DontDestroyOnLoad(gameObject);
            settings=settings!=null?settings:Resources.Load<AchievementSettings>("FloodAchievements");
            if(settings==null||settings.database==null||!settings.enableAchievementSystem)return;
            Persistence=new AchievementPersistence(Path.Combine(ProfilePaths.PersistentPath,Path.GetFileName(settings.saveFileName)));
            try
            {
                var stored=Persistence.Load();bool needsHeader=string.IsNullOrEmpty(stored.profileId)||string.IsNullOrEmpty(stored.trackingStartedUtc);
                Engine=new AchievementEngine(settings.database.Load(),stored);
                foreach(var r in Engine.Data.receipts)durableSequences[r.attemptId]=r.sequence;
                Engine.Dirty+=OnDirty;Engine.Unlocked+=u=>{if(settings.debugLogging)Debug.Log("Achievement unlocked: "+u.definition.id+" / "+u.tier.id);Economy.EconomyService.TierCompleted(this,u.definition,u.tier);Unlocked?.Invoke(u);};Engine.Changed+=id=>Changed?.Invoke(id);
                if(!FloodFill.CloudSave.CloudProfileStorage.IsRestored&&AllowsTracking()&&settings.enableRetroactiveInitialization&&Persistence.Writable)Engine.Import(ReadHistoricalRecords());
                if(!FloodFill.CloudSave.CloudProfileStorage.IsRestored)
                {
                    Engine.RefreshDerived();RestoreTestingLevelResults();Economy.EconomyService.ReconcileAchievements(this);
                }
                if(needsHeader)OnDirty(true);
                Flush();
            }
            catch(Exception e){Debug.LogError("Achievement catalog could not be initialized: "+e.Message);Engine=null;}
        }
        public void ReloadCloudProfile()
        {
            dirty=important=false;durableSequences.Clear();changedAttempts.Clear();Engine=null;Persistence=null;Awake();Changed?.Invoke(null);
        }
        [Serializable]private sealed class HistoricalSnapshot {public int width,height,depth;public string voxels;}
        [Serializable]private sealed class HistoricalDefinition
        {
            public int version,generatorVersion,goalGeneratorVersion,mode,difficulty,level,moveBudget;
            public string id,generationParameters;public HistoricalSnapshot snapshot;public Goals.SecondaryGoalDefinition[] goals;
        }
        private IEnumerable<AchievementLevelRecord> ReadHistoricalRecords()
        {
            int[] sizes={6,8,10,12,15,18,20};
            for(int m=0;m<3;m++)for(int d=0;d<4;d++)for(int l=1;l<=LevelProgression.LevelsPerCategory;l++)
            {
                // The six teaching clears are campaign progress, not achievement progress.
                // Also exclude them after onboarding, so retroactive import cannot award them later.
                if(m==0&&d==0&&l<=6&&Tutorial.TutorialStartup.Profile is {migrated:false})continue;
                var old=LevelProgression.Get(m,d,l);if(old.autoSolverOnly)continue;string path=SessionPersistence.LevelPath(m,d,l);if(!old.completed&&!File.Exists(path))continue;
                bool validTime=old.hasCompletionTime&&!double.IsNaN(old.bestCompletionSeconds)&&!double.IsInfinity(old.bestCompletionSeconds)&&old.bestCompletionSeconds>=0;
                var record=new AchievementLevelRecord{key=AchievementEngine.NumberedKey(m,d,l),mode=m,difficulty=d,level=l,hadOneStar=old.stars==1,size=sizes[Math.Min(6,(l-1)/15)],completed=old.completed,stars=old.stars>=1&&old.stars<=3?old.stars:0,bestMoves=old.bestMoves>=0?old.bestMoves:int.MaxValue,hasTime=validTime,bestSeconds=validTime?old.bestCompletionSeconds:0,legacy=true};
                foreach(string id in old.earnedGoalIds??Array.Empty<string>())if(!string.IsNullOrEmpty(id)&&!record.earnedGoals.Contains(id))record.earnedGoals.Add(id);
                if(File.Exists(path))try
                {
                    var meta=JsonUtility.FromJson<HistoricalDefinition>(File.ReadAllText(path));
                    if(meta?.generationParameters?.StartsWith("Authored tutorial v")==true)continue;
                    if(meta!=null&&meta.version==1&&meta.generatorVersion==1&&meta.goalGeneratorVersion==1&&meta.id==m+"_"+d+"_"+l&&meta.mode==m&&meta.difficulty==d&&meta.level==l&&meta.moveBudget>0&&meta.moveBudget<=1000000&&meta.snapshot!=null&&Array.IndexOf(LevelRules.SupportedSizes,meta.snapshot.width)>=0&&meta.snapshot.height==meta.snapshot.width&&meta.snapshot.depth==meta.snapshot.width&&meta.goals!=null&&meta.goals.Length<=3)
                    {
                        var payload=Convert.FromBase64String(meta.snapshot.voxels);if(payload.Length>0&&payload.Length%4==0&&payload.Length/4<=meta.snapshot.width*meta.snapshot.width*meta.snapshot.width)
                        {
                            record.size=meta.snapshot.width;record.budget=meta.moveBudget;record.occupied=payload.Length/4;record.goalsKnown=true;
                            foreach(var goal in meta.goals)if(goal!=null&&!string.IsNullOrEmpty(goal.id)&&!record.assignedGoals.Contains(goal.id))record.assignedGoals.Add(goal.id);else record.goalsKnown=false;
                        }
                    }
                }
                catch(Exception e){if(settings.debugLogging)Debug.LogWarning("Achievement metadata skipped: "+e.Message);}
                yield return record;
            }
        }
        public void RestoreTestingLevelResults()
        {
            if(!Ready)return;
            foreach(var record in Engine.Data.levels)
            {
                if(!record.completed||record.legacy||record.solverCompleted||record.level<1||record.level>LevelProgression.LevelsPerCategory||record.mode<0||record.mode>2||record.difficulty<0||record.difficulty>3||record.bestMoves<=0||record.bestMoves==int.MaxValue)continue;
                var saved=LevelProgression.Get(record.mode,record.difficulty,record.level);
                if(!saved.developmentOnly)continue;
                LevelProgression.RecordTestingCompletion(record.mode,record.difficulty,record.level,record.bestMoves,record.stars,record.earnedGoals?.ToArray()??Array.Empty<string>(),record.hasTime?record.bestSeconds:-1);
            }
        }
        public void ReconcileDevelopmentCompletions()
        {
            if(!AllowsTracking()||!Ready||!Persistence.Writable||Engine.Data.importVersion>=3||!settings.enableRetroactiveInitialization)return;
            Engine.Import(ReadHistoricalRecords());Economy.EconomyService.ReconcileAchievements(this);Flush();Changed?.Invoke(null);
        }
        private void OnDirty(bool critical){if(!dirty)saveAt=Time.unscaledTime+(settings!=null?settings.saveDebounceDuration:.75f);dirty=true;important|=critical;}
        private void LateUpdate(){if(dirty&&(important&&settings.saveOnCompletion||Time.unscaledTime>=saveAt))Flush();}
        public int DurableSequence(string id)=>durableSequences.TryGetValue(id,out int sequence)?sequence:0;
        public void Flush()
        {
            if(Engine!=null&&dirty&&Persistence.Save(Engine.Data))
            {
                foreach(string id in changedAttempts)durableSequences[id]=Engine.Sequence(id);changedAttempts.Clear();dirty=important=false;
            }
        }
        private void OnApplicationPause(bool paused){applicationPaused=paused;if(paused&&settings!=null&&settings.saveOnPause)Flush();}
        private void OnApplicationFocus(bool focused){if(!focused&&settings!=null&&settings.saveOnPause)Flush();}
        private void OnApplicationQuit(){StopCreatingInstances();applicationQuitting=true;if(settings!=null&&settings.saveOnExit)Flush();}
        private void OnDestroy()
        {
            if(instance!=this)return;
            // A later scene object's OnDestroy may save a checkpoint and request Instance.
            // Never resurrect this session's service while the scene is being torn down.
            StopCreatingInstances();
            try{Flush();}finally{instance=null;}
        }
        public static void RecoverCheckpoint(SessionSaveData data)
        {
            try { RecoverCheckpointCore(data); }
            catch(Exception e){Debug.LogWarning("Achievement checkpoint recovery deferred: "+e.Message);}
        }
        private static void RecoverCheckpointCore(SessionSaveData data)
        {
            if(!AllowsTracking(data?.tutorial))return;
            if(!Application.isPlaying||data==null||data.achievementAttempt==null&&string.IsNullOrEmpty(data.abandonedAchievementAttemptId))return;
            var service=Instance;if(service==null||!service.Ready)return;
            if(!string.IsNullOrEmpty(data.abandonedAchievementAttemptId)){service.Engine.AbandonById(data.abandonedAchievementAttemptId,data.abandonedAchievementWasRestart);service.changedAttempts.Add(data.abandonedAchievementAttemptId);}
            var a=data.achievementAttempt;
            if(a==null){service.Flush();return;}
            bool developmentTest=data.economyAttempt?.NormalCompletionEligible==true&&(data.economyAttempt.achievementTesting||data.economyAttempt.development);
            if(developmentTest){a.eligible=true;a.ineligibleReason=null;}
            a.scoreVersion=data.scoring?.scoringVersion??1;a.assisted|=data.scoring?.assisted==true&&!developmentTest;
            a.moves=data.moveCount;a.score=data.score;a.seconds=data.elapsedSeconds;a.budget=data.currentMoveBudget;a.finalColor=data.board?.currentPlayerColor??-1;
            service.Engine.ResumeRewardedAttempt(a,data.rewardedResumeCount);
            bool won=data.gameState==(int)GameManager.GameState.Won,lost=data.gameState==(int)GameManager.GameState.Lost;
            if(data.economyAttempt!=null&&!data.economyAttempt.NormalCompletionEligible)
            {
                if(won||lost)service.Engine.CompleteRestrictedAttempt(a,won,Economy.EconomyService.Config.autoSolverCompletionAchievements);
                service.changedAttempts.Add(a.id);if(won||lost){Economy.EconomyService.ReconcileAchievements(service);service.Flush();}return;
            }
            if(won)
            {
                a.stars=LevelProgression.Stars(data,developmentTest);
                if(a.lastAction!=null)a.lastAction.finishing=true;
                // Derive one terminal goal mask from the same checkpoint, including recovered power-up wins.
                if(data.numberedLevel>0&&data.secondaryGoalAttempt!=null&&SessionPersistence.TryLoadLevel(data.numberedMode,data.difficulty,data.numberedLevel,out var definition,out _))
                {
                    var attempt=JsonUtility.FromJson<Goals.SecondaryGoalAttempt>(JsonUtility.ToJson(data.secondaryGoalAttempt));
                    var tracker=new Goals.SecondaryGoalTracker(definition.id,definition.goals,definition.initialCaptured,definition.palette.Length,attempt);
                    var earned=tracker.Complete(true,a.moves,a.finalColor,a.seconds);var ids=new List<string>();
                    for(int i=0;i<earned.Length;i++)if(earned[i])ids.Add(definition.goals[i].id);
                    a.goalsEarned=ids.Count;a.earnedGoalIds=ids.ToArray();
                }
            }
            service.Engine.Commit(a,won,lost);service.changedAttempts.Add(a.id);if(service.important&&service.settings.saveOnCompletion||service.settings.saveOnPause&&(service.applicationPaused||!Application.isFocused)||service.applicationQuitting&&service.settings.saveOnExit)service.Flush();
        }
        public void EconomyRewardsChanged(){OnDirty(true);Flush();Changed?.Invoke(null);}
        public void ReloadCatalog(IAchievementCatalogProvider provider=null){if(!Ready)return;Engine.Reload((provider??settings.database).Load());Engine.RefreshDerived();Changed?.Invoke(null);}
        public Sprite Icon(AchievementDefinition d)=>settings.database.Icon(d.iconKey)??settings.defaultIcon;
        public bool HasAttention()
        {
            if(!Ready||!settings.enableRewardUI)return false;
            foreach(var reward in Economy.EconomyService.Rewards)
                if(reward.eligible&&!reward.claimed&&!reward.legacyClaimAmbiguous)return true;
            return false;
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public static void MarkDevelopment(string reason)
        {
            var game=UnityEngine.Object.FindAnyObjectByType<GameManager>();game?.MarkDevelopmentEconomy();
        }
#endif
    }
}
