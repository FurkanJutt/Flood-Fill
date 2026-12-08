using System;
using System.Linq;
using DG.Tweening;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Audio;
using FloodFill.ThreeD.PowerUps;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Economy
{
    /// <summary>Controls authored reusable popup instances; never builds graphics at runtime.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodEconomyUI3D")]
    public sealed partial class EconomyUI:MonoBehaviour,IPointerClickHandler
    {
        public EconomyVisuals visuals;
        public GameObject replenishment,rewardPopup;
        public RectTransform replenishmentCard,rewardPanel;
        public TMP_Text powerName,description,stock,coinPrice,diamondPrice,adLabel,adProgress,purchaseFeedback;
        public Image powerIcon;
        public Button buyCoins,buyDiamonds,watchAd,closePurchase;
        public TMP_Text achievementName,achievementDescription,completedTier,claimFeedback;
        public Image achievementIcon;
        public Image[] achievementStars;
        public EconomyRewardCard[] rewardCards;
        public Button claim,closeReward;
        [Min(.05f)] public float replenishmentOpenDuration=.32f;
        private Sequence purchaseAnimation;
        private CanvasGroup purchaseFade;
        private Vector3 purchasePosition,purchaseScale;
        private bool purchaseTransformCaptured,purchaseClosing;
        private MobileUI owner;
        private GameManager game;
        private int selectedKind=-1;
        private long offerRevision;
        private string offerToken,rewardId;
        private bool initialized,submitting,pauseHeld,stopping;
        private static readonly string[] Names={"Color Merge","Smart Hint","Color Blast","Undo","Auto Solver"};
        private static readonly string[] Descriptions={"Merge every block of one color into another color across the entire puzzle.","Reveal a recommended move.","Recolor a block and its neighbors.","Reverse the last move and return its move allowance.","Solve current level automatically."};
        public bool IsOpen=>IsRewardsSummaryOpen||(replenishment!=null&&replenishment.activeSelf)||(rewardPopup!=null&&rewardPopup.activeSelf);
        public void Initialize(MobileUI ui)
        {
            if(initialized)return;initialized=true;owner=ui;game=ui.EconomyGame;
            buyCoins.onClick.AddListener(()=>Buy(Currency.Coins));buyDiamonds.onClick.AddListener(()=>Buy(Currency.Diamonds));
            closePurchase.onClick.AddListener(DismissPurchase);closeReward.onClick.AddListener(DismissReward);claim.onClick.AddListener(Claim);
            rewardPopup.GetComponent<AchievementRewardPopup>()?.Initialize(this);
            InitializeRewardsSummary();
            watchAd.onClick.AddListener(WatchAdvertisement);watchAd.interactable=false;replenishment.SetActive(false);rewardPopup.SetActive(false);
            if(Advertisements.AdvertisementService.Instance!=null)Advertisements.AdvertisementService.Instance.Changed+=AdvertisementChanged;
            EconomyService.Changed+=Changed;
            foreach(var button in replenishment.GetComponentsInChildren<Button>(true).Concat(rewardPopup.GetComponentsInChildren<Button>(true)))AudioManager.Instance?.BindControl(button,button.name,false);
        }
        private void OnApplicationQuit(){stopping=true;}
        private void OnDisable()=>StopPurchaseAnimation();
        private void OnDestroy(){if(Advertisements.AdvertisementService.Instance!=null)Advertisements.AdvertisementService.Instance.Changed-=AdvertisementChanged;stopping=true;StopPurchaseAnimation();EconomyService.Changed-=Changed;ReleasePause(false);}
        private void HoldPause(){if(pauseHeld||game==null)return;pauseHeld=true;game.AcquireEconomyPause();}
        private void ReleasePause(bool resume){if(!pauseHeld)return;pauseHeld=false;if(game!=null)game.ReleaseEconomyPause(resume&&owner!=null&&owner.PowerUpGameplayVisible);}
        private void Present(GameObject popup,RectTransform card,bool feedback=true)
        {HoldPause();transform.SetAsLastSibling();popup.SetActive(true);popup.transform.SetAsLastSibling();if(feedback)TouchInput.ShowFeedback(card);AudioSignals.Popup(true);}
        private RectTransform PurchaseOrigin(int kind)
        {
            if(kind<3)
            {
                var bar=owner.GetComponentInChildren<PowerUpBar>(true);
                return bar!=null&&kind<bar.buttons.Length?bar.buttons[kind].transform as RectTransform:null;
            }
            if(kind==3)return owner.GetComponentInChildren<UndoButton>(true)?.transform as RectTransform;
            foreach(var action in owner.GetComponentsInChildren<UIActionBinding>(true))
                if(action.action==UIAction.PromptAutoSolver)return action.transform as RectTransform;
            return null;
        }
        private void AnimatePurchase(RectTransform origin)
        {
            StopPurchaseAnimation();Canvas.ForceUpdateCanvases();
            var card=replenishmentCard;purchasePosition=card.localPosition;purchaseScale=card.localScale;purchaseTransformCaptured=true;
            var targetPosition=purchasePosition;var targetScale=purchaseScale;
            var panel=card.GetComponent<ReplenishmentPanel>();
            if(selectedKind==3&&panel!=null)panel.UndoPose(origin,purchasePosition,purchaseScale,out targetPosition,out targetScale);
            PurchaseOriginPose(origin,out var startPosition,out var startScale);
            card.localScale=startScale;card.localPosition=startPosition;
            purchaseFade=card.GetComponent<CanvasGroup>();if(purchaseFade==null)purchaseFade=card.gameObject.AddComponent<CanvasGroup>();
            purchaseFade.DOKill();purchaseFade.alpha=.15f;
            float duration=Mathf.Max(.05f,replenishmentOpenDuration);
            purchaseAnimation=DOTween.Sequence().SetUpdate(true).SetLink(replenishment,LinkBehaviour.KillOnDisable)
                .Join(card.DOLocalMove(targetPosition,duration).SetEase(Ease.OutCubic))
                .Join(card.DOScale(targetScale,duration).SetEase(Ease.OutCubic))
                .Join(purchaseFade.DOFade(1,duration*.7f))
                .OnComplete(()=>{purchaseAnimation=null;purchaseTransformCaptured=selectedKind==3;});
        }
        private void PurchaseOriginPose(RectTransform origin,out Vector3 position,out Vector3 scale)
        {
            var card=replenishmentCard;
            if(origin==null){position=purchasePosition;scale=purchaseScale*.05f;return;}
            var sourceCorners=new Vector3[4];origin.GetWorldCorners(sourceCorners);
            float width=card.parent.TransformVector(card.localRotation*Vector3.right*card.rect.width*purchaseScale.x).magnitude;
            float height=card.parent.TransformVector(card.localRotation*Vector3.up*card.rect.height*purchaseScale.y).magnitude;
            float ratio=Mathf.Min(Vector3.Distance(sourceCorners[0],sourceCorners[3])/Mathf.Max(.001f,width),Vector3.Distance(sourceCorners[0],sourceCorners[1])/Mathf.Max(.001f,height));
            scale=purchaseScale*Mathf.Clamp(ratio,.001f,1);
            var center=card.parent.InverseTransformPoint(origin.TransformPoint(origin.rect.center));
            position=center-card.localRotation*Vector3.Scale(card.rect.center,scale);
        }
        public void OnPointerClick(PointerEventData eventData)
        {
            if(eventData.button!=PointerEventData.InputButton.Left)return;
            if(IsRewardsSummaryOpen)
            {
                if(!RectTransformUtility.RectangleContainsScreenPoint(rewardsSummary.panel,eventData.position,eventData.pressEventCamera))DismissRewardsSummary();
                return;
            }
            if(rewardPopup!=null&&rewardPopup.activeInHierarchy)
            {
                if(rewardPanel!=null&&!RectTransformUtility.RectangleContainsScreenPoint(rewardPanel,eventData.position,eventData.pressEventCamera))DismissReward();
                return;
            }
            if(replenishment==null||!replenishment.activeInHierarchy)return;
            if(!RectTransformUtility.RectangleContainsScreenPoint(replenishmentCard,eventData.position,eventData.pressEventCamera))DismissPurchase();
        }
        private void DismissPurchase()
        {
            if(replenishment==null||!replenishment.activeSelf||purchaseClosing)return;
            purchaseClosing=true;EconomyService.CancelPurchaseOffer(offerToken);
            // Reverse from the current pose, including when dismissed before opening finishes.
            StopPurchaseAnimation(false);purchaseTransformCaptured=true;
            PurchaseOriginPose(PurchaseOrigin(selectedKind),out var position,out var scale);
            RefreshPurchase();
            float duration=Mathf.Max(.05f,replenishmentOpenDuration);
            purchaseAnimation=DOTween.Sequence().SetUpdate(true).SetLink(replenishment,LinkBehaviour.KillOnDisable)
                .Join(replenishmentCard.DOLocalMove(position,duration).SetEase(Ease.InCubic))
                .Join(replenishmentCard.DOScale(scale,duration).SetEase(Ease.InCubic))
                .Join(purchaseFade.DOFade(0,duration))
                .OnComplete(()=>{purchaseAnimation=null;ClosePurchase(true);});
        }
        private void StopPurchaseAnimation(bool restore=true)
        {
            purchaseAnimation?.Kill();purchaseAnimation=null;
            if(restore&&purchaseTransformCaptured&&replenishmentCard!=null){replenishmentCard.localPosition=purchasePosition;replenishmentCard.localScale=purchaseScale;}
            if(restore&&purchaseFade!=null)purchaseFade.alpha=1;purchaseTransformCaptured=false;
        }
        public bool OpenPurchase(int kind)
        {
            if(!initialized||IsOpen||kind<0||kind>4||owner==null||!owner.PowerUpGameplayVisible||!game.CanChooseColor||!EconomyService.Ensure())return false;
            if(!EconomyService.CreatePurchaseOffer(game,kind,out offerToken,out offerRevision,out var error)){owner.SetPowerUpInstruction(error);return false;}
            selectedKind=kind;submitting=purchaseClosing=false;purchaseFeedback.text="";
            replenishmentCard.GetComponent<ReplenishmentPanel>()?.Select(kind);
            powerName.text=Names[kind];description.text=Descriptions[kind];powerIcon.sprite=visuals.powerUps[kind];
            RefreshPurchase();Present(replenishment,replenishmentCard,false);AnimatePurchase(PurchaseOrigin(kind));return true;
        }
        private void RefreshPurchase()
        {
            if(selectedKind<0)return;
            int k=selectedKind;var config=EconomyService.Config;
            stock.text="AVAILABLE: "+(k==4?AutoSolverInventory.Count:PowerUpInventory.Quantity((PowerUpKind)k));
            int coins=config.coinPrices[k],diamonds=config.diamondPrices[k];
            buyCoins.gameObject.SetActive(k<3&&coins>0);buyDiamonds.gameObject.SetActive(k<4&&diamonds>0);
            coinPrice.text=coins.ToString("N0");diamondPrice.text=diamonds.ToString("N0");
            int count=k==4?AutoSolverInventory.Count:PowerUpInventory.Quantity((PowerUpKind)k);
            bool capacity=count<config.maximumStock[k];
            buyCoins.interactable=!submitting&&!purchaseClosing&&capacity&&coins>0&&EconomyService.Coins>=coins;
            buyDiamonds.interactable=!submitting&&!purchaseClosing&&capacity&&diamonds>0&&EconomyService.Diamonds>=diamonds;
            var advertisements=Advertisements.AdvertisementService.Instance;
            string adState="Ad Unavailable";
            bool adReady=advertisements!=null&&advertisements.RewardAvailable(k,out adState);
            adLabel.text=adReady?"WATCH AD +"+(k<4?advertisements.Configuration.regularRewardQuantity[k]:1):adState;
            if(adProgress!=null)adProgress.text=k==4?"Two ads = 1 Auto Solver · "+(advertisements?.SolverProgress??0)+"/"+(advertisements?.Configuration?.solverAdsPerStock??2):"Each completed ad gives +1 "+Names[k];
            watchAd.interactable=k<4&&adReady&&!submitting&&!purchaseClosing;
            if(purchaseFeedback.text==""&&!submitting&&!purchaseClosing&&k<4&&!buyCoins.interactable&&!buyDiamonds.interactable)purchaseFeedback.text=!capacity?"Inventory is full.":k==3?"Not enough diamonds.":"Not enough coins or diamonds.";
        }
        public void AdvertisementChanged(){if(this!=null&&initialized&&replenishment!=null&&replenishment.activeSelf)RefreshPurchase();}
        private void WatchAdvertisement()
        {
            if(submitting||purchaseClosing||selectedKind<0||selectedKind>=4)return;
            Advertisements.AdvertisementService.Instance?.ShowRewarded((Advertisements.RewardPlacement)selectedKind,owner);
        }
        private void Buy(Currency currency)
        {
            if(submitting||purchaseClosing||!replenishment.activeSelf)return;submitting=true;RefreshPurchase();
            if(EconomyService.Purchase(selectedKind,currency,offerRevision,offerToken,out var error))
            {ClosePurchase(true);owner.SetPowerUpInstruction("Added ×1 "+Names[selectedKind]+". Press its button to use it.");}
            else {submitting=false;purchaseFeedback.text=error??"Purchase could not be saved.";RefreshPurchase();}
        }
        private void ClosePurchase(bool resume)
        {if(replenishment==null||!replenishment.activeSelf)return;StopPurchaseAnimation();purchaseClosing=false;replenishment.SetActive(false);EconomyService.CancelPurchaseOffer(offerToken);ReleasePause(resume);AudioSignals.Popup(false);}
        public void CloseForNavigation()
        {
            if(!initialized)return;
            ClosePurchase(false);
            CloseRewardsSummary(false);
            if(rewardPopup.activeSelf){rewardPopup.SetActive(false);rewardId=null;ReleasePause(false);}
        }
        public void ScreenChanged()
        {
            if(!initialized)return;
            if(replenishment.activeSelf)ClosePurchase(false);
            if(!owner.EconomySafeForRewards)CloseRewardsSummary(false);
            if(!owner.EconomySafeForRewards&&rewardPopup.activeSelf){rewardPopup.SetActive(false);rewardId=null;ReleasePause(false);}
        }
        private void Changed()
        {
            if(!initialized||stopping||!Application.isPlaying)return;
            if(replenishment.activeSelf)RefreshPurchase();
            if(IsRewardsSummaryOpen)RefreshRewardsSummary();
        }
        public bool BindRewardCards(long[] quantities)
        {
            // Layout edits can delete or duplicate slots without updating the outer prefab's references.
            var cards=rewardPopup.GetComponentsInChildren<EconomyRewardCard>(true).ToList();
            int needed=quantities.Count(q=>q>0);
            if(cards.Count==0){Debug.LogError("Achievement reward popup needs a reward card slot.",rewardPopup);return false;}
            while(cards.Count<needed)
            {
                var copy=Instantiate(cards[0],cards[0].transform.parent);copy.name="RewardSlot"+cards.Count;cards.Add(copy);
            }
            rewardCards=cards.ToArray();int slot=0;
            for(int kind=0;kind<quantities.Length;kind++)if(quantities[kind]>0)rewardCards[slot++].Bind(visuals.Icon(kind),quantities[kind],kind);
            while(slot<rewardCards.Length)rewardCards[slot++].gameObject.SetActive(false);
            return true;
        }
        public void OpenPendingReward()=>OpenRewardsSummary();
        public void OpenRewardForTier(string tier)
        {
            var service=AchievementService.Instance;if(service==null||!service.Ready)return;
            var saved=EconomyService.Reward(tier);
            var d=service.Engine.Catalog.achievements.FirstOrDefault(a=>a.tiers.Any(t=>t.id==tier));
            if(saved!=null){ShowReward(saved,d);return;}
            if(d==null||AchievementCard.IsHidden(d,service.Engine,service.settings))return;
            var t=d.tiers.First(entry=>entry.id==tier);
            var preview=new PendingReward{id=d.id+"/"+t.id,achievementId=d.id,tierId=t.id,name=d.name,description=t.description,tierNumber=d.tiers.IndexOf(t)+1,tierCount=d.tiers.Count,eligible=false,hidden=d.hidden};
            // Preview uses the same deterministic resolution without creating a claim or saving a ledger entry.
            preview.contents=EconomyRules.Resolve(EconomyService.AuthoredReward(d,t),EconomyService.Config.randomWeights,EconomyService.Data.profileId,preview.id);
            ShowReward(preview,d);
        }
        private void OpenReward(string id)
        {
            var service=AchievementService.Instance;if(service==null||!service.Ready)return;
            var reward=EconomyService.Rewards.FirstOrDefault(r=>r.id==id);if(reward==null)return;
            ShowReward(reward,service.Engine.Catalog.achievements.Find(a=>a.id==reward.achievementId));
        }
        private void ShowReward(PendingReward reward,AchievementDefinition d)
        {
            if(stopping||replenishment.activeSelf||submitting||owner==null||!owner.EconomySafeForRewards)return;
            var service=AchievementService.Instance;if(service==null||!service.Ready)return;
            if(IsRewardsSummaryOpen)rewardsSummary.gameObject.SetActive(false);
            bool completed=d!=null?d.tiers.Any(t=>t.id==reward.tierId&&service.Engine.Progress(d,t).completed):reward.eligible||reward.claimed;
            bool canClaim=completed&&reward.eligible&&!reward.claimed&&!reward.legacyClaimAmbiguous;
            rewardId=canClaim?reward.id:null;submitting=false;claimFeedback.text="";achievementName.text=reward.name;achievementDescription.text=reward.description;completedTier.text="TIER "+reward.tierNumber+(completed?" COMPLETED":"");
            achievementIcon.sprite=d!=null?service.Icon(d):visuals.powerUps[0];
            var quantities=new long[]{reward.contents.coins,reward.contents.diamonds,reward.contents.powerUps[0],reward.contents.powerUps[1],reward.contents.powerUps[2],reward.contents.powerUps[3],reward.contents.powerUps[4]};
            if(!BindRewardCards(quantities))return;
            rewardPopup.GetComponent<AchievementRewardPopup>()?.Bind(d,reward);
            var claimLabel=claim.GetComponentInChildren<TMP_Text>(true);
            if(claimLabel!=null)claimLabel.text=reward.claimed?"REWARD CLAIMED":"CLAIM REWARDS";
            claim.interactable=canClaim;Present(rewardPopup,rewardPanel);
        }
        private void Claim()
        {
            if(submitting||!rewardPopup.activeSelf||string.IsNullOrEmpty(rewardId))return;
            var flight=RewardFlight.Capture(rewardCards);
            submitting=true;claim.interactable=false;
            if(EconomyService.Claim(rewardId,out var error))
            {rewardPopup.SetActive(false);rewardId=null;ReleasePause(true);submitting=false;AudioSignals.Popup(false);RewardFlight.Play(owner,flight);}
            else {claimFeedback.text=error??"Reward could not be saved.";submitting=false;claim.interactable=true;}
        }
        private void DismissReward()
        {
            rewardPopup.SetActive(false);rewardId=null;ReleasePause(true);AudioSignals.Popup(false);
        }
    }
}
