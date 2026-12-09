using System;
using FloodFill.ThreeD.Economy;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Achievements
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Achievements", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodAchievementScreen")]
    public sealed class AchievementScreen:MonoBehaviour
    {
        public Button back,pendingRewardsButton;
        public TMP_Text summary;
        public Image summaryFill;
        public TMP_Dropdown category,filter;
        public ScrollRect scroll;
        public RectTransform content;
        public AchievementCard cardPrefab;
        public float rowHeight=218;
        private readonly List<AchievementCard> pool=new List<AchievementCard>();
        private readonly List<AchievementDefinition> visible=new List<AchievementDefinition>();
        private readonly List<string> categories=new List<string>();
        private AchievementService service;
        private MobileUI owner;
        private int first=-1;
        private bool initialized,subscribed;
        public void Initialize(MobileUI ui)
        {
            owner=ui;if(initialized)return;initialized=true;service=AchievementService.Instance;
            foreach(var control in GetComponentsInChildren<Selectable>(true))FloodFill.ThreeD.Audio.AudioManager.Instance?.BindControl(control,control.name,false);
            back.onClick.AddListener(()=>{TouchInput.PressFeedback(back.transform);owner.CloseAchievements();});
            category.onValueChanged.AddListener(_=>Rebuild());filter.onValueChanged.AddListener(_=>Rebuild());
            scroll.onValueChanged.AddListener(_=>RefreshVisible(false));
            if(pendingRewardsButton!=null)pendingRewardsButton.onClick.AddListener(()=>owner.OpenPendingEconomyRewards());
            Subscribe();
        }
        private void OnEnable()
        {
            if(!initialized)Initialize(GetComponentInParent<MobileUI>());
            Subscribe();
            if(service==null||!service.Ready){summary.text="Achievements are unavailable.";return;}
            BuildSelectors();Rebuild();RefreshPendingRewards();
        }
        private void RefreshPendingRewards()
        {
            if(pendingRewardsButton==null)return;
            int count=0;foreach(var r in EconomyService.Rewards)if(r.eligible&&!r.claimed&&!r.legacyClaimAmbiguous)count++;
            pendingRewardsButton.interactable=count>0;
            pendingRewardsButton.GetComponentInChildren<TMP_Text>().text="REWARDS ("+count+")";
        }
        private void Subscribe()
        {
            // The canvas initializes this screen while it is inactive. Such an object can
            // be destroyed without Unity ever calling OnDestroy, so subscribe only while enabled.
            if(!initialized||!isActiveAndEnabled||subscribed)return;
            if(service!=null){service.Changed+=OnChanged;service.Unlocked+=OnUnlocked;}
            EconomyService.Changed+=OnEconomyChanged;subscribed=true;
        }
        private void Unsubscribe()
        {
            EconomyService.Changed-=OnEconomyChanged;
            if(service!=null){service.Changed-=OnChanged;service.Unlocked-=OnUnlocked;}
            subscribed=false;
        }
        private void OnDisable()=>Unsubscribe();
        private void OnDestroy()=>Unsubscribe();
        private void OnEconomyChanged()
        {
            if(this==null){Unsubscribe();return;}
            if(!isActiveAndEnabled||service==null||!service.Ready)return;
            RefreshPendingRewards();OnChanged(null);
        }
        private void BuildSelectors()
        {
            string previous=categories.Count>category.value?categories[category.value]:"ALL CATEGORIES";
            categories.Clear();categories.Add("ALL CATEGORIES");
            bool rewards=true;
            foreach(var d in service.Engine.Catalog.achievements)if((d.enabled||RewardAvailable(d))&&(!d.hidden||service.settings.enableHiddenAchievements||!AchievementCard.IsHidden(d,service.Engine,service.settings)))
            {
                if(!categories.Contains(d.category))categories.Add(d.category);
                foreach(var t in d.tiers)rewards|=AchievementValidation.HasRewards(t);
            }
            category.ClearOptions();category.AddOptions(categories);category.SetValueWithoutNotify(Math.Max(0,categories.IndexOf(previous)));
            int selected=filter.value;var options=new List<string>{"ALL ACHIEVEMENTS","IN PROGRESS","COMPLETED"};
            if(rewards&&service.settings.enableRewardUI)options.Add("REWARDS AVAILABLE");
            filter.ClearOptions();filter.AddOptions(options);filter.SetValueWithoutNotify(Math.Min(selected,options.Count-1));
        }
        private bool Complete(AchievementDefinition d){foreach(var t in d.tiers)if(!service.Engine.Progress(d,t).completed)return false;return true;}
        private bool RewardAvailable(AchievementDefinition d)
        {
            if(AchievementCard.IsHidden(d,service.Engine,service.settings))return false;
            foreach(var t in d.tiers){var r=EconomyService.Reward(t.id);if(r!=null&&r.eligible&&!r.claimed&&!r.legacyClaimAmbiguous)return true;}return false;
        }
        public void Rebuild()
        {
            GetComponent<ScreenEntrance>()?.Stop();
            if(service==null||!service.Ready)return;visible.Clear();int pendingCount=0;
            foreach(var d in service.Engine.Catalog.achievements)
            {
                if(!d.enabled&&!RewardAvailable(d)||d.hidden&&!service.settings.enableHiddenAchievements&&AchievementCard.IsHidden(d,service.Engine,service.settings)||category.value>0&&d.category!=categories[category.value])continue;
                bool done=Complete(d);if(filter.value==1&&done||filter.value==2&&!done||filter.value==3&&!RewardAvailable(d))continue;
                if(RewardAvailable(d))visible.Insert(pendingCount++,d);else visible.Add(d);
            }
            content.sizeDelta=new Vector2(content.sizeDelta.x,visible.Count*rowHeight);content.anchoredPosition=Vector2.zero;first=-1;
            RefreshVisible(true);RefreshSummary();
        }
        private void RefreshSummary()
        {
            int total=0,completed=0,tiers=0,earned=0;
            foreach(var d in service.Engine.Catalog.achievements)if(d.enabled)
            {total++;bool done=true;foreach(var t in d.tiers){tiers++;if(service.Engine.Progress(d,t).completed)earned++;else done=false;}if(done)completed++;}
            float ratio=tiers>0?earned/(float)tiers:0;summary.text="ACHIEVEMENTS  "+completed+" / "+total+"  ("+(total>0?completed*100f/total:0).ToString("0")+"%)\nMILESTONES  "+earned+" / "+tiers+"  ("+(ratio*100).ToString("0")+"%)";summaryFill.fillAmount=ratio;
        }
        private void RefreshVisible(bool force)
        {
            if(service==null||!service.Ready)return;
            int wanted=Mathf.Clamp(Mathf.CeilToInt(scroll.viewport.rect.height/rowHeight)+2,3,18);
            while(pool.Count<wanted){var card=Instantiate(cardPrefab,content);pool.Add(card);}
            int next=Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(0,content.anchoredPosition.y)/rowHeight),0,Math.Max(0,visible.Count-1));if(next==first&&!force)return;if(!force)GetComponent<ScreenEntrance>()?.Stop();first=next;
            for(int i=0;i<pool.Count;i++)
            {
                int n=first+i;var card=pool[i];bool active=i<wanted&&n<visible.Count;card.gameObject.SetActive(active);if(!active)continue;
                var rect=(RectTransform)card.transform;rect.anchorMin=new Vector2(0,1);rect.anchorMax=new Vector2(1,1);rect.pivot=new Vector2(.5f,1);rect.sizeDelta=new Vector2(-12,rowHeight-10);rect.anchoredPosition=new Vector2(0,-n*rowHeight);
                card.Bind(visible[n],service,OpenReward);
            }
        }
        private void OnChanged(string id)
        {
            if(this==null){Unsubscribe();return;}
            if(!isActiveAndEnabled||service==null||!service.Ready)return;
            if(string.IsNullOrEmpty(id))BuildSelectors();
            Rebuild();RefreshPendingRewards();
        }
        private void OnUnlocked(AchievementUnlock unlock)
        {if(this==null){Unsubscribe();return;}if(!isActiveAndEnabled)return;foreach(var card in pool)if(card.gameObject.activeSelf&&card.Definition==unlock.definition)card.PopStars();}
        public void OpenReward(AchievementDefinition d)
        {
            if(d==null||!service.settings.enableRewardUI||!RewardAvailable(d))return;
            for(int i=d.tiers.Count-1;i>=0;i--)
            {
                var tier=d.tiers[i];var reward=EconomyService.Reward(tier.id);
                if(reward!=null&&reward.eligible&&!reward.claimed&&!reward.legacyClaimAmbiguous){owner.OpenEconomyReward(tier.id);break;}
            }
            // Reward inspection does not acknowledge queued notification banners.
        }
    }
}
