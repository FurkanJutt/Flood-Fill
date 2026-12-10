namespace FloodFill.ThreeD
{
    public sealed partial class GameManager
    {
        public bool CloudHasActiveSession=>gameSessionActive&&!IsPractice&&State==GameState.Playing;
        public void FlushCloudCheckpoint(){CompleteUndoImmediately();SaveSession();}
        public void DetachForCloudProfileChange(){CompleteUndoImmediately();gameSessionActive=false;CancelPendingSolver();SetColorInputEnabled(false);}
    }
}
