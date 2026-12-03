using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Tutorial
{
    public sealed class TutorialLessonLinks:MonoBehaviour
    {
        public Button[] buttons;
        private void Awake()
        {
            for(int i=0;i<buttons.Length;i++){int level=i+1;buttons[i].onClick.AddListener(()=>GetComponentInParent<MobileUI>().LaunchTutorialPractice(level));}
        }
    }
}
