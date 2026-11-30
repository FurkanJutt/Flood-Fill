using TMPro;
using UnityEngine;
namespace FloodFill.ThreeD.Economy
{
    [CreateAssetMenu(menuName="Flood Fill/Economy Visuals")]
    public sealed class FloodEconomyVisuals3D:ScriptableObject
    {
        public Sprite coin,diamond,rewardedAd;
        public Sprite[] powerUps=new Sprite[5];
        public Sprite panel,button,primaryButton,rewardCard;
        public TMP_FontAsset font;
        public Sprite Icon(int kind)=>kind==0?coin:kind==1?diamond:kind>=2&&kind<7?powerUps[kind-2]:null;
    }
}
