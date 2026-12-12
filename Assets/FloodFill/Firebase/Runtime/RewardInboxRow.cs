using FloodFill.ThreeD.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.RemoteServices
{
    public sealed class RewardInboxRow:MonoBehaviour
    {
        public TMP_Text title,message,expiry;
        public Button claim;
        public EconomyRewardCard[] icons;
        public void Bind(RewardInboxUI owner,RemoteGrant grant,bool delivered,bool available)
        {
            title.text=grant.title;message.text=grant.message;
            expiry.text=delivered?"CLAIMED":grant.Expired?"EXPIRED":!grant.enabled?"UNAVAILABLE":grant.expiresSeconds>0?"Expires "+System.DateTimeOffset.FromUnixTimeSeconds(grant.expiresSeconds).UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'"):"";
            claim.gameObject.SetActive(true);claim.GetComponentInChildren<TMP_Text>(true).text=delivered?"VIEW":"CLAIM";claim.interactable=delivered||available&&(grant.enabled&&!grant.Expired||FirebasePlayerService.Instance?.PendingIntent(grant.id)==true);
            claim.onClick.RemoveAllListeners();claim.onClick.AddListener(()=>owner.Select(grant));
            var visuals=Resources.Load<EconomyVisuals>("FloodEconomyVisuals");for(int i=0;i<icons.Length;i++)icons[i].Bind(visuals.Icon(i),grant.amounts[i],i);
        }
    }
}
