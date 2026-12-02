using FloodFill.ThreeD.Economy;
using UnityEngine;
namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        [Header("Economy")][SerializeField]private EconomyUI economyUI;
        public GameManager EconomyGame=>manager;
        public bool EconomySafeForRewards=>manager!=null&&!manager.IsLoading&&
            achievementScreen!=null&&achievementScreen.gameObject.activeInHierarchy;
        public UnityEngine.RectTransform EconomyCurrencyTarget(int kind)
        {
            var display=menu!=null?menu.GetComponentInChildren<CurrencyDisplay>(true):null;
            return display==null?null:kind==0?display.coins.rectTransform:kind==1?display.diamonds.rectTransform:null;
        }
        private void InitializeEconomyUI()
        {
            EconomyService.Ensure();
            EconomyService.ReconcileProgressionRewards();
            if(economyUI==null)economyUI=GetComponentInChildren<EconomyUI>(true);
            economyUI?.Initialize(this);
            if(SessionPersistence.TryLoad(out var checkpoint))EconomyService.RecoverInterruptedSolver(checkpoint);
        }
        public bool OpenEconomyReplenishment(int kind)=>economyUI!=null&&economyUI.OpenPurchase(kind);
        public void OpenPendingEconomyRewards()=>economyUI?.OpenPendingReward();
        public void OpenEconomyReward(string tier)=>economyUI?.OpenRewardForTier(tier);
    }
}
