using System.Threading.Tasks;
using Firebase.Firestore;

namespace FloodFill.RemoteServices.Announcements
{
    internal sealed class AnnouncementProvider:IAnnouncementProvider
    {
        FirebaseFirestore Database(string uid)
        {var service=FirebasePlayerService.Instance;if(service?.Identity?.uid!=uid)throw new System.InvalidOperationException("Announcement account changed.");return service.AnnouncementDatabase();}
        CollectionReference Collection(FirebaseFirestore db,string scope,string uid)=>scope=="global"?db.Collection("announcements"):scope=="tester"?db.Collection("tester_announcements"):db.Collection("personal_announcements").Document(uid).Collection("messages");
        public async Task<bool> Tester(string uid)
        {var role=await Database(uid).Collection("player_roles").Document(uid).GetSnapshotAsync(Source.Server);return role.Exists&&role.TryGetValue<string>("role",out var value)&&value=="Tester";}
        public async Task<AnnouncementPage> Fetch(string scope,string uid,int maximum)
        {
            var snapshot=await Collection(Database(uid),scope,uid).WhereEqualTo("enabled",true).OrderByDescending("priority").OrderByDescending("createdAt").OrderBy(FieldPath.DocumentId).Limit(maximum+1).GetSnapshotAsync(Source.Server);
            var result=new AnnouncementPage{truncated=snapshot.Count>maximum};int seen=0;
            foreach(var document in snapshot.Documents){if(seen++>=maximum)break;try{result.items.Add(Announcement.Parse(scope,document.Id,document.ToDictionary()));}catch(System.Exception){result.invalid++;}}
            return result;
        }
        public async Task<Announcement> Get(string scope,string uid,string id)
        {var snapshot=await Collection(Database(uid),scope,uid).Document(id).GetSnapshotAsync(Source.Server);return snapshot.Exists?Announcement.Parse(scope,id,snapshot.ToDictionary()):null;}
    }
}
