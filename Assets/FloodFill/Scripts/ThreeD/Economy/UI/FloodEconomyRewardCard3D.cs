using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Economy
{
    public sealed class FloodEconomyRewardCard3D:MonoBehaviour
    {
        public Image icon;
        public TMP_Text quantity;
        public void Bind(Sprite sprite,long count){gameObject.SetActive(count>0);icon.sprite=sprite;quantity.text="+"+count.ToString("N0");}
    }
}
