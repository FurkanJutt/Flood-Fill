using System;
using System.Collections;
namespace FloodFill.AppUpdates
{
    // Save failure is fatal to installation; cloud failure is best effort only.
    public static class UpdateSaveGuard
    {
        public static IEnumerator Run(Func<bool> localCheckpoint,Action requestCloud,Func<bool> cloudPending,Func<double> clock,double cloudLimit,Func<bool> stillSafe,Action<bool> completed)
        {
            bool saved=false;try{saved=localCheckpoint();}catch{ }
            if(!saved){completed(false);yield break;}
            if(requestCloud!=null)
            {
                bool requested=false;try{requestCloud();requested=true;}catch{ }
                if(requested)
                {
                    double deadline=clock()+Math.Max(0,cloudLimit);yield return null;
                    while(clock()<deadline&&cloudPending())yield return null;
                }
            }
            // Do not install over a newly opened conflict/modal or failed final flush.
            try{saved=stillSafe()&&localCheckpoint();}catch{saved=false;}
            completed(saved);
        }
    }
}
