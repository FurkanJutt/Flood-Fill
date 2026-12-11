using System;
using System.Collections;
using System.Threading;
using System.Threading.Tasks;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Solver;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor.Events;
#endif

namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        [Header("Development Tools")]
        [SerializeField] private GameObject developmentTools;
        [SerializeField] private TMP_Text developmentStatus;
        [SerializeField] private Toggle developmentFps;
        private const string DevelopmentFpsKey = "FloodFill3D.ShowFPS";
        private Coroutine developmentSolver;
        private CancellationTokenSource developmentCancellation;
        private string developmentMessage = "Ready.";

        internal void RefreshDevelopmentToolsVisibility()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            ApplyDevelopmentToolsVisibility(true);
#else
            ApplyDevelopmentToolsVisibility(false);
#endif
        }
        private void ApplyDevelopmentToolsVisibility(bool visible)
        {
            // Current prefabs route clicks through UIActionBinding.Invoke.
            // Hide the whole entry so its label and icon cannot remain visible.
            foreach(var binding in GetComponentsInChildren<UIActionBinding>(true))
                if(binding.action==UIAction.DevelopmentTools)binding.gameObject.SetActive(visible);
            // Keep compatibility with older, directly bound authored buttons.
            foreach(var button in GetComponentsInChildren<Button>(true))
                for(int i=0;i<button.onClick.GetPersistentEventCount();i++)
                    if(button.onClick.GetPersistentMethodName(i)==nameof(OpenDevelopmentTools))button.gameObject.SetActive(visible);
        }
        private void InitializeDevelopmentTools()
        {
            bool visible = PlayerPrefs.GetInt(DevelopmentFpsKey, 0) != 0;
            if (fpsLabel != null) fpsLabel.transform.parent.gameObject.SetActive(visible);
            if (developmentFps != null) developmentFps.SetIsOnWithoutNotify(visible);
        }
        public void OpenDevelopmentTools()
        {
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            return;
#else
            if (developmentTools == null) return;
            StopDevelopmentSolver();
            if (manager.State == GameManager.GameState.Playing) manager.PauseGame();
            InitializeDevelopmentTools();
            Show(developmentTools);
            RefreshDevelopmentStatus();
#endif
        }
        public void CloseDevelopmentTools() { StopDevelopmentSolver(); Show(settings); }
        public void SetDevelopmentFps(bool visible)
        {
            PlayerPrefs.SetInt(DevelopmentFpsKey, visible ? 1 : 0); PlayerPrefs.Save();
            if (fpsLabel != null) fpsLabel.transform.parent.gameObject.SetActive(visible);
        }
        public void RefillDevelopmentPowerUps()
        {
            var powers=manager!=null?manager.PowerUps:null;
            if (powers == null || powers.settings == null) { developmentMessage = "Power-up settings are unavailable."; RefreshDevelopmentStatus(); return; }
            bool saved = powers.RefillStartingPowerUps();
            developmentMessage = saved ? "Power-ups refilled." : "Refill could not be saved. Try again.";
            RefreshDevelopmentStatus();
        }
        private bool solverIsDevelopment;
        private bool solverTransitioning,solverResumeBlocked;
        private string economicSolverActivation;
        public void StartDevelopmentSolver()=>StartEconomicSolver(true);
        private void StartPlayerAutoSolver()=>StartEconomicSolver(false);
        private void TryResumeEconomicSolver()
        {
            if(solverTransitioning||solverResumeBlocked||autoSolverPlaybackActive||developmentSolver!=null||manager==null||!PowerUpGameplayVisible||!manager.CanSolverStep||!Economy.EconomyService.HasPendingSolver(manager.EconomyAttempt))return;
            StartEconomicSolver(false,true);
        }
        private void StartEconomicSolver(bool development,bool resume=false)
        {
            if(solverTransitioning||!development&&!resume&&AutoSolverCount<=0)return;
            solverTransitioning=true;
            try
            {
                if(resume)SuspendEconomicSolver();else StopDevelopmentSolver();
                if(manager.IsLoading||manager.State!=GameManager.GameState.Playing||!manager.BoardManager.HasActiveBoard)
                {developmentMessage="Start or Continue an unfinished level first.";RefreshDevelopmentStatus();return;}
                solverIsDevelopment=development;economicSolverActivation=resume?manager.EconomyAttempt.solverActivationId:null;
                autoSolverPlaybackActive=true;CancelAutoSolverBudgetCheck();RefreshAutoSolverAvailability();
                manager.PowerUps?.CancelActivePowerUp();manager.BoardManager.SetBoardVisible(true);Show(hud);manager.SetSolverInputLocked(true);
                developmentSolver=StartCoroutine(GuardSolverPlayback());
            }
            finally{solverTransitioning=false;}
        }
        public void SuspendEconomicSolver()
        {
            solverResumeBlocked=true;
            if(developmentCancellation!=null){try{developmentCancellation.Cancel();}catch(ObjectDisposedException){}developmentCancellation=null;}
            if(developmentSolver!=null){StopCoroutine(developmentSolver);developmentSolver=null;developmentMessage="Stopped.";}
            economicSolverActivation=null;autoSolverPlaybackActive=false;
        }
        public void StopDevelopmentSolver()
        {
            string activation=economicSolverActivation;
            if(string.IsNullOrEmpty(activation)&&manager!=null&&Economy.EconomyService.HasPendingSolver(manager.EconomyAttempt))activation=manager.EconomyAttempt.solverActivationId;
            SuspendEconomicSolver();
            if(!string.IsNullOrEmpty(activation))Economy.EconomyService.EndSolver(activation,false);
            if(manager!=null)manager.SetSolverInputLocked(false);
            RefreshAutoSolverAvailability();RefreshDevelopmentStatus();
        }
        private IEnumerator GuardSolverPlayback()
        {
            var playback=RunDevelopmentSolver();
            while(true)
            {
                bool next;object current=null;
                try{next=playback.MoveNext();if(next)current=playback.Current;}
                catch(Exception error){Debug.LogException(error);FinishDevelopmentSolver("Solver playback failed safely.",true);yield break;}
                if(!next)yield break;
                yield return current;
            }
        }
        private IEnumerator RunDevelopmentSolver()
        {
            // Assign the coroutine handle before a cached plan can fail or finish synchronously.
            yield return null;
            developmentMessage = "Calculating…";
            while (manager.State == GameManager.GameState.Playing && (manager.IsLoading || !manager.CanSolverStep || Time.time < manager.BoardManager.VisualsSettledAt)) yield return null;
            if (manager.State != GameManager.GameState.Playing) { FinishDevelopmentSolver("Level is no longer playing."); yield break; }
            var board = manager.BoardManager;
            if (!board.TryCreateSolverSnapshot(out var snapshot)) { FinishDevelopmentSolver("Board could not be read.",true); yield break; }
            string attempt = manager.CurrentAchievementAttempt?.id;
            int moves = manager.MoveCount;
            long revision = board.PowerUpRevision;
            int[] logicalTargets=null,colors=null;
            bool savedPlan=!string.IsNullOrEmpty(economicSolverActivation)&&Economy.EconomyService.TryGetPendingSolverPlan(manager.EconomyAttempt,moves,out logicalTargets,out colors);
            RegionGraph graph=null;SolverResult result=null;
            if(!savedPlan&&!TryGetAutoSolverPlan(out graph,out result))
            {
                var cancellation = new CancellationTokenSource(); developmentCancellation = cancellation;
                var task = Task.Run(() =>
                {
                    try
                    {
                        if (!RegionGraph.TryBuild(snapshot, out var calculatedGraph, cancellation.Token)) return ((RegionGraph)null, (SolverResult)null);
                        return (calculatedGraph, MoveSolver.Solve(calculatedGraph, new MoveSolverSettings(), true, cancellation.Token));
                    }
                    finally { cancellation.Dispose(); }
                });
                _ = task.ContinueWith(t => { var ignored = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                while (!task.IsCompleted) yield return null;
                developmentCancellation = null;
                if (task.IsFaulted) { Debug.LogException(task.Exception); FinishDevelopmentSolver("Solver failed. Try again.",true); yield break; }
                if (task.IsCanceled) { FinishDevelopmentSolver("Stopped."); yield break; }
                (graph, result) = task.Result;
            }
            if(savedPlan)
            {
                if(!ValidateResumedPlan(snapshot,logicalTargets,colors)){FinishDevelopmentSolver("Saved solver plan could not be validated.",true);yield break;}
            }
            else
            {
                if(graph==null||result==null||!result.SolutionValidated){FinishDevelopmentSolver("No validated solution found.",true);yield break;}
                logicalTargets=new int[result.BestMoveCount];colors=(int[])result.BestColorSequence.Clone();
                for(int i=0;i<logicalTargets.Length;i++)logicalTargets[i]=graph.RepresentativeLogicalIndices[result.BestRegionSequence[i]];
            }
            if (logicalTargets.Length > manager.CurrentMoveBudget - manager.MoveCount)
            { FinishDevelopmentSolver($"Needs {logicalTargets.Length} moves; only {manager.CurrentMoveBudget-manager.MoveCount} remain.",true); yield break; }
            for (int i = 0; i < logicalTargets.Length; i++)
            {
                while (!manager.IsLoading && manager.State == GameManager.GameState.Playing &&
                    (!manager.CanSolverStep || Time.time < board.VisualsSettledAt)) yield return null;
                if (manager.CurrentAchievementAttempt?.id != attempt || manager.IsLoading || manager.State != GameManager.GameState.Playing || manager.MoveCount != moves || board.PowerUpRevision != revision)
                { FinishDevelopmentSolver("Board changed. Start solver again.",true); yield break; }
                var cell = board.CellAtLogical(logicalTargets[i]);
                if (cell == null) { FinishDevelopmentSolver("Solver target is unavailable.",true); yield break; }
                developmentMessage = $"Solving {i+1} / {logicalTargets.Length}";
                // Charge once, only when the validated plan is ready to play its first move.
                if(i==0&&string.IsNullOrEmpty(economicSolverActivation))
                {
                    if(!manager.BeginEconomicSolver(solverIsDevelopment,out var activationError,logicalTargets,colors)){FinishDevelopmentSolver(activationError??"Activation could not be saved.");yield break;}
                    economicSolverActivation=manager.EconomyAttempt.solverActivationId;
                }
                manager.ExecuteEconomicSolverMove(cell, colors[i]);
                if (manager.MoveCount != moves + 1) { FinishDevelopmentSolver("Move was not accepted. Start solver again.",true); yield break; }
                moves = manager.MoveCount; revision = board.PowerUpRevision;
                yield return new WaitForSecondsRealtime(.4f);
            }
            bool completed=manager.State == GameManager.GameState.Won;
            FinishDevelopmentSolver(completed ? "Level completed." : "The validated solution did not finish the level. Auto Solver refunded.",!completed);
        }
        private static bool ValidateResumedPlan(BoardSnapshot snapshot,int[] targets,int[] colors)
        {
            if(targets==null||colors==null||targets.Length==0||targets.Length!=colors.Length||!RegionGraph.TryBuild(snapshot,out var graph))return false;
            var regions=new System.Collections.Generic.Dictionary<int,int>();
            var indices=snapshot.LogicalIndices;
            for(int i=0;i<indices.Length;i++)regions[indices[i]]=graph.VoxelRegionIds[i];
            var moves=new SolverMove[targets.Length];
            for(int i=0;i<targets.Length;i++){if(!regions.TryGetValue(targets[i],out int region))return false;moves[i]=new SolverMove(region,colors[i]);}
            return SolverValidator.Validate(graph,moves,out _);
        }
        private void FinishDevelopmentSolver(string message,bool technicalFailure=false)
        {
            if(!string.IsNullOrEmpty(economicSolverActivation))Economy.EconomyService.EndSolver(economicSolverActivation,technicalFailure);
            economicSolverActivation=null;developmentMessage=message;developmentSolver=null;autoSolverPlaybackActive=false;
            if(manager!=null)manager.SetSolverInputLocked(false);RefreshAutoSolverAvailability();RefreshDevelopmentStatus();
        }
        public void RestartDevelopmentLevel()
        {
            StopDevelopmentSolver();
            if (manager.IsLoading || !manager.BoardManager.HasActiveBoard)
            { developmentMessage = "Load a level first."; RefreshDevelopmentStatus(); return; }
            Restart();
        }
        public void NextDevelopmentLevel()
        {
            StopDevelopmentSolver();
            if (manager.NumberedLevel <= 0 || manager.NumberedLevel >= LevelProgression.LevelCount || !LevelProgression.Get(manager.NumberedMode, (int)manager.SelectedDifficulty, manager.NumberedLevel).completed)
            { developmentMessage = "Complete the current numbered level first. The final level has no next level."; RefreshDevelopmentStatus(); return; }
            if(!manager.StartNumberedLevel(manager.NumberedMode,(int)manager.SelectedDifficulty,manager.NumberedLevel+1))return;
            started=true;Show(loading);
        }
        public void AddDevelopmentAutoSolver()
        {
            manager?.MarkDevelopmentEconomy();
            developmentMessage=AutoSolverInventory.Add(1)?"Auto Solver added.":AutoSolverInventory.LastError;
            RefreshDevelopmentStatus();
        }
        private void RefreshDevelopmentStatus()
        {
            if (developmentStatus == null || manager == null) return;
            developmentStatus.text = (manager.NumberedLevel > 0 ? "LEVEL " + manager.NumberedLevel : "CUSTOM LEVEL") +
                "\nMoves: " + manager.MoveCount + " / " + manager.CurrentMoveBudget + "   Time: " + GameManager.FormatElapsedTime(manager.ElapsedSeconds) +
                "\n" + developmentMessage + "\nMerge: " + PowerUpInventory.Quantity(PowerUpKind.ColorMerge) +
                "   Hint: " + PowerUpInventory.Quantity(PowerUpKind.SmartHint) + "   Blast: " + PowerUpInventory.Quantity(PowerUpKind.ColorBlast) + "   Undo: " + PowerUpInventory.Quantity(PowerUpKind.Undo);
        }
#if UNITY_EDITOR
        public void BuildDevelopmentToolsForEditor()
        {
            if(Application.isPlaying)return;
            if(developmentTools!=null){EnsureDevelopmentAutoSolverButtonForEditor();return;}
            uiSkin = Resources.Load<UISkin>("FloodUISkin");
            var settingsContent = settings.transform.Find("Content") ?? settings.transform;
            var entry = AddButton(settingsContent, "DEVELOPMENT TOOLS", new Vector2(0,-410), new Vector2(650,78), Panel, () => { }, 28);
            UnityEventTools.AddPersistentListener(entry.onClick, OpenDevelopmentTools);
            foreach(var button in settingsContent.GetComponentsInChildren<Button>(true))
            {
                var text=button.GetComponentInChildren<TMP_Text>(true);
                if(text!=null&&text.text=="BACK")((RectTransform)button.transform).anchoredPosition=new Vector2(0,-530);
            }
            developmentTools = ModalScreen("DevelopmentTools");
            var content = MakeRect("Content", developmentTools.transform, new Vector2(.5f,.5f), new Vector2(.5f,.5f), Vector2.zero,new Vector2(1080,1920));
            content.AddComponent<UIFit>();
            AddText(content.transform,"DEVELOPMENT TOOLS",44,FontStyles.Bold,new Vector2(0,650),new Vector2(950,80));
            developmentStatus=AddText(content.transform,"Ready.",28,FontStyles.Normal,new Vector2(0,455),new Vector2(900,220),Muted,true);
            DevelopmentEditorButton(content.transform,"START AUTO SOLVER",230,StartDevelopmentSolver);
            DevelopmentEditorButton(content.transform,"STOP SOLVER",120,StopDevelopmentSolver);
            DevelopmentEditorButton(content.transform,"RESTART LEVEL",10,RestartDevelopmentLevel);
            DevelopmentEditorButton(content.transform,"NEXT LEVEL",-100,NextDevelopmentLevel);
            DevelopmentEditorButton(content.transform,"REFILL POWER-UPS",-210,RefillDevelopmentPowerUps);
            var toggleRoot=MakeRect("ShowFPS",content.transform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(0,-340),new Vector2(700,80));
            var background=MakeImage("Box",toggleRoot.transform,new Vector2(-260,0),new Vector2(60,60),Panel).GetComponent<Image>();
            var check=MakeImage("Check",background.transform,Vector2.zero,new Vector2(38,38),Accent).GetComponent<Image>();
            developmentFps=toggleRoot.AddComponent<Toggle>();developmentFps.targetGraphic=background;developmentFps.graphic=check;
            AddText(toggleRoot.transform,"SHOW FPS",30,FontStyles.Bold,new Vector2(50,0),new Vector2(500,80));
            UnityEventTools.AddPersistentListener(developmentFps.onValueChanged,SetDevelopmentFps);
            DevelopmentEditorButton(content.transform,"BACK",-500,CloseDevelopmentTools);
            EnsureDevelopmentAutoSolverButtonForEditor();
            developmentTools.SetActive(false);
        }
        private void EnsureDevelopmentAutoSolverButtonForEditor()
        {
            var buttons=developmentTools.GetComponentsInChildren<Button>(true);
            Button refill=null,back=null;
            foreach(var button in buttons)
                for(int i=0;i<button.onClick.GetPersistentEventCount();i++)
                {
                    string method=button.onClick.GetPersistentMethodName(i);
                    if(method==nameof(AddDevelopmentAutoSolver))return;
                    if(method==nameof(RefillDevelopmentPowerUps))refill=button;
                    if(method==nameof(CloseDevelopmentTools))back=button;
                }
            if(refill==null)throw new InvalidOperationException("Development Tools needs its authored refill button.");
            var added=Instantiate(refill,refill.transform.parent,false);added.name="AddAutoSolverButton";
            added.onClick=new Button.ButtonClickedEvent();UnityEventTools.AddPersistentListener(added.onClick,AddDevelopmentAutoSolver);
            added.GetComponentInChildren<TMP_Text>(true).text="ADD AUTO SOLVER";
            var rect=(RectTransform)added.transform;var reference=(RectTransform)refill.transform;
            rect.anchoredPosition=new Vector2(reference.anchoredPosition.x,reference.anchoredPosition.y-110);
            if(developmentFps!=null)
            {
                var fps=(RectTransform)developmentFps.transform;fps.anchoredPosition=new Vector2(fps.anchoredPosition.x,rect.anchoredPosition.y-130);
                if(back!=null){var b=(RectTransform)back.transform;b.anchoredPosition=new Vector2(b.anchoredPosition.x,fps.anchoredPosition.y-160);}
            }
        }
        private void DevelopmentEditorButton(Transform parent,string label,float y,UnityEngine.Events.UnityAction action)
        {
            var button=AddButton(parent,label,new Vector2(0,y),new Vector2(720,86),Panel,() => { },29);
            UnityEventTools.AddPersistentListener(button.onClick,action);
        }
#endif
    }
}
