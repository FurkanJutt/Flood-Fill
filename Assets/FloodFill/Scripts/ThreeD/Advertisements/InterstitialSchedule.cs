using System.Collections.Generic;
namespace FloodFill.ThreeD.Advertisements
{
    // Deliberately never serialized. A new service on a genuinely fresh launch starts at zero.
    internal sealed class InterstitialSchedule
    {
        readonly HashSet<string> counted=new HashSet<string>();
        public int Count {get;private set;}
        public string LatestAttempt {get;private set;}
        public void Result(string attempt,bool eligible)
        {
            if(!eligible||string.IsNullOrEmpty(attempt)||!counted.Add(attempt))return;
            LatestAttempt=attempt;Count++;
        }
        public bool Consume(string attempt,int frequency)
        {
            if(attempt!=LatestAttempt||Count<frequency)return false;
            Count=0;return true;
        }
        public void Reset(){Count=0;LatestAttempt=null;}
    }
}
