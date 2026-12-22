using Godot;
using Vibecraft.Sim;
using Vibecraft.Sim.Input;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Client;

/// <summary>World-space pose resolved from the deterministic simulation and model-manifest bounds.</summary>
public sealed record UnitCameraPose(
    int UnitId,
    string TypeId,
    string? Tag,
    Vector3 WorldPosition,
    float GroundY,
    float FlightAltitude,
    float YawRadians,
    float ModelScale,
    float ModelHeight,
    float EyeHeight,
    Vector3 HeadPosition,
    Vector3 Forward,
    Vector3 Right,
    bool IsAlive);

/// <summary>Resolved cinematic camera pose (perspective or tactical orthographic focus).</summary>
public readonly record struct CameraPose(
    Vector3 Position,
    Vector3 LookAt,
    float Fov,
    float Roll,
    bool IsOrthographic = false,
    Vec2 OrthoCenter = default,
    float OrthoCellSize = 26f,
    float OrthoYawDegrees = 45f);

public enum WitnessCameraMode
{
    Off,
    OverShoulder,
    UnitPov
}

/// <summary>
/// Dual-rig camera director for Phase 2 cinematic shots, spline/PoV rails and player
/// Witness Mode. The tactical orthographic Camera3D is never modified during normal
/// play; the director owns only temporary overrides and restores exact player state.
/// </summary>
public sealed class CameraDirector
{
    public const float MinFov = 28f;
    public const float MaxFov = 75f;
    public const int DefaultTargetLostTicks = 20;

    private CameraShotDefinition? _activeShot;
    private bool _activeShotIsStory;
    private bool _activeShotIsWitness;
    private double _elapsedSeconds;
    private double _blendElapsed;
    private double _blendDuration;
    private CameraPose? _blendFromPose;
    private CameraPose? _lastPerspectivePose;
    private CameraPose? _lastValidPose;
    private CameraPose? _smoothedShoulderPose;
    private string? _completedStoryShotId;
    private int _tickRate = 20;
    private double _lostSeconds;
    private double _timeSeconds;
    private bool _captureHeld;
    private int _povExcludedUnitId = -1;

    public AccessibilitySettings Settings { get; set; } = AccessibilitySettings.Default;

    public CameraShotDefinition? ActiveShot => _activeShot;

    public string? ActiveShotId => _activeShot?.Id;

    public bool IsShotActive => _activeShot is not null;

    public bool IsPerspectiveActive { get; private set; }

    public bool IsOrthoTacticalFocusActive { get; private set; }

    public bool ActiveShotIsStory => _activeShotIsStory;

    public bool ActiveShotIsWitness => _activeShotIsWitness;

    public CameraPose CurrentPose { get; private set; }

    public bool HasValidPose { get; private set; }

    public float LastShakeMagnitude { get; private set; }

    public int LostTargetTicks => (int)MathF.Floor((float)(_lostSeconds * _tickRate));

    public int LostTargetHoldTicks { get; private set; } = DefaultTargetLostTicks;

    public bool HeldLastPose { get; private set; }

    public int FallbackActivatedCount { get; private set; }

    public string? LastFallbackShotId { get; private set; }

    public int PovExcludedUnitId => _povExcludedUnitId;

    public WitnessCameraMode WitnessMode { get; private set; } = WitnessCameraMode.Off;

    public int WitnessUnitId { get; private set; } = -1;

    public bool IsWitnessActive => WitnessMode != WitnessCameraMode.Off;

    public float ShotProgress { get; private set; }

    public float CurrentFov { get; private set; } = 55f;

    public Vec2 CurrentOrthoCenter { get; private set; }

    public float CurrentOrthoCellSize { get; private set; } = 26f;

    public float CurrentOrthoYawDegrees { get; private set; } = 45f;

    public Vector3 FocusPoint { get; private set; }

    public bool ShowPipInset => _activeShot?.PipInset == true && Settings.AllowPipInset;

    public bool SuppressHud => _activeShot?.SuppressHud == true;

    public bool LetterboxRequested => _activeShot?.Letterbox == true;

    public bool IgnoreFogRequested => _activeShot?.IgnoreFog == true;

    public bool IsInputLockedCinematic { get; set; }

    public bool ShouldSuppressOverlays =>
        IsPerspectiveActive && (IsInputLockedCinematic || SuppressHud);

    public void Configure(int tickRate, AccessibilitySettings settings)
    {
        _tickRate = Math.Max(1, tickRate);
        Settings = settings.Normalize();
    }

