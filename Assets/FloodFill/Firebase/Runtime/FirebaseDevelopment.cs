using TMPro;
using UnityEngine;
namespace FloodFill.RemoteServices
{
    public sealed class FirebaseDevelopment:MonoBehaviour
    {
        public TMP_Text diagnostics;double next;
        void OnEnable(){if(Application.isPlaying&&!FirebasePlayerService.DevelopmentAllowed)gameObject.SetActive(false);}
        void Update(){if(!FirebasePlayerService.DevelopmentAllowed||Time.realtimeSinceStartupAsDouble<next)return;next=Time.realtimeSinceStartupAsDouble+1;if(diagnostics!=null)diagnostics.text=FirebasePlayerService.Instance?.Diagnostics()??"FIREBASE\nNot initialized";}
        public void Retry(){if(FirebasePlayerService.DevelopmentAllowed)FirebasePlayerService.Instance?.RetryAuthentication();}
        public void Synchronize(){if(FirebasePlayerService.DevelopmentAllowed)FirebasePlayerService.Instance?.SynchronizeProfile();}
        public void RefreshInbox(){if(FirebasePlayerService.DevelopmentAllowed)FirebasePlayerService.Instance?.RefreshInbox();}
    }
}
