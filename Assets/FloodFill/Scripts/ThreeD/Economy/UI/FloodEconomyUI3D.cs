using System;
using System.Collections.Generic;
using System.Linq;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Audio;
using FloodFill.ThreeD.PowerUps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Economy
{
    /// <summary>Controls authored reusable popup instances; never builds graphics at runtime.</summary>
    public sealed class FloodEconomyUI3D:MonoBehaviour
    {
        public FloodEconomyVisuals3D visuals;
        public GameObject replenishment,rewardPopup;
        public RectTransform replenishmentCard,rewardPanel;
        public TMP_Text powerName,description,stock,coinPrice,diamondPrice,adLabel,adProgress,purchaseFeedback;
        public Image powerIcon;
        public Button buyCoins,buyDiamonds,watchAd,closePurchase;
        public TMP_Text achievementName,achievementDescription,completedTier,claimFeedback;
        public Image achievementIcon;
        public Image[] achievementStars;
        public FloodEconomyRewardCard3D[] rewardCards;
        public Button claim,closeReward;
        private FloodFillMobileUI3D owner;
        private FloodFillGameManager3D game;
        private int selectedKind=-1;
        private long offerRevision;
        private string offerToken,rewardId;
        private bool initialized,submitting,pauseHeld,stopping;
        private readonly HashSet<string> dismissed=new HashSet<string>();
        private static readonly string[] Names={"Color Swap","Smart Hint","Color Blast","Undo","Auto Solver"};
        private static readonly string[] Descriptions={"Change one block's color.","Reveal a recommended move.","Recolor a block and its neighbors.","Reverse the last move and return its move allowance.","Solve this level with animated playback. Solver clears unlock the next level but give at most one star, no level currency or goals, and no performance records."};
        public bool IsOpen=>(replenishment!=null&&replenishment.activeSelf)||(rewardPopup!=null&&rewardPopup.activeSelf);
        public void Initialize(FloodFillMobileUI3D ui)
        {
            if(initialized)return;initialized=true;owner=ui;game=ui.EconomyGame;
            buyCoins.onClick.AddListener(()=>Buy(FloodCurrency3D.Coins));buyDiamonds.onClick.AddListener(()=>Buy(FloodCurrency3D.Diamonds));
            closePurchase.onClick.AddListener(()=>ClosePurchase(true));closeReward.onClick.AddListener(DismissReward);claim.onClick.AddListener(Claim);
            watchAd.interactable=false;replenishment.SetActive(false);rewardPopup.SetActive(false);
            FloodEconomyService3D.Changed+=Changed;
            foreach(var button in replenishment.GetComponentsInChildren<Button>(true).Concat(rewardPopup.GetComponentsInChildren<Button>(true)))FloodAudioManager.Instance?.BindControl(button,button.name,false);
        }
        private void OnApplicationQuit(){stopping=true;}
        private void OnDestroy(){stopping=true;FloodEconomyService3D.Changed-=Changed;ReleasePause(false);}
        private void HoldPause(){if(pauseHeld||game==null)return;pauseHeld=true;game.AcquireEconomyPause();}
        private void ReleasePause(bool resume){if(!pauseHeld)return;pauseHeld=false;if(game!=null)game.ReleaseEconomyPause(resume&&owner!=null&&owner.PowerUpGameplayVisible);}
        private void Present(GameObject popup,RectTransform card)
        {HoldPause();transform.SetAsLastSibling();popup.SetActive(true);popup.transform.SetAsLastSibling();FloodTouchInput3D.ShowFeedback(card);FloodAudioSignals.Popup(true);}
        public bool OpenPurchase(int kind)
        {
            if(!initialized||IsOpen||kind<0||kind>4||owner==null||!owner.PowerUpGameplayVisible||!game.CanChooseColor||!FloodEconomyService3D.Ensure())return false;
            if(!FloodEconomyService3D.CreatePurchaseOffer(game,kind,out offerToken,out offerRevision,out var error)){owner.SetPowerUpInstruction(error);return false;}
            selectedKind=kind;submitting=false;purchaseFeedback.text="";
            powerName.text=Names[kind];description.text=Descriptions[kind];powerIcon.sprite=visuals.powerUps[kind];
            RefreshPurchase();Present(replenishment,replenishmentCard);return true;
        }
        private void RefreshPurchase()
        {
            if(selectedKind<0)return;
            int k=selectedKind;var config=FloodEconomyService3D.Config;
            stock.text="AVAILABLE: "+(k==4?FloodAutoSolverInventory3D.Count:FloodPowerUpInventory3D.Quantity((FloodPowerUpKind)k));
            int coins=config.coinPrices[k],diamonds=config.diamondPrices[k];
            buyCoins.gameObject.SetActive(k<3&&coins>0);buyDiamonds.gameObject.SetActive(k<4&&diamonds>0);
            coinPrice.text="Purchase ×1 — "+coins+" coins";diamondPrice.text="Purchase ×1 — "+diamonds+" diamonds";
            int count=k==4?FloodAutoSolverInventory3D.Count:FloodPowerUpInventory3D.Quantity((FloodPowerUpKind)k);
            bool capacity=count<config.maximumStock[k];
            buyCoins.interactable=!submitting&&capacity&&coins>0&&FloodEconomyService3D.Coins>=coins;
            buyDiamonds.interactable=!submitting&&capacity&&diamonds>0&&FloodEconomyService3D.Diamonds>=diamonds;
            adLabel.text=k==4?"Watch Ad — "+config.futureAds.adsPerAutoSolver+" ads for ×1":k==3?"Watch Ad — Get ×"+config.futureAds.undoFirst:"Watch Ad — Get ×"+(k==0?config.futureAds.swapReward:k==1?config.futureAds.hintReward:config.futureAds.blastReward);
            // This optional placeholder may be removed from a customized popup.
            if(adProgress!=null)adProgress.text=k==4?"0/"+config.futureAds.adsPerAutoSolver+" advertisements · Hidden achievement rewards also available":"Advertisements coming later";
            watchAd.interactable=false;
            if(purchaseFeedback.text==""&&!submitting&&k<4&&!buyCoins.interactable&&!buyDiamonds.interactable)purchaseFeedback.text=!capacity?"Inventory is full.":k==3?"Not enough diamonds.":"Not enough coins or diamonds.";
        }
        private void Buy(FloodCurrency3D currency)
        {
            if(submitting||!replenishment.activeSelf)return;submitting=true;RefreshPurchase();
            if(FloodEconomyService3D.Purchase(selectedKind,currency,offerRevision,offerToken,out var error))
            {ClosePurchase(true);owner.SetPowerUpInstruction("Added ×1 "+Names[selectedKind]+". Press its button to use it.");}
            else {submitting=false;purchaseFeedback.text=error??"Purchase could not be saved.";RefreshPurchase();}
        }
        private void ClosePurchase(bool resume)
        {if(replenishment==null||!replenishment.activeSelf)return;replenishment.SetActive(false);FloodEconomyService3D.CancelPurchaseOffer(offerToken);ReleasePause(resume);FloodAudioSignals.Popup(false);}
        public void CloseForNavigation()
        {
            if(!initialized)return;
            ClosePurchase(false);
            if(rewardPopup.activeSelf){rewardPopup.SetActive(false);rewardId=null;ReleasePause(false);}
        }
        public void ScreenChanged()
        {
            if(!initialized)return;
            if(replenishment.activeSelf)ClosePurchase(false);
            if(!owner.EconomySafeForRewards&&rewardPopup.activeSelf){rewardPopup.SetActive(false);rewardId=null;ReleasePause(false);}
            if(owner.EconomySafeForRewards)TryPending();
        }
        private void Changed()
        {
            if(!initialized||stopping||!Application.isPlaying)return;
            if(replenishment.activeSelf)RefreshPurchase();
            if(!submitting&&owner!=null&&owner.EconomySafeForRewards&&!IsOpen)TryPending();
        }
        private void TryPending()
        {
            if(IsOpen||submitting||!owner.EconomySafeForRewards)return;
            var next=FloodEconomyService3D.Rewards.FirstOrDefault(r=>r.eligible&&!r.claimed&&!r.legacyClaimAmbiguous&&!dismissed.Contains(r.id));
            if(next!=null)OpenReward(next.id);
        }
        public void OpenPendingReward(){var next=FloodEconomyService3D.Rewards.FirstOrDefault(r=>r.eligible&&!r.claimed&&!r.legacyClaimAmbiguous);if(next!=null)OpenReward(next.id);}
        public void OpenRewardForTier(string tier)
        {var reward=FloodEconomyService3D.Reward(tier);if(reward!=null)OpenReward(reward.id);}
        private void OpenReward(string id)
        {
            if(stopping||IsOpen||owner==null||!owner.EconomySafeForRewards)return;var service=FloodAchievementService.Instance;if(service==null||!service.Ready)return;var reward=FloodEconomyService3D.Rewards.FirstOrDefault(r=>r.id==id);
            if(reward==null||reward.claimed||!reward.eligible||reward.legacyClaimAmbiguous)return;
            rewardId=id;submitting=false;claimFeedback.text="";achievementName.text=reward.name;achievementDescription.text=reward.description;completedTier.text="Tier "+reward.tierNumber+" of "+reward.tierCount+" Completed";
            var d=service.Engine.Catalog.achievements.Find(a=>a.id==reward.achievementId);
            achievementIcon.sprite=d!=null?service.Icon(d):visuals.powerUps[0];
            int filled=AchievementValidation.FilledStars(reward.tierCount,reward.tierNumber);
            for(int i=0;i<achievementStars.Length;i++){achievementStars[i].sprite=i<filled?service.settings.filledStar:service.settings.emptyStar;achievementStars[i].color=Color.white;}
            var quantities=new long[]{reward.contents.coins,reward.contents.diamonds,reward.contents.powerUps[0],reward.contents.powerUps[1],reward.contents.powerUps[2],reward.contents.powerUps[3],reward.contents.powerUps[4]};
            for(int i=0;i<rewardCards.Length;i++)rewardCards[i].Bind(visuals.Icon(i),quantities[i]);
            var grid=rewardCards[0].transform.parent.GetComponent<GridLayoutGroup>();if(grid!=null)grid.constraintCount=Mathf.Clamp(quantities.Count(q=>q>0),1,3);
            claim.interactable=true;Present(rewardPopup,rewardPanel);
        }
        private void Claim()
        {
            if(submitting||!rewardPopup.activeSelf||string.IsNullOrEmpty(rewardId))return;
            submitting=true;claim.interactable=false;
            if(FloodEconomyService3D.Claim(rewardId,out var error))
            {rewardPopup.SetActive(false);rewardId=null;ReleasePause(true);submitting=false;FloodAudioSignals.Popup(false);TryPending();}
            else {claimFeedback.text=error??"Reward could not be saved.";submitting=false;claim.interactable=true;}
        }
        private void DismissReward()
        {
            if(!string.IsNullOrEmpty(rewardId))dismissed.Add(rewardId);
            rewardPopup.SetActive(false);rewardId=null;ReleasePause(true);FloodAudioSignals.Popup(false);TryPending();
        }
    }
}
