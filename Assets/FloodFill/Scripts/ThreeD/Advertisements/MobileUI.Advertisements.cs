using TMPro;
using System.Linq;
using FloodFill.ThreeD.Economy;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        [Header("Advertisements")]
        [SerializeField] Button privacyOptionsButton,mainMenuSolverAd;
        [SerializeField] TMP_Text solverAdvertisementText,advertisementDiagnostics;
        [SerializeField] GameObject advertisementDeveloperPanel;
        [SerializeField] GameObject solverAdvertisementConfirmation,solverAdvertisementReward;
        [SerializeField] Image solverAdvertisementProgress,solverAdvertisementSecondProgress;
        [SerializeField] TMP_Text solverAdvertisementWatched;
        [SerializeField] Button solverAdvertisementConfirm;
        int solverAdvertisementStartingStock;
        bool solverAdvertisementRewardPresented,solverAdvertisementWaitingForAd;
        CanvasGroup advertisementInput;
        bool previousAdvertisementInput;
        string lastMoreMovesReceipt;
        bool applyingMoreMovesReward;
        private void InitializeAdvertisementsUI()
        {
            var ads=Advertisements.AdvertisementService.Instance;
            if(ads!=null)ads.Changed+=RefreshAdvertisementsUI;
            RefreshAdvertisementsUI();
        }
        private void DisposeAdvertisementsUI(){if(Advertisements.AdvertisementService.Instance!=null)Advertisements.AdvertisementService.Instance.Changed-=RefreshAdvertisementsUI;}
        public void RefreshAdvertisementsUI()
        {
            if(this==null)return;
            var ads=Advertisements.AdvertisementService.Instance;
            if(results!=null)
            {
                var more=results.GetComponentsInChildren<UIActionBinding>(true).FirstOrDefault(b=>b.action==UIAction.WatchMoreMovesAdvertisement);
                if(more!=null)more.GetComponent<Button>().interactable=manager!=null&&manager.CanRewardMoreMoves&&ads!=null&&ads.RewardAvailable(5,out _);
            }
            if(!applyingMoreMovesReward&&ads!=null&&!ads.FullScreenActive&&manager!=null&&manager.CanRewardMoreMoves)
            {
                // Earned can arrive after native closure. Inspect durable receipts first;
                // never reread the level save just because an unavailable ad refreshed UI.
                var receipt=Advertisements.AdvertisementLedger.Data?.transactions?.LastOrDefault(t=>t.placement==5&&t.earned&&t.delivered&&t.attemptId==manager.EconomyAttempt?.id);
                if(receipt!=null&&receipt.id!=lastMoreMovesReceipt)
                {
                    applyingMoreMovesReward=true;
                    try{if(manager.ResumeRewardedMoves()){lastMoreMovesReceipt=receipt.id;started=true;Show(hud);}}
                    finally{applyingMoreMovesReward=false;}
                }
            }
            if(privacyOptionsButton!=null)privacyOptionsButton.gameObject.SetActive(ads!=null&&ads.PrivacyOptionsRequired);
            bool developer=ads!=null&&ads.DeveloperToolsAvailable;
            if(advertisementDeveloperPanel!=null)
            {
                advertisementDeveloperPanel.SetActive(developer);
                if(developer)foreach(var button in advertisementDeveloperPanel.GetComponentsInChildren<Button>(true))button.interactable=ads.DeveloperTestingAllowed;
            }
            if(advertisementDiagnostics!=null&&developer)advertisementDiagnostics.text=ads.Diagnostics();
            if(mainMenuSolverAd!=null)
            {
                string state="Ad Unavailable";mainMenuSolverAd.interactable=ads!=null&&ads.RewardAvailable(4,out state)&&!Tutorial.TutorialPolicy.Active;
                if(solverAdvertisementText!=null)solverAdvertisementText.text="2 ADS = 1 SOLVER · "+(ads?.SolverProgress??0)+"/"+(ads?.Configuration?.solverAdsPerStock??2)+"\n"+state;
            }
            if(solverAdvertisementConfirmation!=null&&solverAdvertisementConfirmation.activeSelf)
            {
                int required=ads?.Configuration?.solverAdsPerStock??2;
                bool received=AutoSolverInventory.Count>solverAdvertisementStartingStock;
                int watched=received?required:Mathf.Clamp(ads?.SolverProgress??0,0,required);
                if(solverAdvertisementProgress!=null)solverAdvertisementProgress.fillAmount=watched>=1?1:0;
                if(solverAdvertisementSecondProgress!=null)solverAdvertisementSecondProgress.fillAmount=watched>=2?1:0;
                if(solverAdvertisementWatched!=null)solverAdvertisementWatched.text=watched+" / "+required+" ads watched";
                if(solverAdvertisementConfirm!=null)solverAdvertisementConfirm.interactable=!received&&ads!=null&&ads.RewardAvailable(4,out _);
                bool returningFromAd=solverAdvertisementWaitingForAd&&ads!=null&&!ads.FullScreenActive;
                if(returningFromAd)
                {
                    solverAdvertisementWaitingForAd=false;
                    if(!received)solverAdvertisementConfirmation.GetComponent<Advertisements.SolverAdvertisementPromptMotion>()?.Open();
                }
                // The ledger has already saved the stock before this UI notification.
                // Wait for the native ad to close, then show an acknowledgement only.
                if(received&&ads!=null&&!ads.FullScreenActive&&!solverAdvertisementRewardPresented&&solverAdvertisementReward!=null)
                {
                    solverAdvertisementRewardPresented=true;
                    if(returningFromAd)Show(solverAdvertisementReward);
                    else CloseSolverAdvertisementPrompt(solverAdvertisementConfirmation,()=>Show(solverAdvertisementReward));
                }
            }
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            // Existing development tools are intentionally unavailable in public builds.
            foreach(var button in GetComponentsInChildren<Button>(true))
                for(int i=0;i<button.onClick.GetPersistentEventCount();i++)
                    if(button.onClick.GetPersistentMethodName(i)==nameof(OpenDevelopmentTools))button.gameObject.SetActive(false);
#endif
        }
        public void SetAdvertisementInputBlocked(bool blocked)
        {
            if(!blocked){if(advertisementInput!=null)advertisementInput.interactable=previousAdvertisementInput;return;}
            if(advertisementInput==null)advertisementInput=GetComponent<CanvasGroup>();
            if(advertisementInput==null)advertisementInput=gameObject.AddComponent<CanvasGroup>();
            if(blocked){previousAdvertisementInput=advertisementInput.interactable;advertisementInput.interactable=false;}
            else advertisementInput.interactable=previousAdvertisementInput;
        }
        public bool AdvertisementResultPresented=>!AppUpdateBlocking&&manager!=null&&manager.IsResultReady&&(victoryPopup!=null&&victoryPopup.gameObject.activeInHierarchy&&!victoryPopup.IsAnimating||results!=null&&results.activeInHierarchy);
        public bool AdvertisementRewardPopupOpen=>economyUI!=null&&economyUI.IsOpen;
        public bool AdvertisementRewardContext(int kind)=>manager!=null&&!manager.IsLoading&&!Tutorial.TutorialPolicy.Active&&(kind==5?results!=null&&results.activeInHierarchy&&manager.CanRewardMoreMoves:kind==4?(menu!=null&&menu.activeInHierarchy||solverAdvertisementConfirmation!=null&&solverAdvertisementConfirmation.activeInHierarchy):PowerUpGameplayVisible&&economyUI!=null&&economyUI.IsOpen);
        public void WatchMoreMovesAdvertisement()
        {
            if(manager==null||!manager.CanRewardMoreMoves)return;
            var ads=Advertisements.AdvertisementService.Instance;
            if(ads!=null)ads.ShowRewarded(Advertisements.RewardPlacement.MoreMoves,this);
        }
        public void OpenPrivacyOptions()=>Advertisements.AdvertisementService.Instance?.ShowPrivacyOptions(this);
        public void WatchSolverAdvertisement()
        {
            if(solverAdvertisementConfirmation==null||menu==null||!menu.activeInHierarchy||Tutorial.TutorialPolicy.Active||Advertisements.AdvertisementService.Instance?.FullScreenActive==true)return;
            solverAdvertisementStartingStock=AutoSolverInventory.Count;solverAdvertisementRewardPresented=false;solverAdvertisementWaitingForAd=false;
            Show(solverAdvertisementConfirmation);RefreshAdvertisementsUI();
        }
        public void ConfirmSolverAdvertisement()
        {
            if(solverAdvertisementConfirmation==null||!solverAdvertisementConfirmation.activeInHierarchy||AutoSolverInventory.Count>solverAdvertisementStartingStock)return;
            if(solverAdvertisementWaitingForAd)return;
            CloseSolverAdvertisementPrompt(solverAdvertisementConfirmation,()=>{
                var ads=Advertisements.AdvertisementService.Instance;
                // Reserving the reward emits inventory changes before the ad owns full screen.
                // Mark the return only after Show succeeds, so that is not mistaken for closure.
                solverAdvertisementWaitingForAd=ads!=null&&ads.ShowRewarded(Advertisements.RewardPlacement.AutoSolver,this);
                if(!solverAdvertisementWaitingForAd)
                {
                    solverAdvertisementWaitingForAd=false;
                    solverAdvertisementConfirmation.GetComponent<Advertisements.SolverAdvertisementPromptMotion>()?.Open();
                    RefreshAdvertisementsUI();
                }
            });
        }
        public void CancelSolverAdvertisement()
        {
            if(solverAdvertisementConfirmation!=null&&solverAdvertisementConfirmation.activeInHierarchy&&Advertisements.AdvertisementService.Instance?.FullScreenActive!=true)CloseSolverAdvertisementPrompt(solverAdvertisementConfirmation,()=>Show(menu));
        }
        public void AcknowledgeSolverAdvertisement()
        {
            if(solverAdvertisementReward==null||!solverAdvertisementReward.activeInHierarchy||Advertisements.AdvertisementService.Instance?.FullScreenActive==true)return;
            var motion=solverAdvertisementReward.GetComponent<Advertisements.SolverAdvertisementPromptMotion>();
            if(motion!=null&&motion.IsClosing)return;
            var icon=solverAdvertisementReward.GetComponentsInChildren<Image>(true).FirstOrDefault(i=>i.name=="SolverIcon");
            var target=gameplayAutoSolverButton!=null?(RectTransform)gameplayAutoSolverButton.transform:
                hud.GetComponentsInChildren<UIActionBinding>(true).FirstOrDefault(b=>b.action==UIAction.PromptAutoSolver)?.transform as RectTransform;
            RewardFlight.Play(this,RewardFlight.Capture(icon,6,"+1",target));
            CloseSolverAdvertisementPrompt(solverAdvertisementReward,()=>Show(menu),icon);
        }
        static void CloseSolverAdvertisementPrompt(GameObject prompt,System.Action completed,Image flyingIcon=null)
        {
            var motion=prompt.GetComponent<Advertisements.SolverAdvertisementPromptMotion>();
            if(motion!=null)motion.Close(completed,flyingIcon);else completed();
        }
        public void ResetSolverAdsCooldown()
        {
            var ads=Advertisements.AdvertisementService.Instance;
            if(ads==null||!ads.DeveloperTestingAllowed||ads.FullScreenActive)return;
            developmentMessage=ads.DeveloperResetSolverAdsCooldown()?"Solver ads cooldown reset.":"Solver ads cooldown could not be reset.";
            RefreshDevelopmentStatus();RefreshAdvertisementsUI();
        }
        public void ReloadAdvertisements()=>Advertisements.AdvertisementService.Instance?.DeveloperReload();
        public void ResetAdvertisementCounters()=>Advertisements.AdvertisementService.Instance?.DeveloperResetCounters(false);
        public void ResetSolverAdvertisementProgress()=>Advertisements.AdvertisementService.Instance?.DeveloperResetCounters(true);
        public void ResetInterstitialCounter()=>Advertisements.AdvertisementService.Instance?.DeveloperResetInterstitial();
        public void ResetConsentForTesting()=>Advertisements.AdvertisementService.Instance?.DeveloperResetConsent();
        public void OpenAdvertisementDiagnostics(){if(Advertisements.AdvertisementService.Instance?.DeveloperTestingAllowed!=true)return;if(advertisementDeveloperPanel!=null)advertisementDeveloperPanel.SetActive(true);}
    }
}
