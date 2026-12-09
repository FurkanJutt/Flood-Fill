using FloodFill.ThreeD.Audio;
using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using FloodFill.ThreeD.Solver;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Stopwatch = System.Diagnostics.Stopwatch;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace FloodFill.ThreeD
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "VoxelBoardManager3D")]
    public sealed partial class VoxelBoardManager : MonoBehaviour
    {
        public enum VoxelVolumeMode
        {
            HollowCube = 0,
            Procedural = 2,
            Items = 3
        }

        private static readonly Vector3Int[] Directions =
        {
            new Vector3Int(1, 0, 0),
            new Vector3Int(-1, 0, 0),
            new Vector3Int(0, 1, 0),
            new Vector3Int(0, -1, 0),
            new Vector3Int(0, 0, 1),
            new Vector3Int(0, 0, -1)
        };

        private static readonly List<RaycastResult> UiRaycastResults = new List<RaycastResult>();

        [Header("Volume")]
        [SerializeField, Min(1)] private int width = 6;
        [SerializeField, Min(1)] private int height = 6;
        [SerializeField, Min(1)] private int depth = 6;
        [SerializeField] private VoxelVolumeMode volumeMode = VoxelVolumeMode.Procedural;

        [Header("Procedural Shape")]
        [SerializeField] private ProceduralVoxelShapeSettings proceduralSettings =
            new ProceduralVoxelShapeSettings();

        [Header("Voxel Layout")]
        [SerializeField, Min(0.05f)] private float voxelSize = 1f;
        [SerializeField, Min(0f)] private float voxelGap = 0.01f;
        [SerializeField] private bool castVoxelShadows;

        [Header("Performance")]
        [SerializeField] private bool logGenerationPerformance;

        [Header("Selection")]
        [SerializeField] private Camera boardCamera;
        [SerializeField, Min(0f)] private float selectionDragThreshold = 12f;

        [Header("Recolor Wave")]
        [SerializeField, Min(0f)] private float waveStepDelay = 0.065f;

        [Header("Win Celebration")]
        [SerializeField, Range(0.1f, 1f)] private float winZoomScale = 0.72f;
        [SerializeField, Min(0.01f)] private float winZoomDuration = 0.80f;
        [SerializeField] private float winIntroTilt = 12f;
        [SerializeField] private float winIntroTurn = 100f;
        [SerializeField, Min(0.1f)] private float winRotationDuration = 7.5f;

        [Header("References")]
        [SerializeField] private Transform boardRoot;
        [SerializeField] private VoxelCell voxelPrefab;

        private readonly List<VoxelCell> allVoxels = new List<VoxelCell>();
        private readonly List<VoxelCell> capturedVoxels = new List<VoxelCell>();
        private readonly HashSet<VoxelCell> coveredVoxels = new HashSet<VoxelCell>();
        private readonly List<VoxelCell> voxelPool = new List<VoxelCell>();
        private int[] initialColorIndices = Array.Empty<int>();
        private VoxelCell[,,] cells;
        private bool[,,] activeMask;
        private VoxelShapeBounds activeBounds = VoxelShapeBounds.Invalid;
        private Color[] palette = Array.Empty<Color>();
        private bool inputEnabled = true;
        private bool pointerGestureActive;
        private bool gestureBeganOnColorButton;
        private bool gestureExceededDragThreshold;
        private int activePointerId = -1;
        private Vector2 pointerDownPosition;
        private Vector3 boardRestingScale = Vector3.one;
        private Quaternion boardRestingRotation = Quaternion.identity;
        private bool hasBoardRestingTransform;
        private bool menuPreviewActive;
        private Transform menuPreviewOriginalParent;
        private Vector3 menuPreviewOriginalPosition;
        private Quaternion menuPreviewOriginalRotation;
        private Vector3 menuPreviewOriginalScale;
        private DecorativeRotation menuPreviewRotation;
        private bool ownsMenuPreviewRotation;
        [SerializeField, Min(.1f)] private float startAnimationDuration = .55f;
        private Sequence startSequence;
        public bool IsStartAnimationPlaying { get; private set; }
        public event Action StartAnimationChanged;
        private Sequence winIntroSequence;
        private Tween winRotationTween;

        private enum PointerPhase
        {
            None,
            Pressed,
            Held,
            Released,
            Canceled
        }

        public event Action<VoxelCell> VoxelClicked;

        public int Width => width;
        public VoxelCell VoxelPrefab => voxelPrefab;
        public int Height => height;
        public int Depth => depth;
        public VoxelVolumeMode VolumeMode => volumeMode;
        public ProceduralVoxelShapeSettings ProceduralSettings => proceduralSettings;
        public VoxelShapeBounds ActiveBounds => activeBounds;
        public int LastGenerationSeed { get; private set; }
        public int? NumberedLevelSeed { get; set; }
        public int LastGenerationAttempt { get; private set; }
        public int LastTargetSolidVoxelCount { get; private set; }
        public int LastSolidVoxelCount { get; private set; }
        public int LastCreatedVoxelCount { get; private set; }
        public double LastLogicalGenerationMilliseconds { get; private set; }
        public double LastGrowthMilliseconds { get; private set; }
        public double LastNotchMilliseconds { get; private set; }
        public double LastExteriorFloodMilliseconds { get; private set; }
        public double LastSurfaceExtractionMilliseconds { get; private set; }
        public double LastValidationMilliseconds { get; private set; }
        public double LastVoxelSetupMilliseconds { get; private set; }
        public double LastVoxelColorMilliseconds { get; private set; }
        public int PooledVoxelCount => voxelPool.Count;
        public bool LogGenerationPerformance => logGenerationPerformance ||
            proceduralSettings != null && proceduralSettings.logGenerationPerformance;
        public int CurrentPlayerColor { get; private set; } = -1;
        public int CapturedVoxelCount => capturedVoxels.Count;
        public int TotalVoxelCount => allVoxels.Count;
        // Attempt coverage is cumulative; capturedVoxels remains the current connected component.
        public int CoveredVoxelCount => coveredVoxels.Count;
        public float CoveredPercentage => TotalVoxelCount > 0 ? CoveredVoxelCount * 100f / TotalVoxelCount : 0f;
        public int LastNewlyCapturedCount { get; private set; }
        private float audioLastWaveStart;
        private float audioFirstWaveStart;
        public float LastRecolorAnimationDuration { get; private set; }
        public float LastWinCelebrationDuration { get; private set; }
        public float CapturedPercentage => TotalVoxelCount > 0
            ? CapturedVoxelCount * 100f / TotalVoxelCount
            : 0f;
        // Reserve 100% for an actually complete board, even when the ratio rounds up.
        public int DisplayedCapturedPercentage => IsFullyCaptured ? 100 : Mathf.Min(99, Mathf.RoundToInt(CapturedPercentage));
        public bool IsFullyCaptured => TotalVoxelCount > 0 && CapturedVoxelCount == TotalVoxelCount;
        public bool HasActiveBoard => boardRoot != null && allVoxels.Count > 0;
        public VoxelCell StartingVoxel { get; private set; }

        public bool GenerateBoard(Color[] colors)
        {
            bool success = false;
            var routine = GenerateBoardRoutine(colors, value => success = value, false);
            while (routine.MoveNext()) { }
            return success;
        }

        public IEnumerator GenerateBoardAsync(Color[] colors, Action<bool> completed)
            => GenerateBoardRoutine(colors, completed, true);

        private IEnumerator GenerateBoardRoutine(Color[] colors, Action<bool> completed, bool incremental)
        {
            var release = ReleaseActiveVoxelsRoutine(incremental);
            while (release.MoveNext()) yield return release.Current;
            var slice = Stopwatch.StartNew();
            ResetLogicalBoardState();
            if (boardRoot == null || voxelPrefab == null || colors == null || colors.Length < 2)
            {
                Debug.LogError(
                    "Voxel board needs a Board Root, VoxelCell prefab, and at least two colors.",
                    this);
                completed(false); yield break;
            }

            CacheBoardRestingTransform();

            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);
            depth = Mathf.Max(1, depth);
            voxelSize = Mathf.Max(0.05f, voxelSize);
            voxelGap = Mathf.Max(0f, voxelGap);
            if (!TryCreateActiveMask())
            {
                completed(false); yield break;
            }

            palette = (Color[])colors.Clone();
            cells = new VoxelCell[width, height, depth];
            LastRecolorAnimationDuration = 0f;
            LastCreatedVoxelCount = 0;

            float spacing = voxelSize + voxelGap;
            Vector3 centerOffset = activeBounds.Center * spacing;
            int requiredVoxels = CountActiveMaskVoxels();
            if (initialColorIndices.Length < requiredVoxels)
            {
                initialColorIndices = new int[requiredVoxels];
            }

            Stopwatch setupWatch = Stopwatch.StartNew();
            System.Random fixedColorRandom = NumberedLevelSeed.HasValue
                ? new System.Random(unchecked(NumberedLevelSeed.Value ^ 0x5F3759DF))
                : volumeMode == VoxelVolumeMode.Procedural &&
                proceduralSettings != null && !proceduralSettings.useRandomSeed
                    ? new System.Random(unchecked(LastGenerationSeed ^ 0x5F3759DF))
                    : null;
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int z = 0; z < depth; z++)
                    {
                        if (!ShouldCreateVoxel(x, y, z))
                        {
                            continue;
                        }

                        int colorIndex = fixedColorRandom != null
                            ? fixedColorRandom.Next(0, palette.Length)
                            : UnityEngine.Random.Range(0, palette.Length);
                        VoxelCell voxel = AcquireVoxel(allVoxels.Count);
                        voxel.name = $"Voxel_{x}_{y}_{z}";
                        voxel.transform.localPosition = new Vector3(
                            x * spacing,
                            y * spacing,
                            z * spacing) - centerOffset;
                        voxel.transform.localRotation = Quaternion.identity;
                        voxel.transform.localScale = Vector3.one * voxelSize;
                        voxel.PrepareForReuse(x, y, z);
                        voxel.SetShadowCasting(castVoxelShadows);
                        cells[x, y, z] = voxel;
                        initialColorIndices[allVoxels.Count] = colorIndex;
                        allVoxels.Add(voxel);
                        if (incremental && slice.Elapsed.TotalMilliseconds >= 4)
                        {
                            setupWatch.Stop(); yield return null; setupWatch.Start(); slice.Restart();
                        }
                    }
                }
            }
            setupWatch.Stop();
            LastVoxelSetupMilliseconds = setupWatch.Elapsed.TotalMilliseconds;

            Stopwatch colorWatch = Stopwatch.StartNew();
            for (int i = 0; i < allVoxels.Count; i++)
            {
                int colorIndex = initialColorIndices[i];
                allVoxels[i].SetColor(colorIndex, palette[colorIndex]);
                if (incremental && slice.Elapsed.TotalMilliseconds >= 4)
                {
                    colorWatch.Stop(); yield return null; colorWatch.Start(); slice.Restart();
                }
            }
            colorWatch.Stop();
            LastVoxelColorMilliseconds = colorWatch.Elapsed.TotalMilliseconds;

            StartingVoxel = FindStartingVoxel();
            if (StartingVoxel == null)
            {
                Debug.LogError("3D Flood Fill could not find an active starting voxel.", this);
                ClearBoard();
                completed(false); yield break;
            }

            ResetAudioWaveBounds();
            CurrentPlayerColor = StartingVoxel.ColorIndex;
            CaptureInitialRegion();
            MarkPowerUpBoardChanged();
            Debug.Log(
                $"3D board generated: {width}x{height}x{depth}. Mode: {volumeMode}. " +
                $"Voxels generated: {TotalVoxelCount}. Starting voxel: " +
                $"({StartingVoxel.X},{StartingVoxel.Y},{StartingVoxel.Z}). " +
                $"Seed: {LastGenerationSeed}. Attempt: {LastGenerationAttempt}.",
                this);
            completed(true);
        }

        public bool TryCapturePersistentState(out VoxelBoardSaveData state)
        {
            state = null;
            if (cells == null || allVoxels.Count == 0 || StartingVoxel == null ||
                palette == null || palette.Length < 2)
            {
                return false;
            }

            var savedVoxels = new VoxelSaveData[allVoxels.Count];
            for (int i = 0; i < allVoxels.Count; i++)
            {
                VoxelCell voxel = allVoxels[i];
                if (voxel == null)
                {
                    return false;
                }

                savedVoxels[i] = new VoxelSaveData
                {
                    x = voxel.X,
                    y = voxel.Y,
                    z = voxel.Z,
                    colorIndex = voxel.ColorIndex,
                    captured = voxel.IsCaptured,
                    covered = coveredVoxels.Contains(voxel),
                    starting = voxel == StartingVoxel
                };
            }

            state = new VoxelBoardSaveData
            {
                width = width,
                height = height,
                depth = depth,
                volumeMode = (int)volumeMode,
                currentPlayerColor = CurrentPlayerColor,
                generationSeed = LastGenerationSeed,
                voxels = savedVoxels
            };
            return true;
        }

        public bool CanRestoreUnfinishedState(VoxelBoardSaveData state, Color[] colors)
        {
            if (boardRoot == null || voxelPrefab == null || !TryValidatePersistentState(state,colors,out _,out _)) return false;
            var occupied = new Dictionary<Vector3Int,VoxelSaveData>();
            int captured = 0; Vector3Int capturedOrigin = default;
            foreach (var voxel in state.voxels)
            {
                var position = new Vector3Int(voxel.x,voxel.y,voxel.z); occupied.Add(position,voxel);
                if (voxel.captured) { captured++; capturedOrigin = position; }
            }
            if (captured == 0 || captured == state.voxels.Length) return false;
            var visited = new HashSet<Vector3Int>(); var queue = new Queue<Vector3Int>();
            var first = state.voxels[0];var origin = new Vector3Int(first.x,first.y,first.z);
            visited.Add(origin);queue.Enqueue(origin);
            while (queue.Count > 0)
            {
                var position = queue.Dequeue();
                foreach (var direction in Directions)
                {
                    var next = position + direction;
                    if (occupied.ContainsKey(next) && visited.Add(next)) queue.Enqueue(next);
                }
            }
            if (visited.Count != occupied.Count) return false;
            visited.Clear();visited.Add(capturedOrigin);queue.Enqueue(capturedOrigin);
            while (queue.Count > 0)
            {
                var position = queue.Dequeue();
                foreach (var direction in Directions)
                {
                    var next = position + direction;
                    if (!occupied.TryGetValue(next,out var neighbor) || neighbor.colorIndex != state.currentPlayerColor) continue;
                    if (!neighbor.captured) return false;
                    if (visited.Add(next)) queue.Enqueue(next);
                }
            }
            return visited.Count == captured;
        }

        public bool RestorePersistentState(VoxelBoardSaveData state, Color[] colors)
        {
            if (boardRoot == null || voxelPrefab == null || !TryValidatePersistentState(
                    state,
                    colors,
                    out bool[,,] restoredMask,
                    out VoxelShapeBounds restoredBounds))
            {
                return false;
            }

            ReleaseActiveVoxels();
            ResetLogicalBoardState();
            CacheBoardRestingTransform();

            width = state.width;
            height = state.height;
            depth = state.depth;
            volumeMode = (VoxelVolumeMode)state.volumeMode;
            activeMask = restoredMask;
            activeBounds = restoredBounds;
            palette = (Color[])colors.Clone();
            cells = new VoxelCell[width, height, depth];
            LastGenerationSeed = state.generationSeed;
            LastGenerationAttempt = 1;
            LastTargetSolidVoxelCount = state.voxels.Length;
            LastSolidVoxelCount = state.voxels.Length;
            LastRecolorAnimationDuration = 0f;
            VisualsSettledAt = 0;

            float spacing = voxelSize + voxelGap;
            Vector3 centerOffset = activeBounds.Center * spacing;
            for (int i = 0; i < state.voxels.Length; i++)
            {
                VoxelSaveData savedVoxel = state.voxels[i];
                VoxelCell voxel = AcquireVoxel(allVoxels.Count);
                voxel.name = $"Voxel_{savedVoxel.x}_{savedVoxel.y}_{savedVoxel.z}";
                voxel.transform.localPosition = new Vector3(
                    savedVoxel.x * spacing,
                    savedVoxel.y * spacing,
                    savedVoxel.z * spacing) - centerOffset;
                voxel.transform.localRotation = Quaternion.identity;
                voxel.transform.localScale = Vector3.one * voxelSize;
                voxel.PrepareForReuse(savedVoxel.x, savedVoxel.y, savedVoxel.z);
                voxel.SetShadowCasting(castVoxelShadows);
                voxel.SetColor(savedVoxel.colorIndex, palette[savedVoxel.colorIndex]);
                cells[savedVoxel.x, savedVoxel.y, savedVoxel.z] = voxel;
                allVoxels.Add(voxel);
                if (savedVoxel.covered) coveredVoxels.Add(voxel);
                if (savedVoxel.starting)
                {
                    StartingVoxel = voxel;
                }

                if (savedVoxel.captured)
                {
                    voxel.SetCaptured(true, false);
                    capturedVoxels.Add(voxel);
                    coveredVoxels.Add(voxel);
                }
            }

            ResetAudioWaveBounds();
            CurrentPlayerColor = state.currentPlayerColor;
            MarkPowerUpBoardChanged();
            LastNewlyCapturedCount = 0;
            Debug.Log(
                $"Restored 3D board: {width}x{height}x{depth}, " +
                $"{TotalVoxelCount} voxels, {CapturedVoxelCount} captured.",
                this);
            return true;
        }

        private static bool TryValidatePersistentState(
            VoxelBoardSaveData state,
            Color[] colors,
            out bool[,,] restoredMask,
            out VoxelShapeBounds restoredBounds)
        {
            restoredMask = null;
            restoredBounds = VoxelShapeBounds.Invalid;
            if (state == null || colors == null || colors.Length < 2 ||
                state.width < 1 || state.height < 1 || state.depth < 1 ||
                state.width > 64 || state.height > 64 || state.depth > 64 ||
                !Enum.IsDefined(typeof(VoxelVolumeMode), state.volumeMode) ||
                state.currentPlayerColor < 0 || state.currentPlayerColor >= colors.Length ||
                state.voxels == null || state.voxels.Length == 0 ||
                state.voxels.Length > state.width * state.height * state.depth)
            {
                return false;
            }

            restoredMask = new bool[state.width, state.height, state.depth];
            int minX = state.width;
            int minY = state.height;
            int minZ = state.depth;
            int maxX = -1;
            int maxY = -1;
            int maxZ = -1;
            int startingCount = 0;
            int capturedCount = 0;
            for (int i = 0; i < state.voxels.Length; i++)
            {
                VoxelSaveData voxel = state.voxels[i];
                if (voxel == null || voxel.x < 0 || voxel.x >= state.width ||
                    voxel.y < 0 || voxel.y >= state.height ||
                    voxel.z < 0 || voxel.z >= state.depth ||
                    voxel.colorIndex < 0 || voxel.colorIndex >= colors.Length ||
                    restoredMask[voxel.x, voxel.y, voxel.z] ||
                    voxel.captured && voxel.colorIndex != state.currentPlayerColor)
                {
                    restoredMask = null;
                    return false;
                }

                restoredMask[voxel.x, voxel.y, voxel.z] = true;
                minX = Mathf.Min(minX, voxel.x);
                minY = Mathf.Min(minY, voxel.y);
                minZ = Mathf.Min(minZ, voxel.z);
                maxX = Mathf.Max(maxX, voxel.x);
                maxY = Mathf.Max(maxY, voxel.y);
                maxZ = Mathf.Max(maxZ, voxel.z);
                startingCount += voxel.starting ? 1 : 0;
                capturedCount += voxel.captured ? 1 : 0;
            }

            if (startingCount != 1 || capturedCount == 0)
            {
                restoredMask = null;
                return false;
            }

            restoredBounds = new VoxelShapeBounds(
                minX, maxX, minY, maxY, minZ, maxZ);
            return true;
        }

        private VoxelCell AcquireVoxel(int poolIndex)
        {
            VoxelCell voxel;
            if (poolIndex < voxelPool.Count)
            {
                voxel = voxelPool[poolIndex];
            }
            else
            {
                voxel = Instantiate(voxelPrefab, boardRoot);
                voxelPool.Add(voxel);
                LastCreatedVoxelCount++;
            }

            if (!voxel.gameObject.activeSelf)
            {
                voxel.gameObject.SetActive(true);
            }

            return voxel;
        }

        private int CountActiveMaskVoxels()
        {
            int count = 0;
            for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
            for (int z = 0; z < depth; z++)
            {
                if (activeMask[x, y, z])
                {
                    count++;
                }
            }

            return count;
        }

        private void ResetAudioWaveBounds()
        {
            audioFirstWaveStart = float.PositiveInfinity;
            audioLastWaveStart = 0f;
        }

        private void RecordAudioWave(float delay)
        {
            audioFirstWaveStart = Mathf.Min(audioFirstWaveStart, delay);
            audioLastWaveStart = Mathf.Max(audioLastWaveStart, delay);
        }

        public bool RecolorConnectedRegion(VoxelCell voxel, int colorIndex)
        {
            if (cells == null || voxel == null || colorIndex < 0 ||
                colorIndex >= palette.Length || GetCell(voxel.X, voxel.Y, voxel.Z) != voxel ||
                voxel.ColorIndex == colorIndex)
            {
                LastNewlyCapturedCount = 0;
                LastRecolorAnimationDuration = 0f;
                return false;
            }

            double audioWaveDspStart=UnityEngine.AudioSettings.dspTime;
            ResetAudioWaveBounds();
            int originalColorIndex = voxel.ColorIndex;
            int audioRecoloredUncaptured = 0;
            var queue = new Queue<VoxelCell>();
            var visited = new HashSet<VoxelCell>();
            var depthByVoxel = new Dictionary<VoxelCell, int>();
            queue.Enqueue(voxel);
            visited.Add(voxel);
            depthByVoxel.Add(voxel, 0);
            LastRecolorAnimationDuration = 0f;

            while (queue.Count > 0)
            {
                VoxelCell current = queue.Dequeue();
                int currentDepth = depthByVoxel[current];
                if (!current.IsCaptured) audioRecoloredUncaptured++;
                RecordAudioWave(currentDepth * waveStepDelay + current.ColorWaveStartOffset);
                float animationDuration = current.AnimateColor(
                    colorIndex,
                    palette[colorIndex],
                    currentDepth * waveStepDelay);
                LastRecolorAnimationDuration = Mathf.Max(
                    LastRecolorAnimationDuration,
                    animationDuration);
                for (int i = 0; i < Directions.Length; i++)
                {
                    Vector3Int direction = Directions[i];
                    VoxelCell neighbor = GetCell(
                        current.X + direction.x,
                        current.Y + direction.y,
                        current.Z + direction.z);
                    if (neighbor == null || visited.Contains(neighbor) ||
                        neighbor.ColorIndex != originalColorIndex)
                    {
                        continue;
                    }

                    visited.Add(neighbor);
                    depthByVoxel.Add(neighbor, currentDepth + 1);
                    queue.Enqueue(neighbor);
                }
            }

            RecalculateCapturedRegion(voxel);
            MergeScoringRegion();
            VisualsSettledAt = Time.time + LastRecolorAnimationDuration;
            MarkPowerUpBoardChanged(true);
            AudioSignals.BeginFlood(new AudioSignals.Wave(
                visited.Count + LastNewlyCapturedCount - audioRecoloredUncaptured, LastNewlyCapturedCount,
                LastRecolorAnimationDuration, audioLastWaveStart, waveStepDelay, float.IsPositiveInfinity(audioFirstWaveStart) ? 0f : audioFirstWaveStart, audioWaveDspStart));

            Debug.Log(
                $"Recolored {visited.Count} connected voxel(s) from " +
                $"({voxel.X},{voxel.Y},{voxel.Z}) to color {colorIndex}. " +
                $"Captured: {CapturedVoxelCount} / {TotalVoxelCount}.",
                this);
            return true;
        }

        public void SetInputEnabled(bool value)
        {
            inputEnabled = value;
            if (!inputEnabled)
            {
                CancelPointerGesture();
            }
        }

        public void SetBoardVisible(bool visible)
        {
            if (boardRoot != null) boardRoot.gameObject.SetActive(visible);
        }

        public bool ShowMenuPreview(Camera menuCamera)
        {
            if (!HasActiveBoard || menuCamera == null) return false;
            if (menuPreviewActive) RestoreMenuPreview();
            StopWinCelebration(true);
            menuPreviewOriginalParent = boardRoot.parent;
            menuPreviewOriginalPosition = boardRoot.localPosition;
            menuPreviewOriginalRotation = boardRoot.localRotation;
            menuPreviewOriginalScale = boardRoot.localScale;
            menuPreviewActive = true;

            if (!TryGetWorldBounds(out Bounds bounds))
            {
                menuPreviewActive = false;
                menuPreviewOriginalParent = null;
                return false;
            }
            float largestDimension = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            float previewScale = largestDimension > 0f ? 1.65f / largestDimension : 0.1f;
            boardRoot.SetParent(menuCamera.transform, false);
            boardRoot.localPosition = new Vector3(0f, 1.15f, 8f);
            boardRoot.localRotation = Quaternion.Euler(-16f, 24f, 0f);
            boardRoot.localScale = Vector3.one * previewScale;
            boardRoot.gameObject.SetActive(true);
            if (menuPreviewRotation == null)
            {
                menuPreviewRotation = boardRoot.GetComponent<DecorativeRotation>();
                ownsMenuPreviewRotation = menuPreviewRotation == null;
                if (ownsMenuPreviewRotation) menuPreviewRotation = boardRoot.gameObject.AddComponent<DecorativeRotation>();
            }
            if (menuPreviewRotation != null) menuPreviewRotation.enabled = true;
            return true;
        }

        public bool RestoreMenuPreview()
        {
            if (!menuPreviewActive || boardRoot == null) return false;
            if (ownsMenuPreviewRotation && menuPreviewRotation != null)
                menuPreviewRotation.enabled = false;
            boardRoot.SetParent(menuPreviewOriginalParent, false);
            boardRoot.localPosition = menuPreviewOriginalPosition;
            boardRoot.localRotation = menuPreviewOriginalRotation;
            boardRoot.localScale = menuPreviewOriginalScale;
            boardRoot.gameObject.SetActive(false);
            menuPreviewActive = false;
            menuPreviewOriginalParent = null;
            return true;
        }

        public void PlayStartAnimation()
        {
            if (boardRoot == null) return;
            CacheBoardRestingTransform();
            boardRoot.DOKill();
            boardRoot.localScale = boardRestingScale * .82f;
            boardRoot.localRotation = boardRestingRotation;
            SetInputEnabled(false);
            SetStartAnimationPlaying(true);
            float duration = Mathf.Max(.1f, startAnimationDuration);
            startSequence = DOTween.Sequence().SetTarget(boardRoot).SetUpdate(true);
            startSequence.Append(boardRoot.DOScale(boardRestingScale, duration).SetEase(Ease.OutBack));
            startSequence.Join(boardRoot.DOLocalRotate(
                boardRestingRotation.eulerAngles + new Vector3(0, 360, 0), duration,
                RotateMode.FastBeyond360).SetEase(Ease.OutCubic));
            startSequence.OnComplete(() =>
            {
                boardRoot.localScale = boardRestingScale;
                boardRoot.localRotation = boardRestingRotation;
                startSequence = null;
                SetStartAnimationPlaying(false);
            });
            startSequence.OnKill(() =>
            {
                startSequence = null;
                SetStartAnimationPlaying(false);
            });
        }

        private void SetStartAnimationPlaying(bool value)
        {
            if (IsStartAnimationPlaying == value) return;
            IsStartAnimationPlaying = value;
            StartAnimationChanged?.Invoke();
        }

        public bool TrySelectVoxelAtScreenPosition(Vector2 screenPosition)
        {
            if (!inputEnabled || !TryGetVoxelAtScreenPosition(screenPosition, out VoxelCell voxel))
            {
                return false;
            }

            VoxelClicked?.Invoke(voxel);
            return true;
        }

        public VoxelCell GetCell(int x, int y, int z)
        {
            if (cells == null || x < 0 || x >= width || y < 0 || y >= height ||
                z < 0 || z >= depth)
            {
                return null;
            }

            return cells[x, y, z];
        }

        public bool TryCreateSolverSnapshot(out BoardSnapshot snapshot)
        {
            snapshot = null;
            if (cells == null || allVoxels.Count == 0 || StartingVoxel == null ||
                palette == null || palette.Length < 2 || palette.Length > byte.MaxValue)
            {
                return false;
            }

            int count = allVoxels.Count;
            var logicalIndices = new int[count];
            var colorIndices = new byte[count];
            int startingVoxel = -1;
            for (int i = 0; i < count; i++)
            {
                VoxelCell voxel = allVoxels[i];
                if (voxel == null || voxel.ColorIndex < 0 || voxel.ColorIndex >= palette.Length)
                {
                    return false;
                }

                logicalIndices[i] = voxel.X + width * (voxel.Y + height * voxel.Z);
                colorIndices[i] = (byte)voxel.ColorIndex;
                if (voxel == StartingVoxel)
                {
                    startingVoxel = i;
                }
            }

            if (startingVoxel < 0)
            {
                return false;
            }

            snapshot = new BoardSnapshot(
                width,
                height,
                depth,
                palette.Length,
                logicalIndices,
                colorIndices,
                startingVoxel);
            return true;
        }

        public bool TryGetWorldBounds(out Bounds bounds)
        {
            bounds = default;
            if (boardRoot == null || !activeBounds.IsValid || allVoxels.Count == 0)
            {
                return false;
            }

            float spacing = voxelSize + voxelGap;
            Vector3 localSize = new Vector3(
                (activeBounds.Width - 1) * spacing + voxelSize,
                (activeBounds.Height - 1) * spacing + voxelSize,
                (activeBounds.Depth - 1) * spacing + voxelSize);
            Vector3 halfSize = localSize * 0.5f;
            bool initialized = false;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 worldPoint = boardRoot.TransformPoint(new Vector3(
                    halfSize.x * x,
                    halfSize.y * y,
                    halfSize.z * z));
                if (!initialized)
                {
                    bounds = new Bounds(worldPoint, Vector3.zero);
                    initialized = true;
                }
                else
                {
                    bounds.Encapsulate(worldPoint);
                }
            }

            return initialized;
        }

        public void ClearBoard()
        {
            MarkPowerUpBoardChanged();
            ReleaseActiveVoxels();
            ResetLogicalBoardState();
        }

        [ContextMenu("Clear Voxel Pool")]
        public void ClearPool()
        {
            ClearBoard();
            for (int i = voxelPool.Count - 1; i >= 0; i--)
            {
                VoxelCell voxel = voxelPool[i];
                if (voxel == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(voxel.gameObject);
                }
                else
                {
                    DestroyImmediate(voxel.gameObject);
                }
            }

            voxelPool.Clear();
        }

        private void ReleaseActiveVoxels()
        {
            var routine = ReleaseActiveVoxelsRoutine(false);
            while (routine.MoveNext()) { }
        }

        private IEnumerator ReleaseActiveVoxelsRoutine(bool incremental)
        {
            var slice = Stopwatch.StartNew();
            CancelPointerGesture();
            StopWinCelebration(true);
            FinishPowerVisuals();
            for (int i = 0; i < allVoxels.Count; i++)
            {
                VoxelCell voxel = allVoxels[i];
                if (voxel != null)
                {
                    voxel.ResetForPool();
                    voxel.gameObject.SetActive(false);
                    if (incremental && slice.Elapsed.TotalMilliseconds >= 4)
                    { yield return null; slice.Restart(); }
                }
            }

            allVoxels.Clear();
            capturedVoxels.Clear();
        }

        private void ResetLogicalBoardState()
        {
            coveredVoxels.Clear();
            VisualsSettledAt=0;
            cells = null;
            activeMask = null;
            activeBounds = VoxelShapeBounds.Invalid;
            palette = Array.Empty<Color>();
            CurrentPlayerColor = -1;
            LastNewlyCapturedCount = 0;
            LastRecolorAnimationDuration = 0f;
            LastWinCelebrationDuration = 0f;
            LastGenerationSeed = 0;
            LastGenerationAttempt = 0;
            LastTargetSolidVoxelCount = 0;
            LastSolidVoxelCount = 0;
            LastCreatedVoxelCount = 0;
            LastLogicalGenerationMilliseconds = 0d;
            LastGrowthMilliseconds = 0d;
            LastNotchMilliseconds = 0d;
            LastExteriorFloodMilliseconds = 0d;
            LastSurfaceExtractionMilliseconds = 0d;
            LastValidationMilliseconds = 0d;
            LastVoxelSetupMilliseconds = 0d;
            LastVoxelColorMilliseconds = 0d;
            StartingVoxel = null;
        }

        public float PlayWinCelebration()
        {
            if (!IsFullyCaptured || boardRoot == null)
            {
                LastWinCelebrationDuration = Mathf.Max(0f, LastRecolorAnimationDuration);
                return LastWinCelebrationDuration;
            }

            CacheBoardRestingTransform();
            StopWinCelebration(true);

            float waveDelay = Mathf.Max(0f, LastRecolorAnimationDuration);
            float zoomDuration = Mathf.Max(0.01f, winZoomDuration);
            Vector3 zoomedScale = boardRestingScale * Mathf.Clamp(winZoomScale, 0.1f, 1f);

            winIntroSequence = DOTween.Sequence()
                .AppendInterval(waveDelay)
                .Append(boardRoot.DOScale(zoomedScale, zoomDuration).SetEase(Ease.InOutSine))
                .Join(boardRoot.DOLocalRotate(
                        new Vector3(winIntroTilt, winIntroTurn, 0f),
                        zoomDuration,
                        RotateMode.LocalAxisAdd)
                    .SetEase(Ease.InOutCubic))
                .OnComplete(() =>
                {
                    winIntroSequence = null;
                    StartWinBackgroundRotation();
                });

            if(MergeVisualsPending)winIntroSequence.Pause();
            LastWinCelebrationDuration = waveDelay + zoomDuration;
            return LastWinCelebrationDuration;
        }

        public void Configure(
            Transform root,
            VoxelCell prefab,
            int boardWidth,
            int boardHeight,
            int boardDepth,
            float size,
            float gap,
            VoxelVolumeMode mode)
        {
            boardRoot = root;
            hasBoardRestingTransform = false;
            voxelPrefab = prefab;
            width = Mathf.Max(1, boardWidth);
            height = Mathf.Max(1, boardHeight);
            depth = Mathf.Max(1, boardDepth);
            voxelSize = Mathf.Max(0.05f, size);
            voxelGap = Mathf.Max(0f, gap);
            volumeMode = mode;
        }

        private void CacheBoardRestingTransform()
        {
            if (hasBoardRestingTransform || boardRoot == null)
            {
                return;
            }

            boardRestingScale = boardRoot.localScale;
            boardRestingRotation = boardRoot.localRotation;
            hasBoardRestingTransform = true;
        }

        private void StartWinBackgroundRotation()
        {
            if (boardRoot == null)
            {
                return;
            }

            winRotationTween?.Kill();
            winRotationTween = boardRoot.DOLocalRotate(
                    new Vector3(0f, 360f, 0f),
                    Mathf.Max(0.1f, winRotationDuration),
                    RotateMode.LocalAxisAdd)
                .SetEase(Ease.Linear)
                .SetLoops(-1, LoopType.Incremental);
        }

        private void StopWinCelebration(bool restoreTransform)
        {
            winIntroSequence?.Kill();
            winRotationTween?.Kill();
            if (boardRoot != null)
            {
                boardRoot.DOKill();
            }
            winIntroSequence = null;
            winRotationTween = null;

            if (restoreTransform && boardRoot != null && hasBoardRestingTransform)
            {
                boardRoot.localScale = boardRestingScale;
                boardRoot.localRotation = boardRestingRotation;
            }
        }

        public void SetVolumeMode(VoxelVolumeMode mode)
        {
            volumeMode = mode;
        }

        public void SetDimensions(int size)
        {
            int clampedSize = Mathf.Max(1, size);
            width = clampedSize;
            height = clampedSize;
            depth = clampedSize;
        }

        public bool IsActiveCoordinate(int x, int y, int z)
        {
            return activeMask != null && x >= 0 && x < width &&
                y >= 0 && y < height && z >= 0 && z < depth && activeMask[x, y, z];
        }

        private bool ShouldCreateVoxel(int x, int y, int z)
        {
            return IsActiveCoordinate(x, y, z);
        }

        private bool TryCreateActiveMask()
        {
            if (volumeMode == VoxelVolumeMode.Items)
            {
                LastGenerationSeed = NumberedLevelSeed ?? 12345;
                activeMask = ItemShape.Generate(width,height,depth,LastGenerationSeed,out activeBounds);
                LastGenerationAttempt = 1;
                LastTargetSolidVoxelCount = LastSolidVoxelCount = CountActiveMaskVoxels();
                LastLogicalGenerationMilliseconds = 0;
                return LastSolidVoxelCount > 0;
            }
            if (volumeMode == VoxelVolumeMode.HollowCube)
            {
                Stopwatch logicalWatch = Stopwatch.StartNew();
                activeMask = CreateHollowCubeMask();
                logicalWatch.Stop();
                activeBounds = new VoxelShapeBounds(
                    0,
                    width - 1,
                    0,
                    height - 1,
                    0,
                    depth - 1);
                LastGenerationSeed = NumberedLevelSeed ?? 0;
                LastGenerationAttempt = 1;
                LastTargetSolidVoxelCount = CountActiveMaskVoxels();
                LastSolidVoxelCount = LastTargetSolidVoxelCount;
                LastLogicalGenerationMilliseconds = logicalWatch.Elapsed.TotalMilliseconds;
                return true;
            }

            if (proceduralSettings == null)
            {
                proceduralSettings = new ProceduralVoxelShapeSettings();
            }

            int seed = NumberedLevelSeed ?? (proceduralSettings.useRandomSeed
                ? Guid.NewGuid().GetHashCode()
                : proceduralSettings.fixedSeed);
            Stopwatch logicalGenerationWatch = Stopwatch.StartNew();
            if (!ProceduralVoxelShapeGenerator.TryGenerate(
                    width,
                    height,
                    depth,
                    proceduralSettings,
                    seed,
                    out ProceduralVoxelShapeResult result))
            {
                logicalGenerationWatch.Stop();
                Debug.LogError(
                    $"Procedural 3D shape generation failed after " +
                    $"{proceduralSettings.maxGenerationAttempts} attempts. " +
                    "Falling back to a hollow cube.",
                    this);
                activeMask = CreateHollowCubeMask();
                activeBounds = new VoxelShapeBounds(
                    0,
                    width - 1,
                    0,
                    height - 1,
                    0,
                    depth - 1);
                LastGenerationSeed = seed;
                LastGenerationAttempt = proceduralSettings.maxGenerationAttempts;
                LastTargetSolidVoxelCount = CountActiveMaskVoxels();
                LastSolidVoxelCount = LastTargetSolidVoxelCount;
                LastLogicalGenerationMilliseconds =
                    logicalGenerationWatch.Elapsed.TotalMilliseconds;
                return true;
            }
            logicalGenerationWatch.Stop();

            activeMask = result.Mask;
            activeBounds = result.Bounds;
            LastGenerationSeed = result.Seed;
            LastGenerationAttempt = result.GenerationAttempt;
            LastTargetSolidVoxelCount = result.TargetSolidVoxelCount;
            LastSolidVoxelCount = result.SolidVoxelCount;
            LastLogicalGenerationMilliseconds = result.Timings.TotalMilliseconds;
            LastGrowthMilliseconds = result.Timings.GrowthMilliseconds;
            LastNotchMilliseconds = result.Timings.NotchMilliseconds;
            LastExteriorFloodMilliseconds = result.Timings.ExteriorFloodMilliseconds;
            LastSurfaceExtractionMilliseconds = result.Timings.SurfaceExtractionMilliseconds;
            LastValidationMilliseconds = result.Timings.ValidationMilliseconds;
            if (proceduralSettings.logGenerationDetails)
            {
                float fill = result.ActiveVoxelCount * 100f / (width * height * depth);
                Debug.Log(
                    $"Procedural 3D shell generated with {result.ActiveVoxelCount} voxels " +
                    $"({fill:0.#}% of logical volume). Bounds: " +
                    $"{activeBounds.Width}x{activeBounds.Height}x{activeBounds.Depth}. " +
                    $"Seed: {result.Seed}. Attempt: {result.GenerationAttempt}.",
                    this);
            }

            return true;
        }

        public void LogLastGenerationPerformance(
            double cameraFramingMilliseconds,
            double totalRestartMilliseconds)
        {
            if (!LogGenerationPerformance)
            {
                return;
            }

            Debug.Log(
                $"[3D Generation]\n" +
                $"Volume: {width}x{height}x{depth}\n" +
                $"Logical volume: {width * height * depth}\n" +
                $"Target solid voxels: {LastTargetSolidVoxelCount}\n" +
                $"Actual solid voxels: {LastSolidVoxelCount}\n" +
                $"Surface/playable voxels: {TotalVoxelCount}\n" +
                $"Generation attempt: {LastGenerationAttempt}\n" +
                $"Growth: {LastGrowthMilliseconds:0.###} ms\n" +
                $"Notch batch: {LastNotchMilliseconds:0.###} ms\n" +
                $"Exterior flood: {LastExteriorFloodMilliseconds:0.###} ms\n" +
                $"Surface extraction: {LastSurfaceExtractionMilliseconds:0.###} ms\n" +
                $"Validation: {LastValidationMilliseconds:0.###} ms\n" +
                $"Logical generation: {LastLogicalGenerationMilliseconds:0.###} ms\n" +
                $"Voxel pool/setup: {LastVoxelSetupMilliseconds:0.###} ms " +
                $"({LastCreatedVoxelCount} created, {TotalVoxelCount - LastCreatedVoxelCount} reused)\n" +
                $"Voxel color setup: {LastVoxelColorMilliseconds:0.###} ms\n" +
                $"Camera framing: {cameraFramingMilliseconds:0.###} ms\n" +
                $"Pool size: {PooledVoxelCount}\n" +
                $"Total restart: {totalRestartMilliseconds:0.###} ms",
                this);
        }

        [ContextMenu("Benchmark Procedural Generator")]
        private void BenchmarkProceduralGenerator()
        {
            if (proceduralSettings == null)
            {
                proceduralSettings = new ProceduralVoxelShapeSettings();
            }

            BenchmarkLogicalSize(8, 100);
            BenchmarkLogicalSize(12, 100);
            BenchmarkLogicalSize(16, 100);
        }

        private void BenchmarkLogicalSize(int size, int iterations)
        {
            double minimum = double.MaxValue;
            double maximum = 0d;
            double total = 0d;
            int successes = 0;
            for (int i = 0; i < iterations; i++)
            {
                Stopwatch watch = Stopwatch.StartNew();
                bool success = ProceduralVoxelShapeGenerator.TryGenerate(
                    size,
                    size,
                    size,
                    proceduralSettings,
                    700001 + i,
                    out _);
                watch.Stop();
                double elapsed = watch.Elapsed.TotalMilliseconds;
                minimum = Math.Min(minimum, elapsed);
                maximum = Math.Max(maximum, elapsed);
                total += elapsed;
                if (success)
                {
                    successes++;
                }
            }

            Debug.Log(
                $"[3D Logical Benchmark] {size}x{size}x{size}, " +
                $"runs={iterations}, success={successes}, min={minimum:0.###} ms, " +
                $"average={total / iterations:0.###} ms, max={maximum:0.###} ms",
                this);
        }

        private bool[,,] CreateHollowCubeMask()
        {
            var mask = new bool[width, height, depth];
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int z = 0; z < depth; z++)
                    {
                        mask[x, y, z] = x == 0 || x == width - 1 ||
                            y == 0 || y == height - 1 || z == 0 || z == depth - 1;
                    }
                }
            }

            return mask;
        }

        private VoxelCell FindStartingVoxel()
        {
            VoxelCell best = null;
            int bestScore = int.MaxValue;
            for (int i = 0; i < allVoxels.Count; i++)
            {
                VoxelCell candidate = allVoxels[i];
                int score = candidate.X + candidate.Y + candidate.Z;
                if (best == null || score < bestScore ||
                    score == bestScore && IsLexicographicallyEarlier(candidate, best))
                {
                    best = candidate;
                    bestScore = score;
                }
            }

            return best;
        }

        private static bool IsLexicographicallyEarlier(VoxelCell left, VoxelCell right)
        {
            return left.X < right.X ||
                left.X == right.X && left.Y < right.Y ||
                left.X == right.X && left.Y == right.Y && left.Z < right.Z;
        }

        private void CaptureInitialRegion()
        {
            var queue = new Queue<VoxelCell>();
            var visited = new HashSet<VoxelCell>();
            queue.Enqueue(StartingVoxel);
            visited.Add(StartingVoxel);
            StartingVoxel.SetCaptured(true, false);
            capturedVoxels.Add(StartingVoxel);
            coveredVoxels.Add(StartingVoxel);

            while (queue.Count > 0)
            {
                VoxelCell current = queue.Dequeue();
                for (int i = 0; i < Directions.Length; i++)
                {
                    Vector3Int direction = Directions[i];
                    VoxelCell neighbor = GetCell(
                        current.X + direction.x,
                        current.Y + direction.y,
                        current.Z + direction.z);
                    if (neighbor == null || visited.Contains(neighbor) ||
                        neighbor.ColorIndex != CurrentPlayerColor)
                    {
                        continue;
                    }

                    visited.Add(neighbor);
                    queue.Enqueue(neighbor);
                    neighbor.SetCaptured(true, false);
                    capturedVoxels.Add(neighbor);
                    coveredVoxels.Add(neighbor);
                }
            }

            LastNewlyCapturedCount = 0;
        }

        private void RecalculateCapturedRegion(VoxelCell originVoxel, bool animateCaptures = true)
        {
            var previouslyCaptured = new HashSet<VoxelCell>(capturedVoxels);
            for (int i = 0; i < capturedVoxels.Count; i++)
            {
                capturedVoxels[i].SetCaptured(false, false);
            }

            capturedVoxels.Clear();
            CurrentPlayerColor = originVoxel.ColorIndex;

            var queue = new Queue<VoxelCell>();
            var visited = new HashSet<VoxelCell>();
            var depthByVoxel = new Dictionary<VoxelCell, int>();
            queue.Enqueue(originVoxel);
            visited.Add(originVoxel);
            depthByVoxel.Add(originVoxel, 0);
            float originAnimationDuration = originVoxel.SetCaptured(true, animateCaptures && !previouslyCaptured.Contains(originVoxel));
            LastRecolorAnimationDuration = Mathf.Max(LastRecolorAnimationDuration, originAnimationDuration);
            if (originAnimationDuration > 0f) RecordAudioWave(0f);
            capturedVoxels.Add(originVoxel);
            coveredVoxels.Add(originVoxel);

            while (queue.Count > 0)
            {
                VoxelCell current = queue.Dequeue();
                int currentDepth = depthByVoxel[current];
                for (int i = 0; i < Directions.Length; i++)
                {
                    Vector3Int direction = Directions[i];
                    VoxelCell neighbor = GetCell(
                        current.X + direction.x,
                        current.Y + direction.y,
                        current.Z + direction.z);
                    if (neighbor == null || visited.Contains(neighbor) ||
                        neighbor.ColorIndex != CurrentPlayerColor)
                    {
                        continue;
                    }

                    visited.Add(neighbor);
                    int neighborDepth = currentDepth + 1;
                    depthByVoxel.Add(neighbor, neighborDepth);
                    queue.Enqueue(neighbor);
                    float captureAnimationDuration = neighbor.SetCaptured(
                        true,
                        animateCaptures && !previouslyCaptured.Contains(neighbor),
                        neighborDepth * waveStepDelay);
                    if (captureAnimationDuration > 0f)
                        RecordAudioWave(neighborDepth * waveStepDelay);
                    LastRecolorAnimationDuration = Mathf.Max(
                        LastRecolorAnimationDuration,
                        captureAnimationDuration);
                    capturedVoxels.Add(neighbor);
                    coveredVoxels.Add(neighbor);
                }
            }

            LastNewlyCapturedCount = 0;
            for (int i = 0; i < capturedVoxels.Count; i++)
            {
                if (!previouslyCaptured.Contains(capturedVoxels[i]))
                {
                    LastNewlyCapturedCount++;
                }
            }
        }

        private bool TryGetVoxelAtScreenPosition(
            Vector2 screenPosition,
            out VoxelCell voxel)
        {
            voxel = null;
            Camera inputCamera = boardCamera != null ? boardCamera : Camera.main;
            if (cells == null || inputCamera == null)
            {
                return false;
            }

            Ray ray = inputCamera.ScreenPointToRay(screenPosition);
            if (!Physics.Raycast(ray, out RaycastHit hit) ||
                !hit.collider.TryGetComponent(out voxel))
            {
                voxel = hit.collider != null
                    ? hit.collider.GetComponentInParent<VoxelCell>()
                    : null;
            }

            return voxel != null && GetCell(voxel.X, voxel.Y, voxel.Z) == voxel;
        }

        private void Update()
        {
            if (!inputEnabled || !TryGetPointerState(
                    out Vector2 screenPosition,
                    out int pointerId,
                    out PointerPhase pointerPhase))
            {
                return;
            }

            if (pointerPhase == PointerPhase.Pressed)
            {
                BeginPointerGesture(screenPosition, pointerId);
                return;
            }

            if (!pointerGestureActive || pointerId != activePointerId)
            {
                return;
            }

            if (pointerPhase == PointerPhase.Held)
            {
                if (Vector2.Distance(pointerDownPosition, screenPosition) > selectionDragThreshold)
                {
                    gestureExceededDragThreshold = true;
                }
                return;
            }

            if (pointerPhase == PointerPhase.Released)
            {
                bool canSelect = !IsPointerOverBlockingUI(screenPosition) &&
                    !IsPointerOverColorButton(screenPosition) &&
                    (!gestureExceededDragThreshold || gestureBeganOnColorButton);
                CancelPointerGesture();
                if (canSelect)
                {
                    TrySelectVoxelAtScreenPosition(screenPosition);
                }
                return;
            }

            if (pointerPhase == PointerPhase.Canceled)
            {
                CancelPointerGesture();
            }
        }

        private void BeginPointerGesture(Vector2 screenPosition, int pointerId)
        {
            if (IsPointerOverBlockingUI(screenPosition))
            {
                return;
            }

            pointerGestureActive = true;
            activePointerId = pointerId;
            pointerDownPosition = screenPosition;
            gestureExceededDragThreshold = false;
            gestureBeganOnColorButton = IsPointerOverColorButton(screenPosition);
        }

        private void CancelPointerGesture()
        {
            pointerGestureActive = false;
            gestureBeganOnColorButton = false;
            gestureExceededDragThreshold = false;
            activePointerId = -1;
        }

        private static bool IsPointerOverBlockingUI(Vector2 screenPosition)
        {
            PopulateUiRaycastResults(screenPosition);
            for (int i = 0; i < UiRaycastResults.Count; i++)
            {
                RaycastResult result = UiRaycastResults[i];
                if (result.module is GraphicRaycaster &&
                    result.gameObject.GetComponentInParent<ColorButton>() == null)
                {
                    UiRaycastResults.Clear();
                    return true;
                }
            }

            UiRaycastResults.Clear();
            return false;
        }

        private static bool IsPointerOverColorButton(Vector2 screenPosition)
        {
            PopulateUiRaycastResults(screenPosition);
            for (int i = 0; i < UiRaycastResults.Count; i++)
            {
                if (UiRaycastResults[i].gameObject.GetComponentInParent<ColorButton>() != null)
                {
                    UiRaycastResults.Clear();
                    return true;
                }
            }

            UiRaycastResults.Clear();
            return false;
        }

        private static void PopulateUiRaycastResults(Vector2 screenPosition)
        {
            UiRaycastResults.Clear();
            if (EventSystem.current == null)
            {
                return;
            }

            var pointerData = new PointerEventData(EventSystem.current)
            {
                position = screenPosition
            };
            EventSystem.current.RaycastAll(pointerData, UiRaycastResults);
        }

        private static bool TryGetPointerState(
            out Vector2 screenPosition,
            out int pointerId,
            out PointerPhase pointerPhase)
        {
#if ENABLE_INPUT_SYSTEM
            if (Touchscreen.current != null)
            {
                var primaryTouch = Touchscreen.current.primaryTouch;
                if (primaryTouch.press.wasPressedThisFrame)
                {
                    screenPosition = primaryTouch.position.ReadValue();
                    pointerId = primaryTouch.touchId.ReadValue();
                    pointerPhase = PointerPhase.Pressed;
                    return true;
                }

                if (primaryTouch.press.wasReleasedThisFrame)
                {
                    screenPosition = primaryTouch.position.ReadValue();
                    pointerId = primaryTouch.touchId.ReadValue();
                    pointerPhase = PointerPhase.Released;
                    return true;
                }

                if (primaryTouch.press.isPressed)
                {
                    screenPosition = primaryTouch.position.ReadValue();
                    pointerId = primaryTouch.touchId.ReadValue();
                    pointerPhase = PointerPhase.Held;
                    return true;
                }
            }

            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                screenPosition = Mouse.current.position.ReadValue();
                pointerId = -1;
                pointerPhase = PointerPhase.Pressed;
                return true;
            }

            if (Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame)
            {
                screenPosition = Mouse.current.position.ReadValue();
                pointerId = -1;
                pointerPhase = PointerPhase.Released;
                return true;
            }

            if (Mouse.current != null && Mouse.current.leftButton.isPressed)
            {
                screenPosition = Mouse.current.position.ReadValue();
                pointerId = -1;
                pointerPhase = PointerPhase.Held;
                return true;
            }
