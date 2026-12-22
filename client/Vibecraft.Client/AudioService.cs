using Godot;
using Vibecraft.Sim.Match;

namespace Vibecraft.Client;

/// <summary>
/// Original CC BY-SA 4.0 audio service for the Vibecraft client. Loads the
/// studio-synthesized stereo orchestral soundtrack and SFX from data/assets/audio/
/// with smooth crossfading and deterministic runtime fallbacks.
/// </summary>
public partial class AudioService : Node
{
    private const int MixRate = 22050;
    private const float MusicVolumeDb = -16.5f;
    private const float AmbientVolumeDb = -25.0f;
    private const float SfxVolumeDb = -4.5f;
    private const float SilenceDb = -52.0f;
    private const double MusicCrossfadeSeconds = 0.85;
    private const double AmbientCrossfadeSeconds = 1.25;
    private const double MoodMusicCrossfadeSeconds = 1.85;
    private const double MoodAmbientCrossfadeSeconds = 2.35;
    public const float DialogueDuckDb = -6.0f;
    public const float QuietMusicAttenuationDb = -3.5f;
    public const float QuietAmbientAttenuationDb = -4.5f;
    private readonly Dictionary<string, AudioStreamWav> _sfx = new(StringComparer.Ordinal);
    private readonly Dictionary<string, AudioStreamWav> _music = new(StringComparer.Ordinal);
    private readonly string? _assetRoot;
    private AudioStreamPlayer? _musicDeckA;
    private AudioStreamPlayer? _musicDeckB;
    private AudioStreamPlayer? _activeMusicPlayer;
    private AudioStreamPlayer? _ambientDeckA;
    private AudioStreamPlayer? _ambientDeckB;
    private AudioStreamPlayer? _activeAmbientPlayer;
    private Tween? _musicTween;
    private Tween? _ambientTween;
    private StoryMusicMood _soundscapeMood = StoryMusicMood.Calm;
    private StoryMusicMood _targetSoundscapeMood = StoryMusicMood.Calm;
    private bool _dialogueDucking;
    private float _quietHushTarget;
    private float _quietHushAmount;
    private string _currentMusicTrackKey = "menu";
    private string _currentAmbientTrackKey = "ambient";
    private int _moodTransitionCount;
    private int _dialogueDuckTransitionCount;

    public AudioService(string? assetRoot = null)
    {
        _assetRoot = assetRoot;
        BuildSfx(assetRoot);
        var musicRoot = string.IsNullOrWhiteSpace(assetRoot)
            ? null
            : Path.Combine(assetRoot, "audio", "music");
        var tracks = new (string Key, string File, bool Battle)[]
        {
            ("menu", "menu_theme", false),
            ("battle", "battle_theme", true),
            ("campaign", "campaign_theme", false),
            ("victory", "victory_theme", false),
            ("ambient", "ambient_hearthline", false),
            ("ambient_ember", "ambient_ember", false),
            ("ambient_margin", "ambient_margin", false)
        };
        foreach (var track in tracks)
        {
            var imported = musicRoot is null
                ? null
                : TryLoadWav(Path.Combine(musicRoot, track.File + ".wav"), loop: true);
            if (imported is not null)
            {
                _music[track.Key] = imported;
                ImportedMusicCount++;
            }
            else
            {
                _music[track.Key] = CreateStream(
                    track.Battle ? SynthBattleLoop(8.0) : SynthMusicLoop(8.0),
                    loop: true);
            }
        }
    }

    public int ImportedSfxCount { get; private set; }

    public int ImportedMusicCount { get; private set; }

    public override void _ExitTree()
    {
        KillTween(ref _musicTween);
        KillTween(ref _ambientTween);

        foreach (var child in GetChildren())
        {
            if (child is AudioStreamPlayer player)
            {
                player.Stop();
                player.Stream = null;
            }
        }

        _musicDeckA = null;
        _musicDeckB = null;
        _activeMusicPlayer = null;
        _ambientDeckA = null;
        _ambientDeckB = null;
        _activeAmbientPlayer = null;
        _sfx.Clear();
        _music.Clear();
    }

