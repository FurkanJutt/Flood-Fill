using System;
using System.Diagnostics;
using System.Text.RegularExpressions;
namespace FloodFill.CloudSave
{
    // Independent monotonic deadline: never shares startup discovery's deadline or Unity scaled time.
    public sealed class CloudOperationDiagnostics
    {
        readonly Func<double> clock;
        double started,finished,stageStarted;
        public bool Active{get;private set;}
        public int OperationId{get;private set;}
        public double Timeout{get;private set;}
        public double StartedAt=>started;
        public double Elapsed=>Math.Max(0,(Active?clock():finished)-started);
        public double RequestElapsed=>Math.Max(0,(Active?clock():finished)-stageStarted);
        public bool Expired=>Active&&RequestElapsed>=Timeout;
        public string Stage{get;private set;}="Idle";
        public string FailedStage{get;private set;}="None";
        public string SdkStatus{get;private set;}="Not requested";
        public string ExceptionType{get;private set;}="None";
        public string ExceptionMessage{get;private set;}="None";
        public string Identity{get;private set;}="Not checked";
        public string Freshness{get;private set;}="Not checked";
        public string Discovery{get;private set;}="Not requested";
        public string LastEvent{get;private set;}="None";
        public CloudOperationDiagnostics(Func<double> monotonicClock=null){clock=monotonicClock??MonotonicSeconds;}
        public static double MonotonicSeconds()=>Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency;
        public void Begin(double timeout,string stage)
        {
            if(Active)throw new InvalidOperationException("A cloud operation is already active.");
            OperationId++;Timeout=timeout;started=finished=stageStarted=clock();Active=true;Stage=stage;
        }
        public void Advance(string stage){if(Stage!=stage){Stage=stage;stageStarted=clock();}}
        public void Observe(CloudProviderDiagnostic value)
        {
            if(!string.IsNullOrEmpty(value.stage))Advance(value.stage);
            LastEvent=Safe(value.detail);
            if(value.sdkStatus!=null)SdkStatus=Safe(value.sdkStatus);
            if(value.exceptionType!=null)ExceptionType=Safe(value.exceptionType);
            if(value.exceptionMessage!=null)ExceptionMessage=Safe(value.exceptionMessage);
            if(value.identity!=null)Identity=value.identity;
            if(value.freshness!=null)Freshness=value.freshness;
            if(value.discovery!=null)Discovery=value.discovery;
        }
        public void MarkFailed(){FailedStage=Stage;}
        public void End(bool failed=false){if(failed)FailedStage=Stage;if(Active){finished=clock();Active=false;}}
        // Never log raw Java exception strings: they may contain IDs, addresses or credentials.
        public static string Safe(string value)
        {
            if(string.IsNullOrEmpty(value))return "None";
            value=value.Split('\n','\r')[0];
            value=Regex.Replace(value,@"[\w.+-]+@[\w.-]+\.[A-Za-z]{2,}","[email]");
            value=Regex.Replace(value,@"(?i)(?:bearer|token|authorization|credential|player\s*id|player_id|perAppPlayerId|primaryPlayerId)\s*[:= ]\s*\S+","[credential/id]");
            value=Regex.Replace(value,@"\b(?:a_|g_)[A-Za-z0-9_-]+\b|\bg[0-9]{5,}\b|\b\d{8,}\b|\b[A-Za-z0-9_-]{24,}\b","[id]");
            return value.Length>400?value.Substring(0,400):value;
        }
        public static bool SamePlayer(string expected,string actual)=>!string.IsNullOrEmpty(expected)&&string.Equals(expected,actual,StringComparison.Ordinal);
    }
    public sealed class CloudProviderDiagnostic
    {public string stage,detail,sdkStatus,exceptionType,exceptionMessage,identity,freshness,discovery;}
    public sealed class CloudMetadataResult
    {public string error;public bool exists;public string freshness;}
    public interface ICloudMetadataInspector
    {void Inspect(string slot,Action<CloudMetadataResult> completed);}
    // Retained native requests use this gate; duplicate/late callbacks never execute their body.
    public sealed class CloudCallbackGate
    {
        readonly int generation;bool closed;
        public CloudCallbackGate(int requestGeneration){generation=requestGeneration;}
        public bool TryComplete(int currentGeneration){if(closed||generation!=currentGeneration)return false;closed=true;return true;}
        public void Cancel(){closed=true;}
    }
}
