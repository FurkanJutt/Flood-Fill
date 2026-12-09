using DG.Tweening;
using FloodFill.ThreeD.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace FloodFill.ThreeD
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodLevelSelection3D")]
    public sealed class LevelSelection : MonoBehaviour
    {
        public Button home, previous, next;
        public Button[] modes, difficulties, dots;
        public Image[] dotImages;
        public Sprite dotNormal, dotSelected;
        public TMP_Text completed, percentage;
        public Image fill;
        public LevelButton levelPrefab;
        public RectTransform grid;
        public LevelRules rules;
        public GameObject restartPrompt;
        public Button restartContinue, restartBack;
        public CanvasGroup navigationContent;
        public RectTransform restartCard;
        [Header("Items Coming Soon")]
        public GameObject itemsComingSoon;
        public GameObject[] itemsLevelContent;
        private bool[] authoredContentActive;
        private int pendingMode, pendingDifficulty, pendingLevel;
        public int Mode { get; private set; }
        public int Difficulty { get; private set; }
        public int Page { get; private set; }
        private MobileUI owner;
        private readonly int[] pages = new int[12];
        private LevelButton[] tiles;
        private void Awake()
        {
            owner = GetComponentInParent<MobileUI>();
            if(itemsLevelContent!=null){authoredContentActive=new bool[itemsLevelContent.Length];for(int i=0;i<itemsLevelContent.Length;i++)authoredContentActive[i]=itemsLevelContent[i]!=null&&itemsLevelContent[i].activeSelf;}
            for (int i = 0; i < pages.Length; i++) pages[i] = -1;
            Mode = rules != null ? rules.defaultMode : 0; Difficulty = rules != null ? rules.defaultDifficulty : 0;
            if (restartContinue != null) restartContinue.onClick.AddListener(ConfirmRestart);
            if (restartBack != null) restartBack.onClick.AddListener(DismissRestartPrompt);
            home.onClick.AddListener(() => owner.LevelSelectionHome());
            previous.onClick.AddListener(() => SetPage(Page - 1)); next.onClick.AddListener(() => SetPage(Page + 1));
            for (int i = 0; i < modes.Length; i++) { int index = i; modes[i].onClick.AddListener(() => Select(index, Difficulty)); }
            for (int i = 0; i < difficulties.Length; i++) { int index = i; difficulties[i].onClick.AddListener(() => Select(Mode, index)); }
            for (int i = 0; i < dots.Length; i++) { int index = i; dots[i].onClick.AddListener(() => SetPage(index)); }
            tiles = grid.GetComponentsInChildren<LevelButton>(true);
            if (tiles.Length == 0) { tiles = new LevelButton[30]; for (int i = 0; i < 30; i++) tiles[i] = Instantiate(levelPrefab, grid); }
        }
        private void OnEnable()
        {
            CloseRestartPrompt();
            LevelProgression.Changed+=ProgressionChanged;
            if (tiles == null) return;
            foreach (Button b in GetComponentsInChildren<Button>(true)) AudioManager.Instance?.BindControl(b, b.name);
            Select(Mode, Difficulty);
        }
        public void Open(int mode, int difficulty)
        {
            if (tiles != null) Select(mode, difficulty);
        }
        public void Select(int mode, int difficulty)
        {
            Mode = Mathf.Clamp(mode,0,2); Difficulty = Mathf.Clamp(difficulty,0,3);
            int saved = pages[Mode * 4 + Difficulty];
            Page = Mathf.Clamp(saved >= 0 ? saved : (LevelProgression.Next(Mode,Difficulty)-1)/30,0,LevelProgression.ConfiguredPageCount-1);
            Refresh();
        }
        public void SetPage(int page)
        {
            if(Mode==2)return;
            Page = Mathf.Clamp(page,0,LevelProgression.ConfiguredPageCount-1); pages[Mode*4+Difficulty] = Page; Refresh();
            TouchInput.ShowFeedback(grid);
        }
        public void StartLevel(int level)
        {
            if(Mode==2)return;
            if(pendingLevel!=0)return;
            var denied=LevelProgression.LevelLockMessage(Mode,Difficulty,level);
            if(denied!=null){LevelProgression.Notify(denied);return;}
            if (owner.WouldRestartSavedLevel(Mode,Difficulty,level))
            {
                if (restartPrompt == null) { Debug.LogError("Install the level restart confirmation UI before restarting a saved level.", this); return; }
                pendingMode = Mode; pendingDifficulty = Difficulty; pendingLevel = level;
                if (navigationContent != null) { navigationContent.interactable = false; navigationContent.blocksRaycasts = false; }
                GetComponent<ScreenEntrance>()?.Stop();
                restartPrompt.SetActive(true); restartPrompt.transform.SetAsLastSibling();
                AudioSignals.Popup(true);
                if (restartCard != null&&restartPrompt.GetComponent<PromptMotion>()==null) { TouchInput.ShowFeedback(restartCard); }
                EventSystem.current?.SetSelectedGameObject(restartBack.gameObject);
                return;
            }
            owner.StartSelectedLevel(Mode,Difficulty,level);
        }
        private void ConfirmRestart()
        {
            if (pendingLevel == 0) return;
            int mode = pendingMode, difficulty = pendingDifficulty, level = pendingLevel;
            AnimateRestartDismissal(()=>{
                if(!isActiveAndEnabled||pendingLevel!=level||pendingMode!=mode||pendingDifficulty!=difficulty)return;
                CloseRestartPrompt();owner.StartSelectedLevel(mode,difficulty,level);
            });
        }
        private void DismissRestartPrompt()
        {
            if(restartPrompt!=null&&restartPrompt.activeSelf)AnimateRestartDismissal(CloseRestartPrompt);
        }
        private void AnimateRestartDismissal(System.Action completed)
        {
            var motion=restartPrompt.GetComponent<PromptMotion>();
            if(motion!=null)motion.Close(completed);else completed();
        }
        private void CloseRestartPrompt()
        {
            bool wasOpen = restartPrompt != null && restartPrompt.activeSelf;
            pendingLevel = 0;
            if (restartPrompt != null) restartPrompt.SetActive(false);
            if (navigationContent != null) { navigationContent.interactable = true; navigationContent.blocksRaycasts = true; }
            if (restartCard != null) { restartCard.DOKill(); restartCard.localScale = Vector3.one; }
            if (wasOpen) AudioSignals.Popup(false);
            EventSystem.current?.SetSelectedGameObject(null);
        }
        private void OnDisable(){LevelProgression.Changed-=ProgressionChanged;CloseRestartPrompt();}
        private void ProgressionChanged(){if(tiles!=null)Refresh();}
        public void Refresh()
        {
            GetComponent<ScreenEntrance>()?.Stop();
            for (int i=0;i<modes.Length;i++) modes[i].GetComponent<UIState>()?.Apply(i==Mode);
            bool unavailable=Mode==2;
            if(itemsComingSoon!=null)itemsComingSoon.SetActive(unavailable);
            if(itemsLevelContent!=null)for(int i=0;i<itemsLevelContent.Length;i++)
                if(itemsLevelContent[i]!=null)itemsLevelContent[i].SetActive(!unavailable&&(authoredContentActive==null||authoredContentActive[i]));
            if(unavailable){fill.DOKill();return;}
            for (int i=0;i<4;i++)
            {
                difficulties[i].GetComponent<UIState>()?.Apply(i==Difficulty);
                bool activePage = i == Page;
                dots[i].gameObject.SetActive(i<LevelProgression.ConfiguredPageCount);
                dotImages[i].sprite = activePage ? dotSelected : dotNormal;
                dotImages[i].rectTransform.sizeDelta = Vector2.one * (activePage ? 44.0521f : 22f);
            }
            int count = LevelProgression.Completed(Mode,Difficulty);
            completed.text=count+" / "+LevelProgression.LevelCount+" COMPLETED";percentage.text=Mathf.RoundToInt(count*100f/LevelProgression.LevelCount)+"%";
            fill.DOKill(); fill.color = rules != null ? rules.progressColor : Color.cyan;
            fill.DOFillAmount(count/(float)LevelProgression.LevelCount,.3f).SetUpdate(true);
            previous.interactable = Page>0; next.interactable = Page<LevelProgression.ConfiguredPageCount-1;
            for (int i=0;i<30;i++) { int level=Page*30+i+1; tiles[i].gameObject.SetActive(level<=LevelProgression.LevelCount); if(level<=LevelProgression.LevelCount) tiles[i].Bind(this,level); }
        }
        private void OnDestroy() { fill.DOKill(); grid.DOKill(); }
    }
}
