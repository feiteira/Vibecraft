using Godot;

namespace Vibecraft.Client.UI;

/// <summary>
/// Small live 3D faction emblem used on the Skirmish Lobby faction cards. Each
/// faction gets a distinct original heraldic construction (porcelain medallion,
/// living bloom, interlocked reliquary rings, or blueprint duality frame), rendered
/// with physical-resolution MSAA and slowly rotated to show its depth.
/// </summary>
public partial class FactionEmblemView : Control
{
    private const float LogoSuperSample = 1.5f;
    private readonly List<(Node3D Node, Vector3 Axis, float Speed)> _spinners = new();

    private SubViewport? _viewport;
    private SubViewportContainer? _container;
    private Viewport? _rootViewport;
    private Node3D? _spinRoot;
    private string _raceId = "earthans";
    private float _spinSpeed = 0.6f;
    private float _time;

    public bool HasEmblem => _spinRoot is not null;

    public Vector2I RenderStagePixelSize => _viewport?.Size ?? Vector2I.Zero;

    public Viewport.Msaa RenderStageMsaa => _viewport?.Msaa3D ?? Viewport.Msaa.Disabled;

    public void Configure(string raceId, Color accent)
    {
        if (_viewport is not null)
        {
            return;
        }

        _raceId = raceId;
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;

        _viewport = new SubViewport
        {
            OwnWorld3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            Size = new Vector2I(164, 76),
            Size2DOverride = new Vector2I(164, 76),
            Size2DOverrideStretch = true,
            Msaa3D = Viewport.Msaa.Msaa4X,
            HandleInputLocally = false
        };
        _container = new SubViewportContainer
        {
            Stretch = false,
            MouseFilter = MouseFilterEnum.Ignore,
            Position = Vector2.Zero
        };
        _container.AddChild(_viewport);
        AddChild(_container);
        Resized += UpdateResolution;
        HookRootViewport();
        BuildStage(accent);
        UpdateResolution();
    }

    public override void _EnterTree()
    {
        base._EnterTree();
        HookRootViewport();
        UpdateResolution();
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree())
        {
            return;
        }

        var dt = (float)delta;
        _time += dt;
        if (_spinRoot is not null)
        {
            _spinRoot.RotateY(dt * _spinSpeed);
            _spinRoot.Position = new Vector3(0f, MathF.Sin(_time * 1.35f) * 0.022f, 0f);
        }

