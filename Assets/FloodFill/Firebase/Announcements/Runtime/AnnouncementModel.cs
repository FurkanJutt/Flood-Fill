using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Firebase.Firestore;

namespace FloodFill.RemoteServices.Announcements
{
    [Serializable] public sealed class Announcement
    {
        public string scope,id,title,message,type,platform,displayFrequency,buttonText;
        public bool enabled,showPopup,allowDismissPermanently;
        public int priority,revision,minBuild=-1,maxBuild=-1;
        public long createdAt,startsAt,expiresAt;
        public string Key=>scope+"/"+id;
        public bool Private=>scope!="global";
        public static readonly string[] Types={"General","Update","Event","Maintenance","Important","Promotion"};
        public bool Valid=>new[]{"global","tester","personal"}.Contains(scope)&&id!=null&&Regex.IsMatch(id,@"\A[A-Za-z0-9_-]{1,128}\z")&&
            title!=null&&title.Length>0&&title.Length<=120&&message!=null&&message.Length>0&&message.Length<=4000&&Types.Contains(type)&&
            new[]{"All","Android","iOS"}.Contains(platform)&&new[]{"Once","EverySession","UntilDismissed","InboxOnly"}.Contains(displayFrequency)&&
            buttonText!=null&&buttonText.Length<=32&&priority>=0&&priority<=1000&&revision>0&&minBuild>=-1&&maxBuild>=-1&&(minBuild<0||maxBuild<0||minBuild<=maxBuild)&&
            createdAt>0&&createdAt<=253402300799L&&startsAt>0&&startsAt<=253402300799L&&(expiresAt==0||expiresAt>=startsAt&&expiresAt<=253402300799L);
        public bool Eligible(long now,string devicePlatform,int build,bool tester)=>Valid&&enabled&&startsAt<=now&&(expiresAt==0||now<expiresAt)&&
            (platform=="All"||platform==devicePlatform)&&(minBuild<0||build>=0&&build>=minBuild)&&(maxBuild<0||build>=0&&build<=maxBuild)&&(scope!="tester"||tester);
        public static IEnumerable<Announcement> Ordered(IEnumerable<Announcement> rows)=>rows.OrderByDescending(a=>a.priority).ThenByDescending(a=>a.createdAt).ThenBy(a=>a.Key,StringComparer.Ordinal);
        public static Announcement Parse(string scope,string id,IDictionary<string,object> d)
        {
            var required=new[]{"title","message","type","enabled","priority","revision","createdAt","startsAt","platform","showPopup","displayFrequency","buttonText","allowDismissPermanently"};
            if(d==null||required.Any(k=>!d.ContainsKey(k))||d.Keys.Except(required.Concat(new[]{"expiresAt","minBuildVersion","maxBuildVersion"})).Any())throw new FormatException("Announcement fields are invalid.");
            var a=new Announcement{scope=scope,id=id,title=String(d,"title"),message=String(d,"message"),type=String(d,"type"),enabled=Bool(d,"enabled"),priority=checked((int)Integer(d["priority"])),revision=checked((int)Integer(d["revision"])),createdAt=Time(d["createdAt"]),startsAt=Time(d["startsAt"]),platform=String(d,"platform"),showPopup=Bool(d,"showPopup"),displayFrequency=String(d,"displayFrequency"),buttonText=String(d,"buttonText"),allowDismissPermanently=Bool(d,"allowDismissPermanently")};
            if(d.TryGetValue("expiresAt",out var expiry)&&expiry!=null)a.expiresAt=Time(expiry);
            if(d.TryGetValue("minBuildVersion",out var min)&&min!=null)a.minBuild=checked((int)Integer(min));
            if(d.TryGetValue("maxBuildVersion",out var max)&&max!=null)a.maxBuild=checked((int)Integer(max));
            if(!a.Valid)throw new FormatException("Announcement values are invalid.");return a;
        }
        static string String(IDictionary<string,object> d,string key)=>d[key] is string text?text:throw new FormatException();
        static bool Bool(IDictionary<string,object> d,string key)=>d[key] is bool value?value:throw new FormatException();
        static long Integer(object value)=>value is long l?l:value is int i?i:throw new FormatException();
        static long Time(object value)=>value is Timestamp stamp?new DateTimeOffset(stamp.ToDateTime()).ToUnixTimeSeconds():throw new FormatException();
    }
    [Serializable] public sealed class AnnouncementReadState
    {public string key;public int revision;public bool read,acknowledged,dismissed;public string lastSession;}
    public sealed class AnnouncementPage {public List<Announcement> items=new List<Announcement>();public int invalid;public bool truncated;}
    public interface IAnnouncementProvider
    {
        System.Threading.Tasks.Task<bool> Tester(string uid);
        System.Threading.Tasks.Task<AnnouncementPage> Fetch(string scope,string uid,int maximum);
        System.Threading.Tasks.Task<Announcement> Get(string scope,string uid,string id);
    }
}
