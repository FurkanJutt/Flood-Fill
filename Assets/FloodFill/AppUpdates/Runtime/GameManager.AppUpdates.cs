namespace FloodFill.ThreeD
{
    public sealed partial class GameManager
    {
        public bool CheckpointForAppUpdate()
        {
            if(IsLoading||undoInProgress)return false;
            return !gameSessionActive||IsPractice||SaveSession();
        }
    }
}
