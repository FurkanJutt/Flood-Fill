using TMPro;
using UnityEngine;
namespace FloodFill.ThreeD.Economy
{
    public sealed class FloodCurrencyDisplay3D:MonoBehaviour
    {
        public TMP_Text coins,diamonds;
        private void OnEnable(){FloodEconomyService3D.Changed+=Refresh;Refresh();}
        private void OnDisable(){FloodEconomyService3D.Changed-=Refresh;}
        public void Refresh()
        {
            if(!Application.isPlaying)return;
            bool ready=FloodEconomyService3D.Ensure();
            if(coins!=null)coins.text=ready?FloodEconomyService3D.Coins.ToString("N0"):"—";
            if(diamonds!=null)diamonds.text=ready?FloodEconomyService3D.Diamonds.ToString("N0"):"—";
        }
    }
}
