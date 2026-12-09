namespace FloodFill.ThreeD
{
    public sealed partial class OrbitCameraController
    {
        private CameraPreferences userSettings;
        public CameraPreferences UserSettings=>userSettings??(userSettings=CameraPreferences.Load());
        public void ApplyUserSettings(CameraPreferences settings){settings.Validate();userSettings=settings;}
    }
}