#else
            if (Input.touchCount > 0)
            {
                Touch touch = Input.GetTouch(0);
                screenPosition = touch.position;
                pointerId = touch.fingerId;
                pointerPhase = touch.phase switch
                {
                    TouchPhase.Began => PointerPhase.Pressed,
                    TouchPhase.Ended => PointerPhase.Released,
                    TouchPhase.Canceled => PointerPhase.Canceled,
                    _ => PointerPhase.Held
                };
                return true;
            }

            if (Input.GetMouseButtonDown(0))
            {
                screenPosition = Input.mousePosition;
                pointerId = -1;
                pointerPhase = PointerPhase.Pressed;
                return true;
            }

            if (Input.GetMouseButtonUp(0))
            {
                screenPosition = Input.mousePosition;
                pointerId = -1;
                pointerPhase = PointerPhase.Released;
                return true;
            }

            if (Input.GetMouseButton(0))
            {
                screenPosition = Input.mousePosition;
                pointerId = -1;
                pointerPhase = PointerPhase.Held;
                return true;
            }
#endif

            screenPosition = default;
            pointerId = -1;
            pointerPhase = PointerPhase.None;
            return false;
        }

        private void OnValidate()
        {
            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);
            depth = Mathf.Max(1, depth);
            voxelSize = Mathf.Max(0.05f, voxelSize);
            voxelGap = Mathf.Max(0f, voxelGap);
            selectionDragThreshold = Mathf.Max(0f, selectionDragThreshold);
            waveStepDelay = Mathf.Max(0f, waveStepDelay);
            winZoomScale = Mathf.Clamp(winZoomScale, 0.1f, 1f);
            winZoomDuration = Mathf.Max(0.01f, winZoomDuration);
            winRotationDuration = Mathf.Max(0.1f, winRotationDuration);
            if (proceduralSettings == null)
            {
                proceduralSettings = new ProceduralVoxelShapeSettings();
            }
        }

        private void OnDestroy()
        {
            StopWinCelebration(false);
        }
    }
}