    public void Reset(WorldView3D? world = null)
    {
        if (world is not null)
        {
            world.SetPovExcludedUnit(null);
            world.SetFogOverride(false);
            world.SetPipInset(false, null);
            world.SetCinematicCameraMode(perspective: false, orthoTacticalFocus: false);
            world.RestorePlayerCameraState();
        }

        _activeShot = null;
        _activeShotIsStory = false;
        _activeShotIsWitness = false;
        _elapsedSeconds = 0;
        _blendElapsed = 0;
        _blendDuration = 0;
        _blendFromPose = null;
        _lastPerspectivePose = null;
        _lastValidPose = null;
        _smoothedShoulderPose = null;
        _completedStoryShotId = null;
        _lostSeconds = 0;
        _povExcludedUnitId = -1;
        _captureHeld = false;
        IsPerspectiveActive = false;
        IsOrthoTacticalFocusActive = false;
        HasValidPose = false;
        LastShakeMagnitude = 0f;
        HeldLastPose = false;
        ShotProgress = 0f;
        WitnessMode = WitnessCameraMode.Off;
        WitnessUnitId = -1;
        FallbackActivatedCount = 0;
        LastFallbackShotId = null;
    }

    public static float ApplyEase(CameraEase ease, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return ease switch
        {
            CameraEase.Linear => t,
            CameraEase.Cubic => t * t * t,
            _ => t * t * (3f - 2f * t)
        };
    }

    public static float ClampFov(float fov) =>
        float.IsFinite(fov) ? Math.Clamp(fov, MinFov, MaxFov) : 55f;

    private static Vector3 ToGodot(Vec3 value) => new(value.X, value.Y, value.Z);

    private static Vec3 ToSim(Vector3 value) => new(value.X, value.Y, value.Z);