        foreach (var (node, axis, speed) in _spinners)
        {
            if (IsInstanceValid(node))
            {
                node.Rotate(axis, dt * speed);
            }
        }
    }

    public override void _ExitTree()
    {
        if (_rootViewport is not null && IsInstanceValid(_rootViewport))
        {
            _rootViewport.SizeChanged -= UpdateResolution;
        }

        _rootViewport = null;
        _spinners.Clear();
        _spinRoot = null;
        _viewport = null;
        _container = null;
        base._ExitTree();
    }

    private void HookRootViewport()
    {
        if (!IsInsideTree())
        {
            return;
        }

        var viewport = GetViewport();
        if (ReferenceEquals(_rootViewport, viewport))
        {
            return;
        }

        if (_rootViewport is not null && IsInstanceValid(_rootViewport))
        {
            _rootViewport.SizeChanged -= UpdateResolution;
        }

        _rootViewport = viewport;
        if (_rootViewport is not null)
        {
            _rootViewport.SizeChanged += UpdateResolution;
        }
    }

    private void UpdateResolution()
    {
        if (_viewport is null || _container is null)
        {
            return;
        }

        var logical = Size.X >= 1f && Size.Y >= 1f ? Size : new Vector2(164f, 76f);
        var renderScale = RenderStage.RenderPixelScale(this) * LogoSuperSample;
        RenderStage.ApplyResolution(_viewport, _container, logical, renderScale);
    }

    private void BuildStage(Color accent)
    {
        if (_viewport is null)
        {
            return;
        }

        var skyMaterial = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.012f, 0.020f, 0.034f),
            SkyHorizonColor = new Color(0.026f + accent.R * 0.10f, 0.036f + accent.G * 0.10f, 0.052f + accent.B * 0.10f),
            SkyCurve = 0.14f,
            SkyEnergyMultiplier = 0.85f,
            GroundBottomColor = new Color(0.006f, 0.010f, 0.016f),
            GroundHorizonColor = new Color(0.018f + accent.R * 0.055f, 0.024f + accent.G * 0.055f, 0.034f + accent.B * 0.055f),
            GroundCurve = 0.12f,
            GroundEnergyMultiplier = 0.65f,
            SunAngleMax = 12f,
            SunCurve = 0.12f
        };
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = skyMaterial },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = accent.Lerp(Colors.White, 0.45f).Darkened(0.32f),
            AmbientLightEnergy = 0.62f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapExposure = 1.05f,
            GlowEnabled = true,
            GlowIntensity = 0.24f,
            GlowBloom = 0.10f,
            GlowHdrThreshold = 1.0f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive
        };
        _viewport.AddChild(new WorldEnvironment { Environment = environment });

        var keyLight = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-28f, -34f, 0f),
            LightColor = new Color(1.0f, 0.94f, 0.84f),
            LightEnergy = 1.85f
        };
        _viewport.AddChild(keyLight);
        var fillLight = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(18f, 138f, 0f),
            LightColor = accent.Lerp(new Color(0.68f, 0.82f, 1.0f), 0.45f).Lightened(0.12f),
            LightEnergy = 0.85f
        };
        _viewport.AddChild(fillLight);
        var rimLight = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-12f, 176f, 0f),
            LightColor = accent.Lightened(0.35f),
            LightEnergy = 1.1f
        };
        _viewport.AddChild(rimLight);

        var camera = new Camera3D
        {
            Projection = Camera3D.ProjectionType.Perspective,
            Fov = 26f,
            Current = true,
            Near = 0.1f,
            Far = 20f
        };
        _viewport.AddChild(camera);
        camera.LookAtFromPosition(new Vector3(0f, 0.05f, 3.35f), Vector3.Zero, Vector3.Up);

        _spinRoot = new Node3D
        {
            RotationDegrees = new Vector3(7f, InitialYaw(_raceId), 2f)
        };
        _viewport.AddChild(_spinRoot);

        switch (_raceId)
        {
            case "choir":
                BuildChoirEmblem(_spinRoot);
                _spinSpeed = 0.52f;
                break;
            case "rorgh":
                BuildRorghEmblem(_spinRoot);
                _spinSpeed = 0.44f;
                break;
            case "unwritten":
                BuildUnwrittenEmblem(_spinRoot);
                _spinSpeed = 0.68f;
                break;
            default:
                BuildEarthansEmblem(_spinRoot);
                _spinSpeed = 0.56f;
                break;
        }
    }

    private static float InitialYaw(string raceId) => raceId switch
    {
        "choir" => 22f,
        "rorgh" => -16f,
        "unwritten" => 34f,
        _ => -24f
    };

    private void BuildEarthansEmblem(Node3D root)
    {
        var porcelain = MakeMaterial(new Color("F2E8D6"), 0.12f, 0.24f);
        var vermilion = MakeMaterial(new Color("B33A2B"), 0.32f, 0.30f);
        var gold = MakeMaterial(new Color("E7B85C"), 0.88f, 0.22f);
        var jade = MakeMaterial(new Color("5E9C6E"), 0.25f, 0.28f, new Color("79D69B"), 0.35f);
        var jadeGlow = MakeMaterial(new Color("B8F2C4"), 0.10f, 0.20f, new Color("8EFFB0"), 1.25f);

        // Wide vermilion standard ribbons flanking the medallion.
        AddBox(root, new Vector3(0.86f, 0.11f, 0.035f), vermilion, new Vector3(-0.91f, 0.04f, -0.06f), new Vector3(0f, 0f, 9f));
        AddBox(root, new Vector3(0.86f, 0.11f, 0.035f), vermilion, new Vector3(0.91f, 0.04f, -0.06f), new Vector3(0f, 0f, -9f));
        AddBox(root, new Vector3(0.56f, 0.035f, 0.04f), gold, new Vector3(-0.86f, 0.09f, -0.03f), new Vector3(0f, 0f, 9f));
        AddBox(root, new Vector3(0.56f, 0.035f, 0.04f), gold, new Vector3(0.86f, 0.09f, -0.03f), new Vector3(0f, 0f, -9f));
        AddSphere(root, 0.052f, gold, new Vector3(-1.36f, 0.15f, -0.03f));
        AddSphere(root, 0.052f, gold, new Vector3(1.36f, 0.15f, -0.03f));

        // Porcelain medallion, vermilion lacquer rim and gold frame.
        AddCylinder(root, 0.53f, 0.55f, 0.075f, vermilion, Vector3.Zero, new Vector3(90f, 0f, 0f), 48);
        AddCylinder(root, 0.455f, 0.455f, 0.095f, porcelain, new Vector3(0f, 0f, 0.025f), new Vector3(90f, 0f, 0f), 48);
        AddTorus(root, 0.55f, 0.61f, gold, Vector3.Zero, new Vector3(90f, 0f, 0f), 64, 16);
        AddTorus(root, 0.36f, 0.40f, jade, new Vector3(0f, 0f, 0.075f), new Vector3(90f, 0f, 0f), 48, 14);
        AddTorus(root, 0.16f, 0.205f, gold, new Vector3(0f, 0f, 0.12f), new Vector3(90f, 0f, 0f), 36, 12);
        AddSphere(root, 0.135f, jade, new Vector3(0f, 0f, 0.125f), new Vector3(1f, 1f, 0.62f));

        for (var i = 0; i < 8; i++)
        {
            var angle = i * MathF.Tau / 8f;
            var x = MathF.Cos(angle);
            var y = MathF.Sin(angle);
            AddSphere(root, 0.036f, gold, new Vector3(x * 0.47f, y * 0.47f, 0.095f));
            AddBox(root, new Vector3(0.052f, 0.095f, 0.032f), jade, new Vector3(x * 0.285f, y * 0.285f, 0.075f),
                new Vector3(0f, 0f, angle * 180f / MathF.PI - 90f));
        }

        var orbit = new Node3D { RotationDegrees = new Vector3(20f, 0f, 11f) };
        root.AddChild(orbit);
        AddTorus(orbit, 0.64f, 0.678f, gold, Vector3.Zero, Vector3.Zero, 64, 14);
        AddSphere(orbit, 0.045f, jadeGlow, new Vector3(0.66f, 0f, 0f));
        AddSphere(orbit, 0.038f, jadeGlow, new Vector3(-0.66f, 0f, 0f));
        _spinners.Add((orbit, Vector3.Up, 0.42f));
    }

    private void BuildChoirEmblem(Node3D root)
    {
        var bark = MakeMaterial(new Color("173D31"), 0.08f, 0.54f);
        var jade = MakeMaterial(new Color("3F8A5C"), 0.18f, 0.32f);
        var leaf = MakeMaterial(new Color("76C98A"), 0.12f, 0.30f, new Color("3B8F57"), 0.28f);
        var gold = MakeMaterial(new Color("DDB25C"), 0.72f, 0.26f);
        var seed = MakeMaterial(new Color("FFD36B"), 0.18f, 0.22f, new Color("FF9A3C"), 1.35f);
        var amberGlow = MakeMaterial(new Color("FFF0B0"), 0.05f, 0.18f, new Color("FFB54A"), 1.65f);
        var tealGlow = MakeMaterial(new Color("B8F8D8"), 0.05f, 0.20f, new Color("7FE0A5"), 1.25f);

        // Wide outer leaves framing the bloom.
        AddSphere(root, 0.17f, jade, new Vector3(-0.92f, 0.02f, -0.05f), new Vector3(1.95f, 0.55f, 0.28f), new Vector3(0f, 0f, 18f));
        AddSphere(root, 0.17f, jade, new Vector3(0.92f, 0.02f, -0.05f), new Vector3(1.95f, 0.55f, 0.28f), new Vector3(0f, 0f, -18f));
        AddSphere(root, 0.12f, leaf, new Vector3(-1.08f, 0.04f, 0.02f), new Vector3(1.65f, 0.46f, 0.22f), new Vector3(0f, 0f, 22f));
        AddSphere(root, 0.12f, leaf, new Vector3(1.08f, 0.04f, 0.02f), new Vector3(1.65f, 0.46f, 0.22f), new Vector3(0f, 0f, -22f));

        // Layered organic rosette.
        var rosette = new Node3D();
        root.AddChild(rosette);
        for (var i = 0; i < 8; i++)
        {
            var angle = i * MathF.Tau / 8f + MathF.PI / 8f;
            var x = MathF.Cos(angle);
            var y = MathF.Sin(angle);
            AddSphere(rosette, 0.17f, (i & 1) == 0 ? jade : leaf,
                new Vector3(x * 0.30f, y * 0.30f, -0.045f),
                new Vector3(1.35f, 0.50f, 0.28f),
                new Vector3(0f, 0f, angle * 180f / MathF.PI));
        }

        for (var i = 0; i < 8; i++)
        {
            var angle = i * MathF.Tau / 8f;
            var x = MathF.Cos(angle);
            var y = MathF.Sin(angle);
            AddSphere(root, 0.18f, (i & 1) == 0 ? leaf : jade,
                new Vector3(x * 0.32f, y * 0.32f, 0.012f),
                new Vector3(1.48f, 0.55f, 0.34f),
                new Vector3(0f, 0f, angle * 180f / MathF.PI));
        }

        AddTorus(root, 0.56f, 0.595f, bark, Vector3.Zero, new Vector3(90f, 0f, 0f), 48, 14);
        AddTorus(root, 0.225f, 0.262f, gold, new Vector3(0f, 0f, 0.035f), new Vector3(90f, 0f, 0f), 40, 12);
        AddSphere(root, 0.21f, seed, new Vector3(0f, 0f, 0.045f), new Vector3(1f, 1.08f, 0.90f));
        AddSphere(root, 0.075f, amberGlow, new Vector3(0f, 0.02f, 0.185f));

        for (var i = 0; i < 6; i++)
        {
            var angle = i * MathF.Tau / 6f + 0.25f;
            AddSphere(root, 0.036f, (i & 1) == 0 ? amberGlow : tealGlow,
                new Vector3(MathF.Cos(angle) * 0.585f, MathF.Sin(angle) * 0.585f, 0.06f));
        }

        var orbit = new Node3D { RotationDegrees = new Vector3(23f, 0f, 13f) };
        root.AddChild(orbit);
        AddTorus(orbit, 0.67f, 0.706f, jade, Vector3.Zero, Vector3.Zero, 56, 12);
        AddSphere(orbit, 0.05f, amberGlow, new Vector3(0.69f, 0f, 0f));
        AddSphere(orbit, 0.042f, tealGlow, new Vector3(-0.69f, 0f, 0f));
        _spinners.Add((orbit, Vector3.Up, -0.38f));
    }

    private void BuildRorghEmblem(Node3D root)
    {
        var gold = MakeMaterial(new Color("D9A441"), 0.90f, 0.20f);
        var paleGold = MakeMaterial(new Color("FFE29A"), 0.66f, 0.24f, new Color("FFE29A"), 0.24f);
        var ivory = MakeMaterial(new Color("EFE2C6"), 0.14f, 0.30f);
        var burgundy = MakeMaterial(new Color("5A2431"), 0.30f, 0.42f);
        var amber = MakeMaterial(new Color("FFF0B0"), 0.05f, 0.18f, new Color("FFAE45"), 1.65f);

        // Wide gold radiance rods and censer pendants.
        AddBox(root, new Vector3(0.58f, 0.045f, 0.045f), gold, new Vector3(-0.99f, 0.02f, -0.08f), new Vector3(0f, 0f, 6f));
        AddBox(root, new Vector3(0.58f, 0.045f, 0.045f), gold, new Vector3(0.99f, 0.02f, -0.08f), new Vector3(0f, 0f, -6f));
        AddSphere(root, 0.06f, amber, new Vector3(-1.31f, 0.08f, -0.08f));
        AddSphere(root, 0.06f, amber, new Vector3(1.31f, 0.08f, -0.08f));
        AddTorus(root, 0.065f, 0.085f, paleGold, new Vector3(-1.31f, 0.08f, -0.08f), new Vector3(90f, 0f, 0f), 28, 10);
        AddTorus(root, 0.065f, 0.085f, paleGold, new Vector3(1.31f, 0.08f, -0.08f), new Vector3(90f, 0f, 0f), 28, 10);

        // Interlocked reliquary rings.
        var ringLeft = new Node3D { Position = new Vector3(-0.22f, 0f, 0f), RotationDegrees = new Vector3(90f, 36f, 12f) };
        root.AddChild(ringLeft);
        AddTorus(ringLeft, 0.29f, 0.365f, gold, Vector3.Zero, Vector3.Zero, 64, 18);

        var ringRight = new Node3D { Position = new Vector3(0.22f, 0f, 0f), RotationDegrees = new Vector3(90f, -36f, -12f) };
        root.AddChild(ringRight);
        AddTorus(ringRight, 0.29f, 0.365f, paleGold, Vector3.Zero, Vector3.Zero, 64, 18);

        // Central censer core and top finial.
        AddSphere(root, 0.155f, amber, new Vector3(0f, 0f, 0.11f));
        AddTorus(root, 0.18f, 0.215f, paleGold, new Vector3(0f, 0f, 0.10f), new Vector3(90f, 0f, 0f), 40, 12);
        AddCylinder(root, 0.0f, 0.065f, 0.16f, gold, new Vector3(0f, 0.61f, 0f), Vector3.Zero, 16);
        AddSphere(root, 0.065f, amber, new Vector3(0f, 0.70f, 0f));
        AddCylinder(root, 0.0f, 0.05f, 0.14f, gold, new Vector3(0f, -0.60f, 0f), new Vector3(180f, 0f, 0f), 16);

        for (var i = 0; i < 4; i++)
        {
            var angle = i * MathF.Tau / 4f + MathF.PI / 4f;
            AddSphere(root, 0.038f, gold, new Vector3(MathF.Cos(angle) * 0.58f, MathF.Sin(angle) * 0.58f, -0.02f),
                new Vector3(1.5f, 1f, 1f),
                new Vector3(0f, 0f, angle * 180f / MathF.PI));
        }

        var orbit = new Node3D { RotationDegrees = new Vector3(18f, 0f, 11f) };
        root.AddChild(orbit);
        AddTorus(orbit, 0.70f, 0.738f, gold, Vector3.Zero, Vector3.Zero, 64, 14);
        AddSphere(orbit, 0.043f, amber, new Vector3(0.72f, 0f, 0f));
        AddSphere(orbit, 0.038f, amber, new Vector3(-0.72f, 0f, 0f));
        _spinners.Add((orbit, Vector3.Up, 0.34f));
    }

    private void BuildUnwrittenEmblem(Node3D root)
    {
        var cyan = MakeMaterial(new Color("5AD2E6"), 0.72f, 0.26f);
        var steel = MakeMaterial(new Color("274856"), 0.66f, 0.36f);
        var redline = MakeMaterial(new Color("FF6666"), 0.20f, 0.30f, new Color("FF4444"), 0.85f);
        var crystal = MakeMaterial(new Color("C8F8FF"), 0.12f, 0.16f, new Color("5AD2E6"), 1.15f);
        var whiteGlow = MakeMaterial(new Color("FFFFFF"), 0.05f, 0.15f, new Color("BFF7FF"), 1.5f);

        // Blueprint measurement lines extending to both sides.
        AddBox(root, new Vector3(0.60f, 0.026f, 0.026f), cyan, new Vector3(-1.04f, 0.01f, -0.10f), Vector3.Zero);
        AddBox(root, new Vector3(0.60f, 0.026f, 0.026f), cyan, new Vector3(1.04f, 0.01f, -0.10f), Vector3.Zero);
        AddBox(root, new Vector3(0.026f, 0.17f, 0.026f), redline, new Vector3(-1.35f, 0.01f, -0.10f), Vector3.Zero);
        AddBox(root, new Vector3(0.026f, 0.17f, 0.026f), redline, new Vector3(1.35f, 0.01f, -0.10f), Vector3.Zero);
        AddBox(root, new Vector3(0.026f, 0.09f, 0.026f), steel, new Vector3(-0.74f, 0.01f, -0.10f), Vector3.Zero);
        AddBox(root, new Vector3(0.026f, 0.09f, 0.026f), steel, new Vector3(0.74f, 0.01f, -0.10f), Vector3.Zero);

        // Duality: cyan Actual frame and redline Echo frame rotating against each other.

        AddCubeFrame(root, 0.43f, 0.036f, cyan, Vector3.Zero, new Vector3(0f, 0f, 0f));
        var echo = new Node3D { RotationDegrees = new Vector3(15f, 22f, 8f) };
        root.AddChild(echo);
        AddCubeFrame(echo, 0.52f, 0.025f, redline, Vector3.Zero, Vector3.Zero);
        _spinners.Add((echo, Vector3.Up, -0.52f));

        // Central crystalline octahedron.
        var diamond = new Node3D { RotationDegrees = new Vector3(0f, 45f, 0f) };
        root.AddChild(diamond);
        AddCylinder(diamond, 0.0f, 0.27f, 0.34f, crystal, new Vector3(0f, 0.17f, 0f), Vector3.Zero, 4);
        AddCylinder(diamond, 0.27f, 0.0f, 0.34f, crystal, new Vector3(0f, -0.17f, 0f), Vector3.Zero, 4);
        AddSphere(diamond, 0.075f, whiteGlow, Vector3.Zero, new Vector3(1f, 1.25f, 1f));

        var orbit = new Node3D { RotationDegrees = new Vector3(24f, 0f, 16f) };
        root.AddChild(orbit);
        AddTorus(orbit, 0.63f, 0.666f, cyan, Vector3.Zero, Vector3.Zero, 56, 12);
        AddSphere(orbit, 0.040f, whiteGlow, new Vector3(0.65f, 0f, 0f));
        AddSphere(orbit, 0.036f, redline, new Vector3(-0.65f, 0f, 0f));
        _spinners.Add((orbit, Vector3.Up, 0.48f));
    }

    private void AddCubeFrame(Node3D parent, float half, float thickness, Material material, Vector3 position, Vector3 rotationDegrees)
    {
        var frame = new Node3D { Position = position, RotationDegrees = rotationDegrees };
        parent.AddChild(frame);
        var length = half * 2f + thickness;
        for (var i = 0; i < 4; i++)
        {
            var sy = i < 2 ? -1f : 1f;
            var sz = i % 2 == 0 ? -1f : 1f;
            AddBox(frame, new Vector3(length, thickness, thickness), material, new Vector3(0f, sy * half, sz * half), Vector3.Zero);
            AddBox(frame, new Vector3(thickness, length, thickness), material, new Vector3(sy * half, 0f, sz * half), Vector3.Zero);
            AddBox(frame, new Vector3(thickness, thickness, length), material, new Vector3(sy * half, sz * half, 0f), Vector3.Zero);
        }
    }

    private static StandardMaterial3D MakeMaterial(Color color, float metallic, float roughness, Color? emission = null, float emissionEnergy = 0f)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            Metallic = metallic,
            Roughness = roughness
        };
        if (emission is Color emissionColor && emissionEnergy > 0f)
        {
            material.EmissionEnabled = true;
            material.Emission = emissionColor;
            material.EmissionEnergyMultiplier = emissionEnergy;
        }

        return material;
    }

    private static void AddMesh(
        Node3D parent,
        Mesh mesh,
        Material material,
        Vector3 position,
        Vector3 rotationDegrees,
        Vector3? scale = null)
    {
        var instance = new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = material,
            Position = position,
            RotationDegrees = rotationDegrees,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        if (scale is Vector3 scaleValue)
        {
            instance.Scale = scaleValue;
        }

        parent.AddChild(instance);
    }

    private static void AddSphere(
        Node3D parent,
        float radius,
        Material material,
        Vector3 position,
        Vector3? scale = null,
        Vector3? rotationDegrees = null)
    {
        AddMesh(parent, new SphereMesh
        {
            Radius = radius,
            Height = radius * 2f,
            RadialSegments = 28,
            Rings = 14
        }, material, position, rotationDegrees ?? Vector3.Zero, scale);
    }

    private static void AddTorus(
        Node3D parent,
        float innerRadius,
        float outerRadius,
        Material material,
        Vector3 position,
        Vector3 rotationDegrees,
        int rings = 48,
        int ringSegments = 16)
    {
        AddMesh(parent, new TorusMesh
        {
            InnerRadius = innerRadius,
            OuterRadius = outerRadius,
            Rings = rings,
            RingSegments = ringSegments
        }, material, position, rotationDegrees);
    }

    private static void AddCylinder(
        Node3D parent,
        float topRadius,
        float bottomRadius,
        float height,
        Material material,
        Vector3 position,
        Vector3 rotationDegrees,
        int radialSegments = 32)
    {
        AddMesh(parent, new CylinderMesh
        {
            TopRadius = topRadius,
            BottomRadius = bottomRadius,
            Height = height,
            RadialSegments = radialSegments
        }, material, position, rotationDegrees);
    }

    private static void AddBox(
        Node3D parent,
        Vector3 size,
        Material material,
        Vector3 position,
        Vector3 rotationDegrees)
    {
        AddMesh(parent, new BoxMesh { Size = size }, material, position, rotationDegrees);
    }
}
