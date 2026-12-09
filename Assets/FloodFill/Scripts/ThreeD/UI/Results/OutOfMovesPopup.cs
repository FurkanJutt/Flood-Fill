using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD
{
    /// <summary>Displays an already-finalized loss; never changes game or reward state.</summary>
    public sealed class OutOfMovesPopup:MonoBehaviour
    {
        public TMP_Text title,level,moves,score,captured,capturedPercentage,primaryLabel;
        public Image captureFill,heroGlow;
        float fraction;
        Tween fillAnimation,glowAnimation;
        Quaternion glowRotation;
        bool cached;
        public void Present(GameManager game)
        {
            int number=game.NumberedLevel>0?game.NumberedLevel:game.IsCampaignGame?game.ActiveCampaignLevel:0;
            SetValues(number,game.MoveCount,game.CurrentMoveBudget,game.Score,game.BoardManager.CapturedVoxelCount,game.BoardManager.TotalVoxelCount);
        }
        public void SetValues(int number,int used,int budget,int finalScore,int count,int total)
        {
            title.text="OUT OF MOVES";level.text=number>0?"LEVEL "+number:"CUSTOM LEVEL";
            moves.text="<color=#FFDA42>"+used+"</color> / "+budget;
            score.text=finalScore.ToString("N0");captured.text=count.ToString("N0")+" / "+total.ToString("N0");
            fraction=total>0?Mathf.Clamp01((float)count/total):0;
            // Preserve fractional progress: a near-complete failed board must not round to 100%.
            double percent=total>0?100.0*count/total:0;
            capturedPercentage.text=(count<total?System.Math.Min(99.99,percent):percent).ToString("0.##")+"%";
            primaryLabel.text="PLAY AGAIN";
            if(fillAnimation==null||!gameObject.activeInHierarchy)captureFill.fillAmount=fraction;
        }
        void OnEnable()
        {
            if(!Application.isPlaying)return;
            if(!cached){glowRotation=heroGlow.rectTransform.localRotation;cached=true;}
            captureFill.fillAmount=0;fillAnimation=captureFill.DOFillAmount(fraction,.65f).SetEase(Ease.OutCubic).SetUpdate(true).OnComplete(()=>fillAnimation=null);
            glowAnimation=heroGlow.rectTransform.DOLocalRotate(new Vector3(0,0,360),40,RotateMode.LocalAxisAdd).SetEase(Ease.Linear).SetLoops(-1).SetUpdate(true);
        }
        void OnDisable()
        {
            fillAnimation?.Kill();fillAnimation=null;glowAnimation?.Kill();glowAnimation=null;
            if(cached)heroGlow.rectTransform.localRotation=glowRotation;
        }
    }
}