    // ------------------------------------------------------------------
    // Dynamic Soundscape Director (Phase 2)
    // ------------------------------------------------------------------

    public StoryMusicMood CurrentSoundscapeMood => _soundscapeMood;

    public StoryMusicMood TargetSoundscapeMood => _targetSoundscapeMood;

    public string CurrentMusicTrackKey => _currentMusicTrackKey;

    public string CurrentAmbientTrackKey => _currentAmbientTrackKey;

    public bool DialogueDuckingActive => _dialogueDucking;

    public float MusicDuckDb => _dialogueDucking ? DialogueDuckDb : 0f;

    public float QuietHushTarget => _quietHushTarget;

    public float QuietHushAmount => _quietHushAmount;

    public int MoodTransitionCount => _moodTransitionCount;

    public int DialogueDuckTransitionCount => _dialogueDuckTransitionCount;

    public float EffectiveMusicVolumeDb =>
        MusicVolumeDb + MusicDuckDb + QuietMusicAttenuationDb * _quietHushAmount;

    public float EffectiveAmbientVolumeDb =>
        AmbientVolumeDb + QuietAmbientAttenuationDb * _quietHushAmount;

    public static (string MusicKey, string AmbientKey, float Hush) SoundscapeTracksFor(StoryMusicMood mood) => mood switch
    {
        StoryMusicMood.Tension => ("campaign", "ambient_ember", 0f),
        StoryMusicMood.Battle => ("battle", "ambient", 0f),
        StoryMusicMood.Cinematic => ("campaign", "ambient", 0f),
        StoryMusicMood.Quiet => ("campaign", "ambient_margin", 1f),
        StoryMusicMood.Victory => ("victory", "ambient", 0f),
        _ => ("campaign", "ambient", 0f)
    };

    /// <summary>Applies a crossfading soundscape mood using the existing seven audio tracks.</summary>
    public void SetSoundscapeMood(StoryMusicMood mood, bool force = false)
    {
        _targetSoundscapeMood = mood;
        if (!force && _soundscapeMood == mood && _currentMusicTrackKey != "menu")
        {
            return;
        }

        _soundscapeMood = mood;
        _moodTransitionCount++;
        ApplySoundscapeTracks(animate: IsInsideTree());
    }

    /// <summary>Ducks the music bus by -6 dB while primary story dialogue is active.</summary>
    public void SetDialogueDucking(bool active)
    {
        if (_dialogueDucking == active)
        {
            return;
        }

        _dialogueDucking = active;
        _dialogueDuckTransitionCount++;
        ApplyMusicDeckVolume(animate: IsInsideTree(), MusicCrossfadeSeconds * 0.5);
    }

    /// <summary>Applies the Quiet zone audio hush/attenuation when the camera focuses an active Quiet zone.</summary>
    public void SetQuietZoneFocus(float intensity)
    {
        var target = float.IsFinite(intensity) ? Math.Clamp(intensity, 0f, 1f) : 0f;
        _quietHushTarget = target;
        _quietHushAmount = target;
        if (target > 0.001f)
        {
            _currentAmbientTrackKey = "ambient_margin";
            if (_ambientDeckA is not null && _ambientDeckB is not null && IsInsideTree())
            {
                var streamKey = _music.TryGetValue("ambient_margin", out var marginStream) ? marginStream : _music["ambient"];
                CrossfadeTo(
                    _ambientDeckA,
                    _ambientDeckB,
                    ref _activeAmbientPlayer,
                    ref _ambientTween,
                    streamKey,
                    EffectiveAmbientVolumeDb,
                    MoodAmbientCrossfadeSeconds * 0.6);
            }
        }
        else
        {
            var (_, ambientKey, _) = SoundscapeTracksFor(_soundscapeMood);
            _currentAmbientTrackKey = ambientKey;
            if (_ambientDeckA is not null && _ambientDeckB is not null && IsInsideTree())
            {
                var streamKey = _music.TryGetValue(ambientKey, out var ambientStream) ? ambientStream : _music["ambient"];
                CrossfadeTo(
                    _ambientDeckA,
                    _ambientDeckB,
                    ref _activeAmbientPlayer,
                    ref _ambientTween,
                    streamKey,
                    EffectiveAmbientVolumeDb,
                    MoodAmbientCrossfadeSeconds * 0.6);
            }
        }

        ApplyMusicDeckVolume(animate: IsInsideTree(), 0.9);
    }