    public static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        var t2 = t * t;
        var t3 = t2 * t;
        return 0.5f * (
            2f * p1 +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    public static CameraKeyframeDefinition EvaluateKeyframe(
        IReadOnlyList<CameraKeyframeDefinition> keyframes,
        float progress,
        out Vector3 position,
        out Vector3 lookAt,
        out float fov,
        out float roll)
    {
        if (keyframes.Count == 0)
        {
            position = Vector3.Zero;
            lookAt = new Vector3(0f, 0f, 1f);
            fov = 55f;
            roll = 0f;
            return new CameraKeyframeDefinition(0f, ToSim(position), ToSim(lookAt), fov, roll);
        }

        var ordered = keyframes.Count <= 1
            ? keyframes
            : keyframes.OrderBy(key => key.T).ThenBy(key => key.Position.X).ToArray();
        if (ordered.Count == 1)
        {
            var single = ordered[0];
            position = ToGodot(single.Position);
            lookAt = ToGodot(single.LookAt);
            fov = ClampFov(single.Fov <= 0f ? 55f : single.Fov);
            roll = single.Roll;
            return single;
        }

        var clamped = Math.Clamp(progress, 0f, 1f);
        var segment = 0;
        for (var i = 0; i < ordered.Count - 1; i++)
        {
            if (clamped >= ordered[i].T - 0.0001f && clamped <= ordered[i + 1].T + 0.0001f)
            {
                segment = i;
                break;
            }

            if (clamped > ordered[i + 1].T)
            {
                segment = i + 1;
                if (segment >= ordered.Count - 1)
                {
                    segment = ordered.Count - 2;
                }
            }
        }

        segment = Math.Clamp(segment, 0, ordered.Count - 2);
        var a = ordered[Math.Max(0, segment - 1)];
        var b = ordered[segment];
        var c = ordered[segment + 1];
        var d = ordered[Math.Min(ordered.Count - 1, segment + 2)];
        var span = MathF.Max(0.0001f, c.T - b.T);
        var local = Math.Clamp((clamped - b.T) / span, 0f, 1f);

        position = CatmullRom(ToGodot(a.Position), ToGodot(b.Position), ToGodot(c.Position), ToGodot(d.Position), local);
        lookAt = CatmullRom(ToGodot(a.LookAt), ToGodot(b.LookAt), ToGodot(c.LookAt), ToGodot(d.LookAt), local);
        fov = ClampFov(CatmullRomScalar(a.Fov, b.Fov, c.Fov, d.Fov, local));
        roll = CatmullRomScalar(a.Roll, b.Roll, c.Roll, d.Roll, local);
        return new CameraKeyframeDefinition(
            Mathf.Lerp(b.T, c.T, local),
            ToSim(position),
            ToSim(lookAt),
            fov,
            roll);
    }

    private static float CatmullRomScalar(float p0, float p1, float p2, float p3, float t)
    {
        var t2 = t * t;
        var t3 = t2 * t;
        return 0.5f * (
            2f * p1 +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    private static CameraPose BlendPose(in CameraPose from, in CameraPose to, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new CameraPose(
            from.Position.Lerp(to.Position, t),
            from.LookAt.Lerp(to.LookAt, t),
            Mathf.Lerp(from.Fov, to.Fov, t),
            Mathf.Lerp(from.Roll, to.Roll, t),
            to.IsOrthographic,
            new Vec2(
                Mathf.Lerp(from.OrthoCenter.X, to.OrthoCenter.X, t),
                Mathf.Lerp(from.OrthoCenter.Y, to.OrthoCenter.Y, t)),
            Mathf.Lerp(from.OrthoCellSize, to.OrthoCellSize, t),
            Mathf.LerpAngle(from.OrthoYawDegrees, to.OrthoYawDegrees, t));
    }

    public void BeginStoryShot(CameraShotDefinition shot, MatchSimulation? match, WorldView3D world)
    {
        BeginShot(shot, match, world, fromStory: true, isWitness: false);
    }

    public void PlayTestShot(CameraShotDefinition shot, MatchSimulation? match, WorldView3D world)
    {
        BeginShot(shot, match, world, fromStory: false, isWitness: false);
    }

    private void BeginShot(
        CameraShotDefinition shot,
        MatchSimulation? match,
        WorldView3D world,
        bool fromStory,
        bool isWitness)
    {
        ArgumentNullException.ThrowIfNull(shot);
        if (!_captureHeld)
        {
            world.CapturePlayerCameraState();
            _captureHeld = true;
        }

        _activeShot = shot;
        _activeShotIsStory = fromStory;
        _activeShotIsWitness = isWitness;
        _elapsedSeconds = 0;
        _lostSeconds = 0;
        HeldLastPose = false;
        ShotProgress = 0f;
        LastShakeMagnitude = 0f;
        _smoothedShoulderPose = null;
        _blendDuration = shot.BlendTicks > 0
            ? shot.BlendTicks / (double)_tickRate
            : 0.0;
        _blendElapsed = 0.0;
        _blendFromPose = shot.BlendTicks > 0 && _lastPerspectivePose is { } previous
            ? previous
            : null;

        var perspective = shot.Mode != CameraShotMode.TacticalFocus;
        IsPerspectiveActive = perspective;
        IsOrthoTacticalFocusActive = !perspective;
        world.SetCinematicCameraMode(perspective, !perspective);
        world.SetFogOverride(shot.IgnoreFog);
        world.SetPipInset(false, null);
        SetPovExcludedUnit(null, world);

        if (shot.Mode == CameraShotMode.TacticalFocus && world.HasCapturedPlayerState)
        {
            var captured = world.CapturedPlayerCameraState;
            CurrentOrthoCenter = captured.Center;
            CurrentOrthoCellSize = captured.CellSize;
            CurrentOrthoYawDegrees = captured.YawDegrees + (shot.Yaw ?? 0f);
            world.ApplyOrthoTacticalFocus(CurrentOrthoCenter, CurrentOrthoCellSize, CurrentOrthoYawDegrees);
        }

        _ = match;
    }

    public void EndShot(WorldView3D world)
    {
        var wasWitness = _activeShotIsWitness;
        var wasStory = _activeShotIsStory;
        SetPovExcludedUnit(null, world);
        world.SetFogOverride(false);
        world.SetPipInset(false, null);
        world.SetCinematicCameraMode(perspective: false, orthoTacticalFocus: false);
        if (_captureHeld)
        {
            world.RestorePlayerCameraState();
            _captureHeld = false;
        }

        _activeShot = null;
        _activeShotIsStory = false;
        _activeShotIsWitness = false;
        _elapsedSeconds = 0;
        _blendElapsed = 0;
        _blendDuration = 0;
        _blendFromPose = null;
        _lastPerspectivePose = null;
        _lastValidPose = null;
        _smoothedShoulderPose = null;
        _lostSeconds = 0;
        IsPerspectiveActive = false;
        IsOrthoTacticalFocusActive = false;
        HasValidPose = false;
        LastShakeMagnitude = 0f;
        HeldLastPose = false;
        if (wasWitness)
        {
            WitnessMode = WitnessCameraMode.Off;
            WitnessUnitId = -1;
        }

        _ = wasStory;
    }

    public WitnessCameraMode CycleWitness(int unitId, MatchSimulation? match, WorldView3D world)
    {
        if (WitnessMode == WitnessCameraMode.Off || WitnessUnitId != unitId)
        {
            WitnessMode = WitnessCameraMode.OverShoulder;
            WitnessUnitId = unitId;
            StartWitnessShot(unitId, WitnessMode, match, world);
            return WitnessMode;
        }

        if (WitnessMode == WitnessCameraMode.OverShoulder)
        {
            WitnessMode = WitnessCameraMode.UnitPov;
            StartWitnessShot(unitId, WitnessMode, match, world);
            return WitnessMode;
        }

        ExitWitness(world);
        return WitnessMode;
    }

    public void ExitWitness(WorldView3D world)
    {
        if (WitnessMode == WitnessCameraMode.Off && !_activeShotIsWitness)
        {
            return;
        }

        WitnessMode = WitnessCameraMode.Off;
        WitnessUnitId = -1;
        if (_activeShotIsWitness)
        {
            EndShot(world);
        }
    }

    public void StartWitnessShot(int unitId, WitnessCameraMode mode, MatchSimulation? match, WorldView3D world)
    {
        if (mode == WitnessCameraMode.Off)
        {
            ExitWitness(world);
            return;
        }

        var unitTarget = new StoryCameraTarget(StoryCameraTargetKind.Unit, UnitId: unitId.ToString());
        var shot = mode == WitnessCameraMode.UnitPov
            ? new CameraShotDefinition(
                Id: "__witness_unit_pov",
                Name: "Witness Unit PoV",
                Mode: CameraShotMode.UnitPov,
                Target: unitTarget,
                Distance: 0f,
                EyeHeightRatio: 0.82f,
                ForwardOffset: 0.06f,
                Fov: 70f,
                DurationTicks: 0,
                BlendTicks: 6,
                Ease: CameraEase.EaseInOut,
                Follow: true,
                Shake: false,
                IgnoreFog: false,
                Letterbox: false,
                SuppressHud: false)
            : new CameraShotDefinition(
                Id: "__witness_over_shoulder",
                Name: "Witness Over-Shoulder",
                Mode: CameraShotMode.OverShoulder,
                Target: unitTarget,
                Offset: new Vec3(0.75f, 0.35f, 3.2f),
                Fov: 62f,
                DurationTicks: 0,
                BlendTicks: 8,
                Ease: CameraEase.EaseInOut,
                Follow: true,
                Shake: false);
        BeginShot(shot, match, world, fromStory: false, isWitness: true);
    }

    /// <summary>Syncs StoryDirector active shot changes and advances the director one frame.</summary>
    public void Update(
        MatchSimulation? match,
        StoryObservation? story,
        double delta,
        WorldView3D world)
    {
        delta = double.IsFinite(delta) ? Math.Clamp(delta, 0.0, 1.0) : 0.0;
        _timeSeconds += delta;
        Settings = Settings.Normalize();

        if (match is not null)
        {
            _tickRate = Math.Max(1, match.Catalog.TickRate);
        }

        // React to StoryDirector camera shots.
        if (match is not null && !_activeShotIsWitness)
        {
            var requestedId = story?.ActiveCameraShotId;
            if (string.IsNullOrWhiteSpace(requestedId))
            {
                if (_activeShotIsStory)
                {
                    EndShot(world);
                }
            }
            else if (!string.Equals(requestedId, _activeShot?.Id, StringComparison.Ordinal) ||
                     (!_activeShotIsStory && _activeShot is null))
            {
                if (!string.Equals(requestedId, _completedStoryShotId, StringComparison.Ordinal))
                {
                    var shot = ResolveShotDefinition(match, requestedId);
                    if (shot is not null)
                    {
                        BeginStoryShot(shot, match, world);
                    }
                }
            }
        }

        if (_activeShot is null)
        {
            if (WitnessMode == WitnessCameraMode.Off && _captureHeld)
            {
                EndShot(world);
            }

            return;
        }

        var active = _activeShot!;
        _elapsedSeconds += delta;
        var target = world.TryResolveCameraTarget(match, active, out var targetPoint, out var unitPose, out var hasUnitPose, out var targetUnitId);
        var lookAtOverride = world.TryResolveShotLookAt(match, active, active.LookAt, out var lookAtPoint);

        if (!target || (RequiresUnit(active.Mode) && !hasUnitPose))
        {
            _lostSeconds += delta;
            HeldLastPose = true;
            if (_lastValidPose is { } held)
            {
                ApplyPose(held, world, active);
            }

            if (LostTargetTicks >= LostTargetHoldTicks)
            {
                TriggerFallback(match, world, active, targetPoint, hasUnitPose, unitPose);
            }

            return;
        }

        if (_lostSeconds > 0.0)
        {
            _lostSeconds = 0.0;
            HeldLastPose = false;
        }

        if (active.Mode == CameraShotMode.TacticalFocus)
        {
            var targetCenter = new Vec2(targetPoint.X, targetPoint.Z);
            var captured = world.HasCapturedPlayerState ? world.CapturedPlayerCameraState : null;
            var capturedCenter = captured?.Center ?? world.CurrentRequestedCameraCenter;
            var capturedCellSize = captured?.CellSize ?? world.CurrentRequestedCellSize;
            var capturedYaw = captured?.YawDegrees ?? 45f;
            var rawT = active.DurationTicks > 0
                ? Math.Clamp((float)(_elapsedSeconds * _tickRate / active.DurationTicks), 0f, 1f)
                : Math.Clamp((float)(_elapsedSeconds * _tickRate / 160f), 0f, 1f);
            var eased = Settings.ReduceMotion ? 1f : ApplyEase(active.Ease, rawT);
            ShotProgress = rawT;
            CurrentOrthoCenter = targetCenter;
            CurrentOrthoCellSize = Math.Clamp(
                active.Distance ?? MathF.Max(6f, capturedCellSize * 0.62f),
                4f,
                64f);
            var blendedCenter = new Vec2(
                Mathf.Lerp(capturedCenter.X, targetCenter.X, eased),
                Mathf.Lerp(capturedCenter.Y, targetCenter.Y, eased));
            var blendedCell = Mathf.Lerp(
                capturedCellSize <= 0f ? CurrentOrthoCellSize : capturedCellSize,
                CurrentOrthoCellSize,
                eased);
            var blendedYaw = Mathf.LerpAngle(capturedYaw, capturedYaw + (active.Yaw ?? 0f), eased);
            CurrentOrthoCenter = blendedCenter;
            CurrentOrthoCellSize = blendedCell;
            CurrentOrthoYawDegrees = blendedYaw;
            FocusPoint = targetPoint;
            HasValidPose = true;
            CurrentPose = new CameraPose(
                targetPoint,
                targetPoint,
                ClampFov(active.Fov ?? 55f),
                active.Roll ?? 0f,
                IsOrthographic: true,
                OrthoCenter: blendedCenter,
                OrthoCellSize: blendedCell,
                OrthoYawDegrees: blendedYaw);
            _lastValidPose = CurrentPose;
            world.ApplyOrthoTacticalFocus(blendedCenter, blendedCell, blendedYaw);
            world.SetPipInset(ShowPipInset, CurrentPose);
            UpdateDurationEnd(world, active);
            return;
        }

        var rawProgress = active.DurationTicks > 0
            ? Math.Clamp((float)(_elapsedSeconds * _tickRate / active.DurationTicks), 0f, 1f)
            : Math.Clamp((float)(_elapsedSeconds * _tickRate / 160f), 0f, 1f);
        var reduceMotion = Settings.ReduceMotion;
        if (reduceMotion && active.Mode is CameraShotMode.Orbit or CameraShotMode.Spline or CameraShotMode.Dolly)
        {
            rawProgress = 0f;
        }

        var progress = ApplyEase(active.Ease, rawProgress);
        ShotProgress = rawProgress;
        var pose = EvaluatePose(
            active,
            progress,
            rawProgress,
            targetPoint,
            lookAtOverride,
            lookAtPoint,
            unitPose,
            hasUnitPose,
            match,
            world,
            delta);

        pose = ApplyShake(active, pose, reduceMotion);

        // Terrain / cliff / water clamp (>= 0.25 above surface).
        var minimumHeight = world.CameraMinimumHeightAt(pose.Position.X, pose.Position.Z);
        if (pose.Position.Y < minimumHeight)
        {
            pose = pose with { Position = new Vector3(pose.Position.X, minimumHeight, pose.Position.Z) };
        }

        // Blend between shots when BlendTicks > 0.
        if (_blendFromPose is { } blendFrom && _blendDuration > 0.0 && _blendElapsed < _blendDuration)
        {
            var blendT = ApplyEase(CameraEase.EaseInOut, (float)(_blendElapsed / _blendDuration));
            pose = BlendPose(blendFrom, pose, blendT);
            _blendElapsed += delta;
        }
        else if (_blendFromPose is null && _blendDuration > 0.0 && _blendElapsed <= 0.0)
        {
            // First shot with a cross-blend: fade in from the opening frame of the shot.
            var opening = EvaluatePose(
                active,
                0f,
                0f,
                targetPoint,
                lookAtOverride,
                lookAtPoint,
                unitPose,
                hasUnitPose,
                match,
                world,
                0.0);
            var blendT = ApplyEase(CameraEase.EaseInOut, (float)(_blendElapsed / _blendDuration));
            pose = BlendPose(opening, pose, blendT);
            _blendElapsed += delta;
        }

        CurrentPose = pose;
        CurrentFov = pose.Fov;
        FocusPoint = pose.LookAt;
        HasValidPose = true;
        _lastValidPose = pose;
        _lastPerspectivePose = pose;

        SetPovExcludedUnit(active.Mode == CameraShotMode.UnitPov && targetUnitId >= 0 ? targetUnitId : null, world);
        ApplyPose(pose, world, active);
        UpdateDurationEnd(world, active);
    }

    private static bool RequiresUnit(CameraShotMode mode) =>
        mode is CameraShotMode.OverShoulder or CameraShotMode.UnitPov;

    private void UpdateDurationEnd(WorldView3D world, CameraShotDefinition shot)
    {
        if (!_activeShotIsStory || shot.DurationTicks <= 0)
        {
            return;
        }

        if (_elapsedSeconds * _tickRate >= shot.DurationTicks - 0.001)
        {
            _completedStoryShotId = shot.Id;
            EndShot(world);
        }
    }

    private void TriggerFallback(
        MatchSimulation? match,
        WorldView3D world,
        CameraShotDefinition failedShot,
        Vector3 lastTargetPoint,
        bool hasUnitPose,
        UnitCameraPose unitPose)
    {
        FallbackActivatedCount++;
        _lostSeconds = 0.0;
        if (!string.IsNullOrWhiteSpace(failedShot.FallbackShotId) &&
            match is not null &&
            !string.Equals(failedShot.FallbackShotId, failedShot.Id, StringComparison.Ordinal))
        {
            var fallback = ResolveShotDefinition(match, failedShot.FallbackShotId!);
            if (fallback is not null)
            {
                LastFallbackShotId = fallback.Id;
                BeginShot(fallback, match, world, fromStory: _activeShotIsStory, isWitness: _activeShotIsWitness);
                return;
            }
        }

        // Pull back to a stable establishing angle around the last known focus.
        var focus = _lastValidPose?.LookAt ?? lastTargetPoint;
        var center = new Vec3(0f, 0f, 0.35f);
        if (match is not null)
        {
            center = new Vec3(match.Grid.Width * 0.5f, 0f, match.Grid.Height * 0.5f);
        }

        var centerPoint = new Vector3(center.X, world.TerrainHeightAtPosition(new Vec2(center.X, center.Z)) + 0.6f, center.Z);
        _ = hasUnitPose;
        _ = unitPose;
        if (float.IsFinite(focus.X) && float.IsFinite(focus.Z) &&
            MathF.Abs(focus.X) + MathF.Abs(focus.Z) > 0.01f)
        {
            centerPoint = new Vector3(focus.X, world.TerrainHeightAtPosition(new Vec2(focus.X, focus.Z)) + 0.6f, focus.Z);
        }

        var establishing = new CameraShotDefinition(
            Id: "__fallback_establishing",
            Name: "Fallback Establishing",
            Mode: CameraShotMode.Establishing,
            Target: new StoryCameraTarget(StoryCameraTargetKind.Point, Point: new Vec2(centerPoint.X, centerPoint.Z)),
            Yaw: 36f,
            Pitch: -32f,
            Distance: 15f,
            Fov: 55f,
            DurationTicks: 0,
            BlendTicks: 10,
            Ease: CameraEase.EaseInOut);
        LastFallbackShotId = establishing.Id;
        BeginShot(establishing, match, world, fromStory: _activeShotIsStory, isWitness: false);
    }

    private CameraShotDefinition? ResolveShotDefinition(MatchSimulation match, string shotId)
    {
        if (match.StoryDirector.TryGetCameraShot(shotId, out var registeredShot))
        {
            return registeredShot;
        }

        var directorShot = match.StoryDirector.CurrentCameraShot;
        if (directorShot is not null && string.Equals(directorShot.Id, shotId, StringComparison.Ordinal))
        {
            return directorShot;
        }

        return match.Scenario.CameraShots.FirstOrDefault(shot =>
            string.Equals(shot.Id, shotId, StringComparison.Ordinal));
    }

    private CameraPose ApplyShake(CameraShotDefinition shot, CameraPose pose, bool reduceMotion)
    {
        var amplitude = shot.Shake && !reduceMotion
            ? 0.16f * Math.Clamp(Settings.CameraShakeScale, 0f, 1f)
            : 0f;
        if (amplitude <= 0.0001f)
        {
            LastShakeMagnitude = 0f;
            return pose;
        }

        var t = (float)_timeSeconds;
        var offset = new Vector3(
            MathF.Sin(t * 37.1f) + MathF.Sin(t * 19.3f + 1.2f) * 0.5f,
            MathF.Sin(t * 31.7f + 1.3f) + MathF.Sin(t * 23.9f + 2.1f) * 0.4f,
            MathF.Sin(t * 41.3f + 2.7f) + MathF.Sin(t * 27.1f + 0.4f) * 0.5f) * (amplitude * 0.45f);
        LastShakeMagnitude = offset.Length();
        return pose with { Position = pose.Position + offset };
    }

    private CameraPose EvaluatePose(
        CameraShotDefinition shot,
        float eased,
        float raw,
        Vector3 targetPoint,
        bool lookAtOverride,
        Vector3 lookAtPoint,
        UnitCameraPose unitPose,
        bool hasUnitPose,
        MatchSimulation? match,
        WorldView3D world,
        double delta)
    {
        var baseLookAt = lookAtOverride ? lookAtPoint : targetPoint;
        var lookAt = lookAtOverride ? lookAtPoint : baseLookAt;
        var fov = ClampFov(shot.Fov ?? shot.Mode switch
        {
            CameraShotMode.Establishing => 52f,
            CameraShotMode.Orbit => 55f,
            CameraShotMode.Dolly => 50f,
            CameraShotMode.Spline => 55f,
            CameraShotMode.OverShoulder => 62f,
            CameraShotMode.UnitPov => 70f,
            _ => 55f
        });
        var roll = shot.Roll ?? 0f;

        switch (shot.Mode)
        {
            case CameraShotMode.UnitPov when hasUnitPose:
            {
                var eyeHeight = unitPose.EyeHeight;
                var pos = unitPose.WorldPosition + Vector3.Up * eyeHeight;
                if (!Settings.ReduceMotion)
                {
                    var speed = world.UnitSpeedForPov(unitPose.UnitId);
                    var bob = MathF.Min(0.05f, speed * 0.02f);
                    pos += Vector3.Up * (MathF.Sin(raw * 34f) * bob);
                }

                var forward = unitPose.Forward;
                var finalLook = lookAtOverride
                    ? lookAtPoint
                    : pos + forward * 12f;
                return new CameraPose(pos, finalLook, fov, roll);
            }
            case CameraShotMode.OverShoulder when hasUnitPose:
            {
                var offset = shot.Offset is { } authoredOffset
                    ? new Vector3(authoredOffset.X, authoredOffset.Y, authoredOffset.Z)
                    : new Vector3(0.75f, 0.35f, 3.2f);
                var right = unitPose.Right;
                var forward = unitPose.Forward;
                var bodyHeight = MathF.Max(0.35f, unitPose.EyeHeight);
                var desiredPos = unitPose.WorldPosition
                                  + Vector3.Up * (bodyHeight + offset.Y)
                                  - forward * MathF.Max(0.8f, offset.Z)
                                  + right * offset.X;
                var desiredLook = lookAtOverride
                    ? lookAtPoint
                    : unitPose.WorldPosition + Vector3.Up * (bodyHeight * 0.72f) + forward * 2.4f;
                CameraPose rawPose = new(desiredPos, desiredLook, fov, roll);
                if (_smoothedShoulderPose is { } previous && shot.Follow && delta > 0.0)
                {
                    var alpha = 1f - MathF.Exp(-(float)delta * 7.2f);
                    var smoothed = new CameraPose(
                        previous.Position.Lerp(desiredPos, alpha),
                        previous.LookAt.Lerp(desiredLook, alpha),
                        Mathf.Lerp(previous.Fov, fov, alpha),
                        Mathf.Lerp(previous.Roll, roll, alpha));
                    _smoothedShoulderPose = smoothed;
                    return smoothed;
                }

                _smoothedShoulderPose = rawPose;
                return rawPose;
            }
            case CameraShotMode.Orbit:
            {
                var yaw = (shot.Yaw ?? 35f) + eased * 360f;
                var pitch = shot.Pitch ?? -28f;
                var distance = MathF.Max(2.0f, shot.Distance ?? 10f);
                var pos = OrbitPosition(baseLookAt, yaw, pitch, distance);
                return new CameraPose(pos, baseLookAt, fov, roll);
            }
            case CameraShotMode.Dolly:
            {
                if (shot.Keyframes is { Count: > 0 } dollyKeys)
                {
                    EvaluateKeyframe(dollyKeys, eased, out var kp, out var kl, out var kf, out var kr);
                    return new CameraPose(
                        kp,
                        lookAtOverride ? lookAtPoint : kl,
                        ClampFov(shot.Fov ?? kf),
                        shot.Roll ?? kr);
                }

                var yaw = shot.Yaw ?? 35f;
                var pitch = shot.Pitch ?? -30f;
                var distance = MathF.Max(2.0f, shot.Distance ?? 10f);
                var startPos = OrbitPosition(baseLookAt, yaw, pitch, distance * 1.35f);
                var endPos = OrbitPosition(baseLookAt, yaw, pitch, distance * 0.78f);
                if (shot.Offset is { } offset)
                {
                    var offsetVec = new Vector3(offset.X, offset.Y, offset.Z);
                    endPos = baseLookAt + offsetVec;
                }

                return new CameraPose(startPos.Lerp(endPos, eased), baseLookAt, fov, roll);
            }
            case CameraShotMode.Spline:
            {
                if (shot.Keyframes is { Count: > 0 } splineKeys)
                {
                    EvaluateKeyframe(splineKeys, eased, out var sp, out var sl, out var sf, out var sr);
                    return new CameraPose(
                        sp,
                        lookAtOverride ? lookAtPoint : sl,
                        ClampFov(shot.Fov ?? sf),
                        shot.Roll ?? sr);
                }

                var yaw = shot.Yaw ?? 35f;
                var pitch = shot.Pitch ?? -32f;
                var distance = MathF.Max(2.0f, shot.Distance ?? 11f);
                var startPos = OrbitPosition(baseLookAt, yaw - 25f, pitch, distance);
                var endPos = OrbitPosition(baseLookAt, yaw + 25f, pitch - 4f, distance * 0.85f);
                return new CameraPose(startPos.Lerp(endPos, eased), baseLookAt, fov, roll);
            }
            case CameraShotMode.Fixed:
            {
                if (shot.Keyframes is { Count: > 0 } fixedKeys)
                {
                    EvaluateKeyframe(fixedKeys, 0f, out var fp, out var fl, out var ff, out var fr);
                    return new CameraPose(
                        fp,
                        lookAtOverride ? lookAtPoint : fl,
                        ClampFov(shot.Fov ?? ff),
                        shot.Roll ?? fr);
                }

                if (shot.Offset is { } fixedOffset)
                {
                    var offsetVec = new Vector3(fixedOffset.X, fixedOffset.Y, fixedOffset.Z);
                    return new CameraPose(baseLookAt + offsetVec, baseLookAt, fov, roll);
                }

                var yaw = shot.Yaw ?? 35f;
                var pitch = shot.Pitch ?? -32f;
                var distance = MathF.Max(1.0f, shot.Distance ?? 10f);
                var pos = OrbitPosition(baseLookAt, yaw, pitch, distance);
                return new CameraPose(pos, baseLookAt, fov, roll);
            }
            case CameraShotMode.Establishing:
            default:
            {
                var yaw = shot.Yaw ?? 35f;
                var pitch = shot.Pitch ?? -32f;
                var distance = MathF.Max(3.0f, shot.Distance ?? 14f);
                var push = shot.DurationTicks > 0 ? 0.72f + 0.46f * eased : 1f;
                if (shot.DurationTicks <= 0 && eased > 0f)
                {
                    push = 1.0f + 0.18f * eased;
                }

                var target = baseLookAt + Vector3.Up * 0.35f;
                if (match is not null)
                {
                    var target2d = new Vec2(target.X, target.Z);
                    var ground = world.TerrainHeightAtPosition(target2d);
                    target = new Vector3(target.X, MathF.Max(target.Y, ground + 0.45f), target.Z);
                }

                var pos = OrbitPosition(target, yaw, pitch, distance * push);
                if (shot.DurationTicks > 0)
                {
                    // Gentle pan toward the authored look-at or target point.
                    var panYaw = yaw + 8f * eased;
                    pos = OrbitPosition(target, panYaw, pitch, distance * push);
                }

                return new CameraPose(pos, lookAt, fov, roll);
            }
        }
    }

    private static Vector3 OrbitPosition(Vector3 target, float yawDegrees, float pitchDegrees, float distance)
    {
        var rotation = Basis.FromEuler(new Vector3(
            pitchDegrees * MathF.PI / 180f,
            yawDegrees * MathF.PI / 180f,
            0f));
        var forward = rotation * new Vector3(0f, 0f, -1f);
        return target - forward * distance;
    }

    private void ApplyPose(CameraPose pose, WorldView3D world, CameraShotDefinition shot)
    {
        if (IsPerspectiveActive)
        {
            world.ApplyPerspectivePose(pose);
            world.SetPipInset(ShowPipInset, pose);
        }
        else if (IsOrthoTacticalFocusActive)
        {
            world.ApplyOrthoTacticalFocus(pose.OrthoCenter, pose.OrthoCellSize, pose.OrthoYawDegrees);
        }

        _ = shot;
    }

    private void SetPovExcludedUnit(int? unitId, WorldView3D world)
    {
        var next = unitId ?? -1;
        if (_povExcludedUnitId == next)
        {
            return;
        }

        _povExcludedUnitId = next;
        world.SetPovExcludedUnit(next >= 0 ? next : null);
    }
}
