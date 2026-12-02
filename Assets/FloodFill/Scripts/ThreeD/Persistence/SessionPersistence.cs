using System;
using System.IO;
using FloodFill.ThreeD.Solver;
using UnityEngine;

namespace FloodFill.ThreeD
{
    [Serializable]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodFillSessionSaveData3D")]
    public sealed class SessionSaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public Achievements.AchievementAttempt achievementAttempt;
        public Economy.EconomyAttempt economyAttempt;
        public UndoMove undoMove;
        public bool hasUndoMove;
        public string abandonedAchievementAttemptId;
        public bool abandonedAchievementWasRestart;
        public int selectedBoardMode;
        public int selectedBoardSize;
        public int difficulty;
        public bool isCampaignGame;
        public int campaignLevel;
        public int numberedLevel;
        public int numberedMode;
        public int moveCount;
        public long powerUpRevision;
        public PowerUps.PowerUpAttempt powerUpAttempt;
        public double elapsedSeconds;
        public int score;
        public ScoreAttempt scoring;
        public int currentMoveBudget;
        public int selectedColorIndex = -1;
        public int gameState;
        public MoveBudgetProfile moveBudgetProfile;
        public VoxelBoardSaveData board;
        public OrbitCameraSaveData camera;
        public Goals.SecondaryGoalAttempt secondaryGoalAttempt;
    }

    [Serializable]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "VoxelBoardSaveData3D")]
    public sealed class VoxelBoardSaveData
    {
        public int width;
        public int height;
        public int depth;
        public int volumeMode;
        public int currentPlayerColor = -1;
        public int generationSeed;
        public VoxelSaveData[] voxels;
    }

    [Serializable]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "VoxelSaveData3D")]
    public sealed class VoxelSaveData
    {
        public int x;
        public int y;
        public int z;
        public int colorIndex;
        public bool captured;
        public bool covered;
        public bool starting;
    }

    [Serializable]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "OrbitCameraSaveData3D")]
    public sealed class OrbitCameraSaveData
    {
        public Vector3 targetPosition;
        public float yaw;
        public float pitch;
        public float distance;
        public float defaultDistance;
    }
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodFillSessionPersistence3D")]

    public static partial class SessionPersistence
    {
        private const string SaveFileName = "flood-fill-3d-session-v1.json";

        public static string SavePath => Path.Combine(
            ProfilePaths.PersistentPath,
            SaveFileName);

        public static bool TryLoad(out SessionSaveData data)
        {
            data = null;
            PowerUps.PowerUpInventory.RecoverPendingSession();
            try
            {
                if (!File.Exists(SavePath))
                {
                    return false;
                }

                string json = File.ReadAllText(SavePath);
                data = JsonUtility.FromJson<SessionSaveData>(json);
                if (data != null && data.version == SessionSaveData.CurrentVersion) { Economy.EconomyService.RecoverCheckpoint(data); Achievements.AchievementService.RecoverCheckpoint(data); }
                return data != null && data.version == SessionSaveData.CurrentVersion;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not load the saved 3D Flood Fill session: {exception.Message}");
                data = null;
                return false;
            }
        }

        public static bool Save(SessionSaveData data)
        {
            if (data == null)
            {
                return false;
            }

            string temporaryPath = SavePath + ".tmp";
            try
            {
                string directory = Path.GetDirectoryName(SavePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                string json = JsonUtility.ToJson(data);
                File.WriteAllText(temporaryPath, json);
                File.Copy(temporaryPath, SavePath, true);
                File.Delete(temporaryPath);
                PowerUps.PowerUpInventory.Acknowledge(data.powerUpRevision);
                Economy.EconomyService.RecoverCheckpoint(data); Achievements.AchievementService.RecoverCheckpoint(data);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not save the 3D Flood Fill session: {exception.Message}");
                return false;
            }
        }

        public static void Delete()
        {
            try
            {
                if (File.Exists(SavePath))
                {
                    File.Delete(SavePath);
                }

                string temporaryPath = SavePath + ".tmp";
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not clear the saved 3D Flood Fill session: {exception.Message}");
            }
        }
    }
}
