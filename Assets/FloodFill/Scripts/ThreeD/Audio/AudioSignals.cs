using System;

namespace FloodFill.ThreeD.Audio
{
    /// <summary>Small, allocation-free integration surface. No audio is required for gameplay.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Audio", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodAudioSignals")]
    public static class AudioSignals
    {
        [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Audio", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodWave")]
        public readonly struct Wave
        {
            public readonly int AffectedCubes, NewlyCaptured;
            public readonly float Duration, FirstWaveStart, LastWaveStart, WaveStep;
            public readonly double DspStartTime;
            public Wave(int affected,int captured,float duration,float lastWaveStart,float waveStep,float firstWaveStart=0,double dspStartTime=-1)
            {
                AffectedCubes=affected;NewlyCaptured=captured;Duration=duration;
                FirstWaveStart=firstWaveStart;LastWaveStart=lastWaveStart;WaveStep=waveStep;
                DspStartTime=dspStartTime;
            }
        }
        public static event Action<GameManager> ManagerAvailable;
        public static event Action<GameManager> ManagerRemoved;
        public static event Action ColorAccepted;
        public static event Action<Wave> FloodStarted;
        public static event Action LevelReset;
        public static event Action RestartRequested;
        public static event Action<bool> PauseChanged;
        public static event Action<bool> ResultScheduled;
        public static event Action<bool> MenuContextChanged;
        public static event Action<bool> PopupChanged;
        public static void Register(GameManager value) => ManagerAvailable?.Invoke(value);
        public static void Unregister(GameManager value) => ManagerRemoved?.Invoke(value);
        public static void SelectColor() => ColorAccepted?.Invoke();
        public static void BeginFlood(Wave wave) => FloodStarted?.Invoke(wave);
        public static void ResetLevel() => LevelReset?.Invoke();
        public static void Restart() => RestartRequested?.Invoke();
        public static void Pause(bool paused) => PauseChanged?.Invoke(paused);
        public static void Result(bool won) => ResultScheduled?.Invoke(won);
        public static void Menu(bool menu) => MenuContextChanged?.Invoke(menu);
        public static void Popup(bool open) => PopupChanged?.Invoke(open);
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear()
        {
            ManagerAvailable=null;ManagerRemoved=null;ColorAccepted=null;FloodStarted=null;LevelReset=null;
            RestartRequested=null;PauseChanged=null;ResultScheduled=null;MenuContextChanged=null;PopupChanged=null;
        }
    }
}