    /// <summary>Consumes a StoryObservation to drive mood, dialogue ducking and Quiet hush.</summary>
    public void ApplyStorySoundscape(StoryObservation? story, bool cameraInQuietZone, bool battleActive = true, bool victory = false)
    {
        if (victory)
        {
            SetSoundscapeMood(StoryMusicMood.Victory);
        }
        else if (story is not null && (story.ActiveSequenceIds.Count > 0 || story.MusicMood != StoryMusicMood.Calm))
        {
            SetSoundscapeMood(story.MusicMood);
        }
        else if (battleActive)
        {
            SetSoundscapeMood(StoryMusicMood.Battle);
        }

        SetDialogueDucking(story?.CurrentDialogue is not null);
        var quiet = cameraInQuietZone ? 1f : story?.MusicMood == StoryMusicMood.Quiet ? 1f : 0f;
        SetQuietZoneFocus(quiet);
    }

    private void ApplySoundscapeTracks(bool animate)
    {
        var (musicKey, ambientKey, hush) = SoundscapeTracksFor(_soundscapeMood);
        _currentMusicTrackKey = musicKey;
        _currentAmbientTrackKey = _quietHushTarget > 0.001f ? "ambient_margin" : ambientKey;
        if (hush > 0.001f && _quietHushTarget < hush)
        {
            _quietHushTarget = Math.Clamp(MathF.Max(_quietHushTarget, _soundscapeMood == StoryMusicMood.Quiet ? hush : 0f), 0f, 1f);
            _quietHushAmount = _quietHushTarget;
        }

        if (_musicDeckA is null || _musicDeckB is null || !IsInsideTree())
        {
            return;
        }

        if (_music.TryGetValue(musicKey, out var musicStream))
        {
            CrossfadeTo(
                _musicDeckA,
                _musicDeckB,
                ref _activeMusicPlayer,
                ref _musicTween,
                musicStream,
                EffectiveMusicVolumeDb,
                animate ? MoodMusicCrossfadeSeconds : 0.0);
        }

        if (_ambientDeckA is not null && _ambientDeckB is not null)
        {
            var ambientStream = _music.TryGetValue(_currentAmbientTrackKey, out var resolvedAmbient)
                ? resolvedAmbient
                : _music["ambient"];
            CrossfadeTo(
                _ambientDeckA,
                _ambientDeckB,
                ref _activeAmbientPlayer,
                ref _ambientTween,
                ambientStream,
                EffectiveAmbientVolumeDb,
                animate ? MoodAmbientCrossfadeSeconds : 0.0);
        }
    }

    private void ApplyMusicDeckVolume(bool animate, double seconds)
    {
        var target = EffectiveMusicVolumeDb;
        if (_activeMusicPlayer is null || !IsInsideTree())
        {
            return;
        }

        if (!animate)
        {
            _activeMusicPlayer.VolumeDb = target;
            return;
        }

        var tween = CreateTween();
        tween.TweenProperty(_activeMusicPlayer, "volume_db", target, Math.Max(0.08, seconds))
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
    }

    public void StartMusic()
    {
        if (_musicDeckA is null)
        {
            _musicDeckA = CreateDeck(MusicVolumeDb);
            _musicDeckB = CreateDeck(SilenceDb);
            AddChild(_musicDeckA);
            AddChild(_musicDeckB);
            _musicDeckA.Stream = _music["menu"];
            _musicDeckA.Play();
            _activeMusicPlayer = _musicDeckA;
        }

        if (_ambientDeckA is null)
        {
            _ambientDeckA = CreateDeck(AmbientVolumeDb);
            _ambientDeckB = CreateDeck(SilenceDb);
            AddChild(_ambientDeckA);
            AddChild(_ambientDeckB);
            _ambientDeckA.Stream = _music["ambient"];
            _ambientDeckA.Play();
            _activeAmbientPlayer = _ambientDeckA;
        }
    }

