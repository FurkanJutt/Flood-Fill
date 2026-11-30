using FloodFill.ThreeD.Economy;
using UnityEngine;
namespace FloodFill.ThreeD
{
    public sealed partial class FloodFillMobileUI3D
    {
        [Header("Economy")][SerializeField]private FloodEconomyUI3D economyUI;
        public FloodFillGameManager3D EconomyGame=>manager;
        public bool EconomySafeForRewards=>manager!=null&&!manager.IsLoading&&
            (menu!=null&&menu.activeInHierarchy||levelSelection!=null&&levelSelection.gameObject.activeInHierarchy||achievementScreen!=null&&achievementScreen.gameObject.activeInHierarchy);
        private void InitializeEconomyUI()
        {
            FloodEconomyService3D.Ensure();
            FloodEconomyService3D.ReconcileProgressionRewards();
            if(economyUI==null)economyUI=GetComponentInChildren<FloodEconomyUI3D>(true);
            economyUI?.Initialize(this);
            if(FloodFillSessionPersistence3D.TryLoad(out var checkpoint))FloodEconomyService3D.RecoverInterruptedSolver(checkpoint);
        }
        public bool OpenEconomyReplenishment(int kind)=>economyUI!=null&&economyUI.OpenPurchase(kind);
        public void OpenPendingEconomyRewards()=>economyUI?.OpenPendingReward();
        public void OpenEconomyReward(string tier)=>economyUI?.OpenRewardForTier(tier);
    }
}
