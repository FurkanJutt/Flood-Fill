using FloodFill.ThreeD.Achievements;
using UnityEngine;
namespace FloodFill.ThreeD
{
    public sealed partial class MobileUI
    {
        [Header("Achievements")][SerializeField]private AchievementScreen achievementScreen;
        [SerializeField]private AchievementNotifications achievementNotifications;
        private void InitializeAchievementsUI()
        {
            var service=AchievementService.Instance;
            foreach(var binding in GetComponentsInChildren<UIActionBinding>(true))if(binding.action==UIAction.Achievements)binding.gameObject.SetActive(service!=null&&service.Ready);
            if(achievementScreen!=null)achievementScreen.Initialize(this);
            achievementNotifications?.Initialize();
        }
        public void OpenAchievements()
        {
            if(AchievementService.Instance==null||!AchievementService.Instance.Ready)return;
            if(achievementScreen==null)return;
            AchievementService.Instance.ReconcileDevelopmentCompletions();
            AchievementService.Instance.RestoreTestingLevelResults();
            started=false;Show(achievementScreen.gameObject);
        }
        public void CloseAchievements(){Show(menu);}
    }
}