    public void PlayMusic(string mood)
    {
        if (_musicDeckA is null || _musicDeckB is null || !_music.TryGetValue(mood, out var stream))
        {
            return;
        }

        _currentMusicTrackKey = mood;
        CrossfadeTo(
            _musicDeckA,
            _musicDeckB,
            ref _activeMusicPlayer,
            ref _musicTween,
            stream,
            MusicVolumeDb,
            MusicCrossfadeSeconds);
    }

    public void PlayAmbient(string mood)
    {
        if (_ambientDeckA is null || _ambientDeckB is null)
        {
            return;
        }

        if (!_music.TryGetValue(mood, out var stream))
        {
            stream = _music["ambient"];
        }

        _currentAmbientTrackKey = mood;
        CrossfadeTo(
            _ambientDeckA,
            _ambientDeckB,
            ref _activeAmbientPlayer,
            ref _ambientTween,
            stream,
            AmbientVolumeDb,
            AmbientCrossfadeSeconds);
    }

    private static AudioStreamPlayer CreateDeck(float volumeDb)
    {
        return new AudioStreamPlayer
        {
            VolumeDb = volumeDb,
            Bus = "Master"
        };
    }

    private static void KillTween(ref Tween? tween)
    {
        if (tween is not null && GodotObject.IsInstanceValid(tween))
        {
            tween.Kill();
        }

        tween = null;
    }

