using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.PowerUps
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.PowerUps", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodPowerUpBar3D")]
    public sealed class PowerUpBar : MonoBehaviour
    {
        public Button[] buttons;
        public Image[] backgrounds,icons;
        public UIState[] backgroundStates,iconStates;
        public TMP_Text[] quantities,names;
        private PowerUpController owner;
        private bool bound, ownsTutorialLayout, layoutWasEnabled;
        private HorizontalLayoutGroup layout;
        private Vector2[] quantitySizes;
        private TextWrappingModes[] quantityWrapping;
        private void TutorialLayout()
        {
            bool tutorial=Tutorial.TutorialPolicy.Active;
            if(tutorial&&!ownsTutorialLayout)
            {
                layout=GetComponent<HorizontalLayoutGroup>();layoutWasEnabled=layout!=null&&layout.enabled;
                // Resolve all three normal slots before hiding any controls.
                foreach(var b in buttons)b.gameObject.SetActive(true);
                if(layoutWasEnabled)LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform);
                if(layout!=null)layout.enabled=false;
                ownsTutorialLayout=true;
            }
            else if(!tutorial&&ownsTutorialLayout)RestoreTutorialLayout();
        }
        private void RestoreTutorialLayout()
        {
            if(!ownsTutorialLayout)return;
            foreach(var b in buttons)b.gameObject.SetActive(true);
            if(layout!=null)layout.enabled=layoutWasEnabled;
            ownsTutorialLayout=false;LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
        }
        private static readonly string[] Labels={"COLOR SWAP","SMART HINT","COLOR BLAST"};
        private void Awake()
        {
            quantitySizes=new Vector2[quantities.Length];quantityWrapping=new TextWrappingModes[quantities.Length];
            for(int i=0;i<quantities.Length;i++){quantitySizes[i]=quantities[i].rectTransform.sizeDelta;quantityWrapping[i]=quantities[i].textWrappingMode;}
            for(int i=0;i<buttons.Length;i++){int index=i;buttons[i].onClick.AddListener(()=>
            {
                owner?.Select((PowerUpKind)index);
                TouchInput.PressFeedback(buttons[index].transform,.04f,owner!=null?owner.settings.selectionAnimationDuration:.15f);
            });}
        }
        private void OnEnable()
        {
            owner=FindAnyObjectByType<PowerUpController>();if(owner==null)return;
            owner.Changed+=Refresh;bound=true;Refresh();
        }
        private void OnDisable()
        {
            if(owner!=null&&bound){owner.Changed-=Refresh;owner.CancelActivePowerUp();}bound=false;
            RestoreTutorialLayout();
            foreach(var b in buttons)if(b!=null){b.transform.DOKill();}
        }
        public void Refresh()
        {
            if(owner==null||owner.settings==null)return;var settings=owner.settings;
            TutorialLayout();
            for(int i=0;i<3;i++)
            {
                var kind=(PowerUpKind)i;var def=settings.Definition(kind);bool selected=owner.SelectedKind==kind;
                buttons[i].gameObject.SetActive(Tutorial.TutorialPolicy.Visible(kind));
                bool usable=owner.Available(kind);buttons[i].interactable=Tutorial.TutorialPolicy.AllowPower(kind)&&settings.enablePowerUpSystem&&def.enabled&&owner.CanSelect&&(usable||selected||!Tutorial.TutorialPolicy.Practice&&PowerUpInventory.Quantity(kind)==0);
                bool disabled=!buttons[i].interactable&&!selected;
                backgroundStates[i].ApplyState(selected,disabled);
                iconStates[i].ApplyState(selected,disabled);
                quantities[i].gameObject.SetActive(settings.showQuantityIndicators);
                if(settings.quantityFont!=null)quantities[i].font=settings.quantityFont;quantities[i].fontStyle=settings.quantityFontStyle;
                bool free=Tutorial.TutorialPolicy.ShowFree(kind);
                quantities[i].textWrappingMode=free?TextWrappingModes.NoWrap:quantityWrapping[i];
                quantities[i].rectTransform.sizeDelta=free?new Vector2(Mathf.Max(92,quantitySizes[i].x),quantitySizes[i].y):quantitySizes[i];
                quantities[i].text=free?"FREE":settings.Unlimited?"∞":Tutorial.TutorialPolicy.Quantity(kind).ToString();
                names[i].gameObject.SetActive(settings.showPowerUpNames);names[i].text=owner.State==PowerUpState.Calculating&&i==1?"CALCULATING…":Labels[i];
                if(owner.State!=PowerUpState.Calculating)icons[i].rectTransform.localRotation=Quaternion.identity;
            }
        }
        private void Update()
        {
            if(owner==null)return;
            if(owner.State==PowerUpState.Calculating)icons[1].rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.Sin(Time.unscaledTime*4)*10);
            if(owner.CurrentHint!=null)owner.ui?.PulsePowerUpPalette(owner.settings.highlightPulseSpeed);
        }
    }
}