    private void CrossfadeTo(
        AudioStreamPlayer deckA,
        AudioStreamPlayer deckB,
        ref AudioStreamPlayer? activeDeck,
        ref Tween? activeTween,
        AudioStreamWav nextStream,
        float targetVolumeDb,
        double fadeSeconds)
    {
        if (activeDeck is not null && activeDeck.Stream == nextStream && activeDeck.Playing)
        {
            return;
        }

        KillTween(ref activeTween);

        var outgoing = activeDeck;
        var incoming = outgoing == deckA ? deckB : deckA;
        activeDeck = incoming;

        if (!IsInsideTree() || outgoing is null || !outgoing.Playing)
        {
            if (outgoing is not null)
            {
                outgoing.Stop();
                outgoing.VolumeDb = SilenceDb;
            }

            incoming.Stream = nextStream;
            incoming.VolumeDb = targetVolumeDb;
            incoming.Play();
            return;
        }

        incoming.Stop();
        incoming.Stream = nextStream;
        incoming.VolumeDb = SilenceDb;
        incoming.Play();

        var tween = CreateTween().SetParallel(true);
        tween.TweenProperty(incoming, "volume_db", targetVolumeDb, fadeSeconds)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.Out);
        tween.TweenProperty(outgoing, "volume_db", SilenceDb, fadeSeconds)
            .SetTrans(Tween.TransitionType.Cubic)
            .SetEase(Tween.EaseType.In);
        tween.Chain().TweenCallback(Callable.From(() =>
        {
            if (GodotObject.IsInstanceValid(outgoing) && outgoing != incoming)
            {
                outgoing.Stop();
                outgoing.VolumeDb = SilenceDb;
            }
        }));
        activeTween = tween;
    }

    public void PlaySfx(string name)
    {
        if (!_sfx.TryGetValue(name, out var stream))
        {
            return;
        }

        var player = new AudioStreamPlayer
        {
            Stream = stream,
            VolumeDb = SfxVolumeDb,
            Bus = "Master"
        };
        AddChild(player);
        player.Finished += player.QueueFree;
        player.Play();
    }

    private void BuildSfx(string? assetRoot)
    {
        var sfxRoot = string.IsNullOrWhiteSpace(assetRoot)
            ? null
            : Path.Combine(assetRoot, "audio", "sfx");
        void Add(string name, AudioStreamWav fallback)
        {
            var imported = sfxRoot is null ? null : TryLoadWav(Path.Combine(sfxRoot, name + ".wav"));
            if (imported is not null)
            {
                _sfx[name] = imported;
                ImportedSfxCount++;
            }
            else
            {
                _sfx[name] = fallback;
            }
        }

        Add("click", CreateStream(Tone(0.055, 1180f, 880f, 0.34f, decay: 5f)));
        Add("select", CreateStream(Tone(0.085, 640f, 1080f, 0.3f, decay: 4f)));
        Add("confirm", CreateStream(Chime(0.18, 520f, 780f, 0.32f)));
        Add("error", CreateStream(Buzz(0.16, 130f, 0.28f)));
        Add("build", CreateStream(Thud(0.26, 150f, 65f, 0.42f)));
        Add("research", CreateStream(Chime(0.28, 880f, 1320f, 0.28f)));
        Add("trained", CreateStream(Chime(0.16, 620f, 930f, 0.26f)));
        Add("standard", CreateStream(Horn(0.62, 196f, 294f, 0.36f)));
        Add("ability", CreateStream(Shimmer(0.42, 420f, 1260f, 0.3f)));
        Add("victory", CreateStream(Arpeggio(0.95, new[] { 392f, 523.25f, 659.25f, 783.99f }, 0.28f)));
        Add("defeat", CreateStream(Arpeggio(0.95, new[] { 392f, 329.63f, 261.63f, 196f }, 0.28f)));
        Add("alert", CreateStream(Tone(0.22, 740f, 560f, 0.34f, decay: 2.2f)));
        Add("ping", CreateStream(Chime(0.24, 1040f, 1560f, 0.30f)));
        Add("camera", CreateStream(Tone(0.12, 420f, 620f, 0.22f, decay: 4f)));
        Add("order_move", CreateStream(Chime(0.10, 480f, 620f, 0.22f)));
        Add("order_attack", CreateStream(Tone(0.12, 560f, 320f, 0.28f, decay: 3.5f)));
        Add("gather", CreateStream(Thud(0.16, 110f, 70f, 0.28f)));
        Add("under_attack", CreateStream(Horn(0.42, 330f, 440f, 0.30f)));
        Add("upgrade", CreateStream(Arpeggio(0.50, new[] { 523.25f, 659.25f, 783.99f }, 0.24f)));
        Add("dialog", CreateStream(Chime(0.14, 740f, 980f, 0.20f)));
        Add("ui_open", CreateStream(Tone(0.10, 420f, 720f, 0.22f, decay: 3f)));
        Add("ui_close", CreateStream(Tone(0.10, 720f, 420f, 0.22f, decay: 3f)));
        Add("morph", CreateStream(Shimmer(0.36, 260f, 720f, 0.26f)));
        Add("warp", CreateStream(Shimmer(0.50, 520f, 1660f, 0.30f)));
        Add("revision", CreateStream(Shimmer(0.55, 980f, 380f, 0.26f)));
        Add("emp", CreateStream(NoiseSweep(0.26, 180f, 62f, 0.34f)));
    }

    private static AudioStreamWav? TryLoadWav(string path, bool loop = false)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var stream = AudioStreamWav.LoadFromFile(path, new Godot.Collections.Dictionary());
            if (stream is null)
            {
                return null;
            }

            if (loop)
            {
                stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                stream.LoopBegin = 0;
                var bytesPerFrame = 2 * (stream.Stereo ? 2 : 1);
                stream.LoopEnd = Math.Max(1, stream.Data.Length / bytesPerFrame);
            }

            return stream;
        }
        catch (Exception exception)
        {
            GD.PushWarning($"Could not load imported audio '{path}': {exception.Message}");
            return null;
        }
    }

    private static float[] Tone(
        double seconds,
        float startHz,
        float endHz,
        float amplitude,
        float decay)
    {
        var count = (int)(seconds * MixRate);
        var samples = new float[count];
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)MixRate;
            var progress = t / seconds;
            var hz = startHz + (endHz - startHz) * (float)progress;
            var envelope = MathF.Min(1f, (float)t / 0.006f) * MathF.Exp(-decay * (float)progress);
            samples[i] = MathF.Sin(MathF.Tau * hz * (float)t) * envelope * amplitude;
        }

        return samples;
    }

    private static float[] Chime(double seconds, float firstHz, float secondHz, float amplitude)
    {
        var count = (int)(seconds * MixRate);
        var samples = new float[count];
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)MixRate;
            var progress = t / seconds;
            var envelope = MathF.Min(1f, (float)t / 0.005f) * MathF.Exp(-3.8f * (float)progress);
            var wave = MathF.Sin(MathF.Tau * firstHz * (float)t) * 0.62f +
                       MathF.Sin(MathF.Tau * secondHz * (float)t) * 0.38f;
            samples[i] = wave * envelope * amplitude;
        }

        return samples;
    }

    private static float[] Buzz(double seconds, float hz, float amplitude)
    {
        var count = (int)(seconds * MixRate);
        var samples = new float[count];
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)MixRate;
            var progress = t / seconds;
            var envelope = MathF.Min(1f, (float)t / 0.004f) * (1f - (float)progress);
            var square = MathF.Sin(MathF.Tau * hz * (float)t) +
                         MathF.Sin(MathF.Tau * hz * 1.5f * (float)t) * 0.4f;
            samples[i] = square * envelope * amplitude * 0.65f;
        }

        return samples;
    }

    private static float[] Thud(double seconds, float startHz, float endHz, float amplitude)
    {
        var count = (int)(seconds * MixRate);
        var samples = new float[count];
        var noise = new Random(7331);
        var filtered = 0f;
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)MixRate;
            var progress = t / seconds;
            var hz = startHz + (endHz - startHz) * (float)progress;
            var envelope = MathF.Min(1f, (float)t / 0.004f) * MathF.Exp(-5f * (float)progress);
            var raw = (float)(noise.NextDouble() * 2.0 - 1.0);
            filtered += (raw - filtered) * 0.08f;
            var wave = MathF.Sin(MathF.Tau * hz * (float)t) * 0.68f + filtered * 0.55f;
            samples[i] = wave * envelope * amplitude;
        }

        return samples;
    }

    private static float[] Horn(double seconds, float startHz, float endHz, float amplitude)
    {
        var count = (int)(seconds * MixRate);
        var samples = new float[count];
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)MixRate;
            var progress = t / seconds;
            var hz = progress < 0.3 ? startHz : endHz;
            var attack = MathF.Min(1f, (float)t / 0.04f);
            var release = MathF.Min(1f, (float)(seconds - t) / 0.18f);
            var envelope = attack * release;
            var wave = MathF.Sin(MathF.Tau * hz * (float)t) * 0.62f +
                       MathF.Sin(MathF.Tau * hz * 2f * (float)t) * 0.24f +
                       MathF.Sin(MathF.Tau * hz * 3f * (float)t) * 0.10f;
            samples[i] = wave * envelope * amplitude;
        }

        return samples;
    }

    private static float[] Shimmer(double seconds, float startHz, float endHz, float amplitude)
    {
        var count = (int)(seconds * MixRate);
        var samples = new float[count];
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)MixRate;
            var progress = t / seconds;
            var hz = startHz + (endHz - startHz) * (float)(progress * progress);
            var wobble = 0.75f + 0.25f * MathF.Sin(MathF.Tau * 9f * (float)t);
            var envelope = MathF.Min(1f, (float)t / 0.02f) * MathF.Exp(-2.8f * (float)progress);
            var wave = MathF.Sin(MathF.Tau * hz * (float)t) +
                       MathF.Sin(MathF.Tau * hz * 1.5f * (float)t) * 0.35f;
            samples[i] = wave * wobble * envelope * amplitude * 0.6f;
        }

        return samples;
    }

    private static float[] NoiseSweep(double seconds, float startHz, float endHz, float amplitude)
    {
        var count = (int)(seconds * MixRate);
        var samples = new float[count];
        var noise = new Random(9173);
        var filtered = 0f;
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)MixRate;
            var progress = t / seconds;
            var hz = startHz + (endHz - startHz) * (float)progress;
            var envelope = MathF.Min(1f, (float)t / 0.008f) * MathF.Exp(-3.2f * (float)progress);
            var raw = (float)(noise.NextDouble() * 2.0 - 1.0);
            filtered += (raw - filtered) * 0.14f;
            var wave = MathF.Sin(MathF.Tau * hz * (float)t) * 0.55f +
                       filtered * 0.38f +
                       MathF.Sin(MathF.Tau * hz * 2f * (float)t) * 0.14f;
            samples[i] = wave * envelope * amplitude;
        }

        return samples;
    }

    private static float[] Arpeggio(double seconds, float[] notes, float amplitude)
    {
        var count = (int)(seconds * MixRate);
        var samples = new float[count];
        var noteLength = seconds / notes.Length;
        for (var n = 0; n < notes.Length; n++)
        {
            var start = (int)(n * noteLength * MixRate);
            var end = Math.Min(count, (int)((n + 1) * noteLength * MixRate + MixRate * 0.18));
            for (var i = start; i < end; i++)
            {
                var t = (i - start) / (double)MixRate;
                var progress = (i - start) / (double)(end - start);
                var envelope = MathF.Min(1f, (float)t / 0.012f) * MathF.Exp(-2.6f * (float)progress);
                samples[i] += (MathF.Sin(MathF.Tau * notes[n] * (float)t) * 0.68f +
                               MathF.Sin(MathF.Tau * notes[n] * 2f * (float)t) * 0.22f) *
                              envelope * amplitude;
            }
        }

        return samples;
    }

    private static float[] SynthMusicLoop(double seconds)
    {
        var count = (int)(seconds * MixRate);
        var samples = new float[count];
        var droneHz = new[] { 110.0, 165.0, 220.0, 275.0, 330.0 };
        var melodyHz = new[] { 440.0, 550.0, 495.0, 660.0, 495.0, 440.0 };
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)MixRate;
            var pad = 0.0;
            for (var d = 0; d < droneHz.Length; d++)
            {
                var swell = 0.55 + 0.45 * Math.Sin(Math.Tau * (d + 1) * 0.125 * t + d);
                pad += Math.Sin(Math.Tau * droneHz[d] * t) * swell * 0.045;
            }

            var noteIndex = (int)(t / 1.25) % melodyHz.Length;
            var local = t % 1.25;
            var melody = Math.Sin(Math.Tau * melodyHz[noteIndex] * t) *
                         Math.Exp(-2.2 * local) * Math.Min(1.0, local / 0.03) * 0.075;
            var ripple = Math.Sin(Math.Tau * 0.5 * t) * 0.012;
            samples[i] = (float)(pad + melody + ripple);
        }

        return samples;
    }

    private static float[] SynthBattleLoop(double seconds)
    {
        var count = (int)(seconds * MixRate);
        var samples = new float[count];
        var pulseHz = new[] { 98.0, 146.83, 196.0, 293.66 };
        for (var i = 0; i < count; i++)
        {
            var t = i / (double)MixRate;
            var value = 0.0;
            for (var d = 0; d < pulseHz.Length; d++)
            {
                var phase = (t * (0.5 + d * 0.125)) % 1.0;
                var envelope = Math.Exp(-4.5 * phase) * 0.5 + 0.5;
                value += Math.Sin(Math.Tau * pulseHz[d] * t) * envelope * 0.04;
            }

            var beat = Math.Exp(-9.0 * (t % 0.625)) * Math.Sin(Math.Tau * 65.0 * t) * 0.11;
            samples[i] = (float)(value + beat);
        }

        return samples;
    }

    private static AudioStreamWav CreateStream(float[] samples, bool loop = false)
    {
        var data = new byte[samples.Length * 2];
        for (var i = 0; i < samples.Length; i++)
        {
            var clamped = Math.Clamp((int)MathF.Round(samples[i] * 32767f), -32768, 32767);
            var value = (short)clamped;
            data[i * 2] = (byte)(value & 0xFF);
            data[i * 2 + 1] = (byte)((value >> 8) & 0xFF);
        }

        var stream = new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = MixRate,
            Stereo = false,
            Data = data
        };
        if (loop)
        {
            stream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            stream.LoopBegin = 0;
            stream.LoopEnd = samples.Length;
        }

        return stream;
    }
}
