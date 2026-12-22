using Godot;

namespace Vibecraft.Client.UI;

/// <summary>
/// Live 3D faction crest used on the Skirmish Lobby faction cards. Each crest is
/// built as a layered enamel-and-metal heraldic emblem in a shared display stage:
/// a porcelain pagoda seal, a living Heartroot bloom, interlocked reliquary rings,
/// and a blueprinted Actual/Echo star sigil. Geometry is authored front-on for
/// instant readability, with real depth, directional lighting, MSAA, subtle sway
/// and orbiting inlays to keep the emblems alive.
/// </summary>
public partial class FactionEmblemView : Control
{
    private const float LogoSuperSample = 1.5f;
    private const string BackdropShaderCode = """
        shader_type spatial;
        render_mode unshaded, cull_disabled;

        uniform vec4 accent : source_color = vec4(1.0, 1.0, 1.0, 1.0);
        uniform float style = 0.0;

        float hash21(vec2 p) {
            p = fract(p * vec2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return fract(p.x * p.y);
        }

        void fragment() {
            vec2 uv = UV;
            vec2 p = vec2((uv.x - 0.5) * 4.316, (uv.y - 0.5) * 2.0);
            float d = length(p);

            // Shared deep-plum stage and soft accent halo.
            float halo = exp(-d * d * 2.4);
            float core = exp(-d * d * 6.5);
            vec3 base = vec3(0.017, 0.024, 0.038);
            vec3 col = base + accent.rgb * (halo * 0.16 + core * 0.08);
            float vignette = smoothstep(1.85, 0.55, d);
            col *= mix(0.70, 1.0, vignette);

            if (style < 0.5) {
                // Earthans: concentric seal aura.
                float ring_a = smoothstep(0.012, 0.0, abs(d - 0.78)) * 0.22;
                float ring_b = smoothstep(0.007, 0.0, abs(d - 0.86)) * 0.12;
                col += accent.rgb * (ring_a + ring_b);
            } else if (style < 1.5) {
                // Choir: drifting forest spores.
                vec2 gp = uv * vec2(28.0, 13.0);
                vec2 id = floor(gp);
                vec2 f = fract(gp) - 0.5;
                float h = hash21(id);
                vec2 offset = vec2(h - 0.5, fract(h * 7.31) - 0.5) * 0.52;
                float spore = smoothstep(0.085, 0.01, length(f + offset));
                col += mix(accent.rgb, vec3(0.80, 1.0, 0.78), 0.35) * spore * step(0.72, h) * (0.20 + h * 0.32);
            } else if (style < 2.5) {
                // Rorgh: reliquary radiance and a fine procession ring.
                float ang = atan(p.y, p.x + 0.0001);
                float rays = pow(abs(cos(ang * 8.0)), 18.0) * smoothstep(0.28, 0.58, d) * smoothstep(1.25, 0.58, d);
                float arc = smoothstep(0.009, 0.0, abs(d - 0.80)) * 0.28;
                float arc2 = smoothstep(0.006, 0.0, abs(d - 0.87)) * 0.14;
                col += accent.rgb * (rays * 0.22 + arc + arc2);
            } else {
                // Unwritten: drafting grid and compass circle.
                float gx = smoothstep(0.020, 0.0, abs(fract(uv.x * 11.0) - 0.5));
                float gy = smoothstep(0.020, 0.0, abs(fract(uv.y * 5.5) - 0.5));
                float grid = max(gx, gy);
                float circle_a = smoothstep(0.011, 0.0, abs(d - 0.79)) * 0.33;
                float circle_b = smoothstep(0.006, 0.0, abs(d - 0.84)) * 0.16;
                col += accent.rgb * (grid * 0.13 + circle_a + circle_b) * mix(0.35, 1.0, halo);
            }

            ALBEDO = col;
        }
        """;

    private readonly List<(Node3D Node, Vector3 Axis, float Speed)> _spinners = new();

    private SubViewport? _viewport;
    private SubViewportContainer? _container;
    private Viewport? _rootViewport;
    private Node3D? _spinRoot;
    private string _raceId = "earthans";
    private Vector3 _baseRotation;
    private float _phase;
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
            // Front-facing crest with a slow presentation sway rather than a full
            // turntable spin, so the heraldic silhouette never collapses edge-on.
            var yaw = MathF.Sin(_time * 0.58f + _phase) * 6.5f;
            var pitch = MathF.Sin(_time * 0.43f + _phase * 0.7f) * 1.8f;
            var roll = MathF.Sin(_time * 0.37f + _phase * 1.3f) * 0.9f;
            _spinRoot.RotationDegrees = _baseRotation + new Vector3(pitch, yaw, roll);
            _spinRoot.Position = new Vector3(0f, MathF.Sin(_time * 1.15f + _phase) * 0.010f, 0f);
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
            SkyHorizonColor = new Color(0.026f + accent.R * 0.11f, 0.036f + accent.G * 0.11f, 0.052f + accent.B * 0.11f),
            SkyCurve = 0.14f,
            SkyEnergyMultiplier = 0.80f,
            GroundBottomColor = new Color(0.006f, 0.010f, 0.016f),
            GroundHorizonColor = new Color(0.018f + accent.R * 0.055f, 0.024f + accent.G * 0.055f, 0.034f + accent.B * 0.055f),
            GroundCurve = 0.12f,
            GroundEnergyMultiplier = 0.60f,
            SunAngleMax = 12f,
            SunCurve = 0.12f
        };
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = skyMaterial },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = accent.Lerp(Colors.White, 0.42f).Darkened(0.36f),
            AmbientLightEnergy = 0.56f,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapExposure = 1.02f,
            GlowEnabled = true,
            GlowIntensity = 0.20f,
            GlowBloom = 0.08f,
            GlowHdrThreshold = 1.0f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive
        };
        _viewport.AddChild(new WorldEnvironment { Environment = environment });

        var keyLight = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-27f, -34f, 0f),
            LightColor = new Color(1.0f, 0.94f, 0.84f),
            LightEnergy = 1.55f
        };
        _viewport.AddChild(keyLight);
        var fillLight = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(17f, 138f, 0f),
            LightColor = accent.Lerp(new Color(0.68f, 0.82f, 1.0f), 0.48f).Lightened(0.12f),
            LightEnergy = 0.72f
        };
        _viewport.AddChild(fillLight);
        var rimLight = new DirectionalLight3D
        {
            RotationDegrees = new Vector3(-12f, 176f, 0f),
            LightColor = accent.Lightened(0.35f),
            LightEnergy = 0.95f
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

        BuildBackdrop(accent);

        _baseRotation = _raceId switch
        {
            "choir" => new Vector3(0.6f, 4.5f, 0.4f),
            "rorgh" => new Vector3(-0.4f, -4.0f, -0.3f),
            "unwritten" => new Vector3(0.4f, 3.5f, 0.3f),
            _ => new Vector3(-0.5f, -4.5f, -0.4f)
        };
        _phase = _raceId switch
        {
            "choir" => 1.7f,
            "rorgh" => 3.1f,
            "unwritten" => 4.4f,
            _ => 0.3f
        };
        _spinRoot = new Node3D { RotationDegrees = _baseRotation };
        _viewport.AddChild(_spinRoot);

        switch (_raceId)
        {
            case "choir":
                BuildChoirEmblem(_spinRoot);
                break;
            case "rorgh":
                BuildRorghEmblem(_spinRoot);
                break;
            case "unwritten":
                BuildUnwrittenEmblem(_spinRoot);
                break;
            default:
                BuildEarthansEmblem(_spinRoot);
                break;
        }
    }

    private void BuildBackdrop(Color accent)
    {
        if (_viewport is null)
        {
            return;
        }

        var style = _raceId switch
        {
            "choir" => 1f,
            "rorgh" => 2f,
            "unwritten" => 3f,
            _ => 0f
        };
        var material = new ShaderMaterial
        {
            Shader = new Shader { Code = BackdropShaderCode }
        };
        material.SetShaderParameter("accent", new Color(accent.R, accent.G, accent.B, 1f));
        material.SetShaderParameter("style", style);
        var quad = new MeshInstance3D
        {
            Name = "CrestBackdrop",
            Mesh = new QuadMesh { Size = new Vector2(4.10f, 1.90f) },
            MaterialOverride = material,
            Position = new Vector3(0f, 0f, -0.62f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _viewport.AddChild(quad);
    }

    // ---------------------------------------------------------------------
    // Earthans — "Porcelain Edict Seal": ceremonial seal with a golden pagoda
    // relief on celadon jade, winged by vermilion swallowtail standards.
    // ---------------------------------------------------------------------
    private void BuildEarthansEmblem(Node3D root)
    {
        var porcelain = MakeMaterial(new Color("F1E9D9"), 0.12f, 0.22f);
        var vermilion = MakeMaterial(new Color("B93829"), 0.26f, 0.26f, new Color("8E2419"), 0.10f);
        var vermilionDeep = MakeMaterial(new Color("7C241C"), 0.30f, 0.32f);
        var gold = MakeMaterial(new Color("E6B554"), 0.82f, 0.22f);
        var paleGold = MakeMaterial(new Color("F8D98B"), 0.66f, 0.22f);
        var jade = MakeMaterial(new Color("4E8C75"), 0.22f, 0.28f, new Color("377865"), 0.08f);
        var jadeLight = MakeMaterial(new Color("76B598"), 0.16f, 0.28f);
        var jadeGlow = MakeMaterial(new Color("C9FFE1"), 0.08f, 0.18f, new Color("7FF1BB"), 1.35f);

        // Winged swallowtail standards: gold-edged vermilion ribbon over dark lacquer.
        var rightGold = new[]
        {
            new Vector2(0.34f, 0.22f), new Vector2(0.70f, 0.28f), new Vector2(1.09f, 0.27f),
            new Vector2(1.31f, 0.18f), new Vector2(1.17f, 0.10f), new Vector2(1.30f, 0.01f),
            new Vector2(1.05f, -0.08f), new Vector2(0.69f, -0.14f), new Vector2(0.34f, -0.11f)
        };
        var rightFill = new[]
        {
            new Vector2(0.36f, 0.195f), new Vector2(0.70f, 0.25f), new Vector2(1.07f, 0.243f),
            new Vector2(1.252f, 0.172f), new Vector2(1.118f, 0.10f), new Vector2(1.244f, 0.032f),
            new Vector2(1.03f, -0.052f), new Vector2(0.69f, -0.11f), new Vector2(0.36f, -0.085f)
        };
        var rightStripe = new[]
        {
            new Vector2(0.52f, 0.125f), new Vector2(0.74f, 0.165f), new Vector2(0.98f, 0.168f),
            new Vector2(1.10f, 0.137f), new Vector2(1.09f, 0.112f), new Vector2(0.975f, 0.138f),
            new Vector2(0.74f, 0.135f), new Vector2(0.53f, 0.10f)
        };
        foreach (var side in new[] { 1f, -1f })
        {
            AddPrism(root, MirrorXIf(rightGold, side), 0.050f, gold, new Vector3(0f, 0f, -0.16f));
            AddPrism(root, MirrorXIf(rightFill, side), 0.044f, vermilion, new Vector3(0f, 0f, -0.122f));
            AddPrism(root, MirrorXIf(rightStripe, side), 0.024f, paleGold, new Vector3(0f, 0f, -0.086f));
        }

        // Small lantern finials anchored to each standard.
        foreach (var side in new[] { 1f, -1f })
        {
            AddSphere(root, 0.046f, gold, new Vector3(side * 1.185f, 0.205f, -0.075f));
            AddSphere(root, 0.028f, jadeGlow, new Vector3(side * 1.185f, 0.205f, -0.026f));
            AddSphere(root, 0.030f, paleGold, new Vector3(side * 1.275f, 0.015f, -0.075f));
        }

        // Lacquered medallion stack (front-facing layered relief).
        AddTorus(root, 0.515f, 0.572f, gold, new Vector3(0f, 0f, -0.006f), new Vector3(90f, 0f, 0f), 68, 16);
        AddCylinder(root, 0.524f, 0.524f, 0.064f, vermilionDeep, new Vector3(0f, 0f, -0.018f), new Vector3(90f, 0f, 0f), 64);
        AddCylinder(root, 0.438f, 0.438f, 0.056f, porcelain, new Vector3(0f, 0f, 0.034f), new Vector3(90f, 0f, 0f), 64);
        AddTorus(root, 0.411f, 0.447f, gold, new Vector3(0f, 0f, 0.060f), new Vector3(90f, 0f, 0f), 60, 14);
        AddCylinder(root, 0.296f, 0.296f, 0.046f, jade, new Vector3(0f, 0f, 0.068f), new Vector3(90f, 0f, 0f), 56);
        AddTorus(root, 0.282f, 0.312f, gold, new Vector3(0f, 0f, 0.090f), new Vector3(90f, 0f, 0f), 52, 14);

        // Eight gold rivets around the vermilion band.
        for (var i = 0; i < 8; i++)
        {
            var angle = i * MathF.Tau / 8f + MathF.PI / 8f;
            AddSphere(root, 0.026f, paleGold, new Vector3(MathF.Cos(angle) * 0.477f, MathF.Sin(angle) * 0.477f, 0.038f));
        }

        // Celadon-field cloud accents behind the pagoda.
        AddSphere(root, 0.078f, jadeLight, new Vector3(-0.165f, -0.165f, 0.092f), new Vector3(1.5f, 0.46f, 0.20f), new Vector3(0f, 0f, -22f));
        AddSphere(root, 0.078f, jadeLight, new Vector3(0.165f, -0.165f, 0.092f), new Vector3(1.5f, 0.46f, 0.20f), new Vector3(0f, 0f, 22f));

        // Golden pagoda relief.
        AddBox(root, new Vector3(0.292f, 0.028f, 0.040f), gold, new Vector3(0f, -0.194f, 0.108f), Vector3.Zero);
        AddBox(root, new Vector3(0.174f, 0.074f, 0.040f), porcelain, new Vector3(0f, -0.146f, 0.108f), Vector3.Zero);
        AddPrism(root, MakePagodaRoofPoints(0.226f, -0.094f), 0.038f, gold, new Vector3(0f, 0f, 0.110f));
        AddBox(root, new Vector3(0.128f, 0.066f, 0.040f), porcelain, new Vector3(0f, -0.047f, 0.109f), Vector3.Zero);
        AddPrism(root, MakePagodaRoofPoints(0.176f, 0.004f), 0.038f, gold, new Vector3(0f, 0f, 0.111f));
        AddBox(root, new Vector3(0.086f, 0.060f, 0.040f), porcelain, new Vector3(0f, 0.049f, 0.110f), Vector3.Zero);
        AddPrism(root, MakePagodaRoofPoints(0.132f, 0.096f), 0.036f, gold, new Vector3(0f, 0f, 0.112f));
        AddCylinder(root, 0.002f, 0.032f, 0.090f, gold, new Vector3(0f, 0.158f, 0.108f), Vector3.Zero, 10);
        AddSphere(root, 0.028f, jadeGlow, new Vector3(0f, 0.214f, 0.122f));

        // Tiny vermilion door slits give the porcelain tiers scale.
        AddBox(root, new Vector3(0.026f, 0.042f, 0.014f), vermilion, new Vector3(0f, -0.148f, 0.132f), Vector3.Zero);
        AddBox(root, new Vector3(0.020f, 0.034f, 0.014f), vermilion, new Vector3(0f, -0.049f, 0.133f), Vector3.Zero);
        AddBox(root, new Vector3(0.016f, 0.028f, 0.014f), vermilion, new Vector3(0f, 0.047f, 0.134f), Vector3.Zero);

        // Slow orbit of jade lantern motes around the seal.
        var orbit = new Node3D { Position = new Vector3(0f, 0f, -0.055f) };
        root.AddChild(orbit);
        AddSphere(orbit, 0.032f, jadeGlow, new Vector3(0.625f, 0f, 0f));
        AddSphere(orbit, 0.026f, paleGold, new Vector3(-0.625f, 0f, 0f));
        AddSphere(orbit, 0.018f, jadeGlow, new Vector3(0f, 0.625f, 0f));
        AddSphere(orbit, 0.018f, jadeGlow, new Vector3(0f, -0.625f, 0f));
        _spinners.Add((orbit, Vector3.Back, 0.26f));
    }

    private static Vector2[] MakePagodaRoofPoints(float halfWidth, float centerY)
    {
        var w = halfWidth;
        return new[]
        {
            new Vector2(-w, centerY + 0.023f),
            new Vector2(-w * 0.72f, centerY + 0.008f),
            new Vector2(-w * 0.38f, centerY + 0.030f),
            new Vector2(-w * 0.14f, centerY + 0.044f),
            new Vector2(0f, centerY + 0.049f),
            new Vector2(w * 0.14f, centerY + 0.044f),
            new Vector2(w * 0.38f, centerY + 0.030f),
            new Vector2(w * 0.72f, centerY + 0.008f),
            new Vector2(w, centerY + 0.023f),
            new Vector2(w * 0.68f, centerY - 0.018f),
            new Vector2(w * 0.35f, centerY - 0.028f),
            new Vector2(0f, centerY - 0.031f),
            new Vector2(-w * 0.35f, centerY - 0.028f),
            new Vector2(-w * 0.68f, centerY - 0.018f)
        };
    }

    // ---------------------------------------------------------------------
    // Choir — "Heartroot Bloom": a living rosette cradled by layered canopy
    // leaves, with a glowing amber seed at its heart and drifting spores.
    // ---------------------------------------------------------------------
    private void BuildChoirEmblem(Node3D root)
    {
        var bark = MakeMaterial(new Color("3B2E26"), 0.10f, 0.62f);
        var barkGreen = MakeMaterial(new Color("274536"), 0.12f, 0.50f);
        var jade = MakeMaterial(new Color("3F8056"), 0.16f, 0.38f);
        var leaf = MakeMaterial(new Color("5FA365"), 0.12f, 0.34f);
        var leafLight = MakeMaterial(new Color("98CF8C"), 0.08f, 0.32f);
        var leafPale = MakeMaterial(new Color("C3E3A2"), 0.06f, 0.30f);
        var ivory = MakeMaterial(new Color("E2D8BD"), 0.10f, 0.34f);
        var terracotta = MakeMaterial(new Color("C96A4B"), 0.14f, 0.42f);
        var terracottaLight = MakeMaterial(new Color("E59A74"), 0.10f, 0.36f);
        var gold = MakeMaterial(new Color("DDB25C"), 0.74f, 0.24f);
        var seed = MakeMaterial(new Color("FFD36B"), 0.16f, 0.20f, new Color("FFA53E"), 1.20f);
        var amberGlow = MakeMaterial(new Color("FFF0B0"), 0.04f, 0.16f, new Color("FFC15A"), 1.55f);
        var mycelium = MakeMaterial(new Color("A9F7D1"), 0.04f, 0.18f, new Color("5BE8A8"), 1.50f);

        // Lower root leaves (warm terracotta) and wide canopy wings (jade).
        AddLeaf(root, new Vector2(0.440f, -0.252f), -26f, 0.56f, 0.205f, 0.050f, terracotta, -0.175f);
        AddLeaf(root, new Vector2(-0.440f, -0.252f), 206f, 0.56f, 0.205f, 0.050f, terracotta, -0.175f);
        AddLeaf(root, new Vector2(0.440f, -0.252f), -26f, 0.40f, 0.088f, 0.026f, terracottaLight, -0.138f);
        AddLeaf(root, new Vector2(-0.440f, -0.252f), 206f, 0.40f, 0.088f, 0.026f, terracottaLight, -0.138f);

        AddLeaf(root, new Vector2(0.655f, 0.075f), 14f, 1.00f, 0.345f, 0.062f, jade, -0.155f);
        AddLeaf(root, new Vector2(-0.655f, 0.075f), 166f, 1.00f, 0.345f, 0.062f, jade, -0.155f);
        AddLeaf(root, new Vector2(0.655f, 0.075f), 14f, 0.78f, 0.155f, 0.032f, leaf, -0.112f);
        AddLeaf(root, new Vector2(-0.655f, 0.075f), 166f, 0.78f, 0.155f, 0.032f, leaf, -0.112f);

        AddLeaf(root, new Vector2(0.368f, 0.325f), 48f, 0.58f, 0.250f, 0.056f, leaf, -0.135f);
        AddLeaf(root, new Vector2(-0.368f, 0.325f), 132f, 0.58f, 0.250f, 0.056f, leaf, -0.135f);
        AddLeaf(root, new Vector2(0.368f, 0.325f), 48f, 0.44f, 0.110f, 0.028f, leafLight, -0.094f);
        AddLeaf(root, new Vector2(-0.368f, 0.325f), 132f, 0.44f, 0.110f, 0.028f, leafLight, -0.094f);

        // Dark bark cradle behind the rosette.
        AddCylinder(root, 0.322f, 0.322f, 0.060f, bark, new Vector3(0f, 0f, -0.040f), new Vector3(90f, 0f, 0f), 48);
        AddTorus(root, 0.322f, 0.354f, barkGreen, new Vector3(0f, 0f, -0.015f), new Vector3(90f, 0f, 0f), 52, 14);
        AddTorus(root, 0.252f, 0.276f, gold, new Vector3(0f, 0f, 0.020f), new Vector3(90f, 0f, 0f), 48, 12);

        // Outer ten-petal bloom.
        for (var i = 0; i < 10; i++)
        {
            var angle = i * 360f / 10f - 90f;
            var rad = angle * MathF.PI / 180f;
            var center = new Vector2(MathF.Cos(rad), MathF.Sin(rad)) * 0.268f;
            var baseMaterial = (i & 1) == 0 ? jade : leaf;
            AddLeaf(root, center, angle, 0.350f, 0.198f, 0.058f, baseMaterial, 0.014f);
            AddLeaf(root, center, angle, 0.245f, 0.070f, 0.024f, leafLight, 0.055f);
        }

        // Inner eight-petal ivory and pale-leaf crown.
        for (var i = 0; i < 8; i++)
        {
            var angle = i * 360f / 8f + 22.5f;
            var rad = angle * MathF.PI / 180f;
            var center = new Vector2(MathF.Cos(rad), MathF.Sin(rad)) * 0.198f;
            var material = (i & 1) == 0 ? leafPale : ivory;
            AddLeaf(root, center, angle, 0.258f, 0.150f, 0.052f, material, 0.078f);
        }

        // Amber seed heart in a gold reliquary bezel.
        AddSphere(root, 0.140f, seed, new Vector3(0f, 0f, 0.075f), new Vector3(1f, 1.06f, 0.74f));
        AddTorus(root, 0.138f, 0.180f, gold, new Vector3(0f, 0f, 0.105f), new Vector3(90f, 0f, 0f), 44, 14);
        AddSphere(root, 0.064f, amberGlow, new Vector3(0f, 0.005f, 0.155f), new Vector3(1f, 1.12f, 0.62f));

        // Six buds around the bezel, alternating gold and living mycelium.
        for (var i = 0; i < 6; i++)
        {
            var angle = i * MathF.Tau / 6f + 0.35f;
            AddSphere(root, 0.027f, (i & 1) == 0 ? amberGlow : mycelium,
                new Vector3(MathF.Cos(angle) * 0.232f, MathF.Sin(angle) * 0.232f, 0.070f));
        }

        // Drifting spores orbiting the bloom.
        var motes = new Node3D { Position = new Vector3(0f, 0f, 0.035f) };
        root.AddChild(motes);
        var sporeAngles = new[] { 12f, 97f, 184f, 268f, 322f };
        for (var i = 0; i < sporeAngles.Length; i++)
        {
            var rad = sporeAngles[i] * MathF.PI / 180f;
            var pos = new Vector3(MathF.Cos(rad) * 0.555f, MathF.Sin(rad) * 0.455f, (i & 1) == 0 ? 0.10f : -0.08f);
            var radius = i switch { 0 => 0.030f, 1 => 0.024f, 2 => 0.034f, 3 => 0.021f, _ => 0.026f };
            AddSphere(motes, radius, i == 2 ? gold : (i == 4 ? mycelium : amberGlow), pos);
        }

        _spinners.Add((motes, Vector3.Back, 0.24f));
    }

    // ---------------------------------------------------------------------
    // Rorgh — "Communion Reliquary": interlocked gold rings joined by a
    // porcelain-and-plum reliquary lozenge, radiance rays and censer standards.
    // ---------------------------------------------------------------------
    private void BuildRorghEmblem(Node3D root)
    {
        var gold = MakeMaterial(new Color("E5B95C"), 0.88f, 0.20f);
        var paleGold = MakeMaterial(new Color("F8DDA0"), 0.68f, 0.22f);
        var deepGold = MakeMaterial(new Color("B78335"), 0.82f, 0.26f);
        var ivory = MakeMaterial(new Color("F2EEE5"), 0.14f, 0.24f);
        var plum = MakeMaterial(new Color("3B284D"), 0.34f, 0.40f, new Color("2A1B3B"), 0.08f);
        var amber = MakeMaterial(new Color("FFD786"), 0.16f, 0.15f, new Color("FF9F2E"), 1.05f);
        var amberCore = MakeMaterial(new Color("FFF4C4"), 0.04f, 0.14f, new Color("FFD479"), 1.42f);
        var violet = MakeMaterial(new Color("D9C7FF"), 0.18f, 0.20f, new Color("A88CFF"), 1.10f);

        // Interlocked reliquary rings, gently counter-pitched in depth.
        var ringLeft = new Node3D
        {
            Position = new Vector3(-0.255f, 0f, 0f),
            RotationDegrees = new Vector3(98f, 0f, 0f)
        };
        root.AddChild(ringLeft);
        AddTorus(ringLeft, 0.290f, 0.366f, gold, Vector3.Zero, Vector3.Zero, 64, 18);
        for (var i = 0; i < 4; i++)
        {
            var angle = i * MathF.Tau / 4f + MathF.PI / 4f;
            var local = new Vector3(MathF.Cos(angle) * 0.328f, 0f, MathF.Sin(angle) * 0.328f);
            AddSphere(ringLeft, 0.026f, (i & 1) == 0 ? paleGold : violet, local);
        }

        var ringRight = new Node3D
        {
            Position = new Vector3(0.255f, 0f, 0f),
            RotationDegrees = new Vector3(82f, 0f, 0f)
        };
        root.AddChild(ringRight);
        AddTorus(ringRight, 0.290f, 0.366f, paleGold, Vector3.Zero, Vector3.Zero, 64, 18);
        for (var i = 0; i < 4; i++)
        {
            var angle = i * MathF.Tau / 4f + MathF.PI / 4f;
            var local = new Vector3(MathF.Cos(angle) * 0.328f, 0f, MathF.Sin(angle) * 0.328f);
            AddSphere(ringRight, 0.026f, (i & 1) == 0 ? violet : paleGold, local);
        }

        // Rotating sunburst rays behind the central reliquary.
        var rays = new Node3D { Position = new Vector3(0f, 0f, 0.048f) };
        root.AddChild(rays);
        for (var i = 0; i < 12; i++)
        {
            var angle = i * 360f / 12f;
            var rad = angle * MathF.PI / 180f;
            var center = new Vector2(MathF.Cos(rad), MathF.Sin(rad)) * 0.312f;
            AddPrism(rays, MakeDiamondPoints(0.115f, 0.030f), 0.020f, deepGold,
                new Vector3(center.X, center.Y, 0f), new Vector3(0f, 0f, angle));
        }

        _spinners.Add((rays, Vector3.Back, 0.16f));

        // Layered reliquary lozenge: gold -> bone porcelain -> plum enamel.
        AddPrism(root, MakeLozengePoints(0.200f, 0.292f), 0.060f, gold, new Vector3(0f, 0f, 0.102f));
        AddPrism(root, MakeLozengePoints(0.164f, 0.250f), 0.052f, ivory, new Vector3(0f, 0f, 0.144f));
        AddPrism(root, MakeLozengePoints(0.132f, 0.214f), 0.044f, plum, new Vector3(0f, 0f, 0.185f));
        AddTorus(root, 0.079f, 0.108f, paleGold, new Vector3(0f, 0f, 0.214f), new Vector3(90f, 0f, 0f), 36, 12);

        // Amber relic core.
        AddMesh(root, CreateGemMesh(0.128f, 0.220f, 0.100f), amber, new Vector3(0f, 0f, 0.236f), Vector3.Zero);
        AddSphere(root, 0.034f, amberCore, new Vector3(0f, 0f, 0.286f), new Vector3(1f, 1.25f, 0.7f));

        // Vertical reliquary finials.
        var topSpire = new[]
        {
            new Vector2(0f, 0.588f), new Vector2(0.056f, 0.492f), new Vector2(0.028f, 0.438f),
            new Vector2(0.028f, 0.356f), new Vector2(-0.028f, 0.356f), new Vector2(-0.028f, 0.438f),
            new Vector2(-0.056f, 0.492f)
        };
        AddPrism(root, topSpire, 0.042f, paleGold, new Vector3(0f, 0f, 0.020f));
        AddSphere(root, 0.036f, violet, new Vector3(0f, 0.458f, 0.066f));
        var bottomDrop = new[]
        {
            new Vector2(0f, -0.582f), new Vector2(0.056f, -0.486f), new Vector2(0.036f, -0.414f),
            new Vector2(0.024f, -0.356f), new Vector2(-0.024f, -0.356f), new Vector2(-0.036f, -0.414f),
            new Vector2(-0.056f, -0.486f)
        };
        AddPrism(root, bottomDrop, 0.042f, gold, new Vector3(0f, 0f, 0.020f));
        AddSphere(root, 0.032f, amber, new Vector3(0f, -0.458f, 0.066f));

        // Processional rods with hanging-censer orbs.
        foreach (var side in new[] { 1f, -1f })
        {
            AddBox(root, new Vector3(0.500f, 0.034f, 0.034f), gold, new Vector3(side * 0.900f, 0f, -0.040f), new Vector3(0f, 0f, side * 2.5f));
            AddSphere(root, 0.036f, paleGold, new Vector3(side * 1.085f, 0.012f, -0.036f));
            AddTorus(root, 0.066f, 0.100f, paleGold, new Vector3(side * 1.195f, 0f, 0.010f), new Vector3(90f, 0f, 0f), 34, 12);
            AddSphere(root, 0.054f, amber, new Vector3(side * 1.195f, 0f, 0.026f));
            AddSphere(root, 0.026f, amberCore, new Vector3(side * 1.195f, 0f, 0.074f));
            AddSphere(root, 0.020f, gold, new Vector3(side * 1.195f, 0.095f, 0.004f));
        }
    }

    // ---------------------------------------------------------------------
    // Unwritten — "Actual / Echo Star": a cyan drafting square and a coral
    // redline diamond frame a luminous faceted proof-crystal and rule marks.
    // ---------------------------------------------------------------------
    private void BuildUnwrittenEmblem(Node3D root)
    {
        var cyan = MakeMaterial(new Color("5ADFF4"), 0.52f, 0.24f, new Color("32C9E8"), 0.42f);
        var cyanDim = MakeMaterial(new Color("3E8FA8"), 0.56f, 0.30f, new Color("2D8BA8"), 0.20f);
        var coral = MakeMaterial(new Color("F26B54"), 0.28f, 0.28f, new Color("F04E37"), 0.58f);
        var coralBright = MakeMaterial(new Color("FF8A70"), 0.18f, 0.24f, new Color("FF5A3E"), 0.85f);
        var graphite = MakeMaterial(new Color("1D2A36"), 0.42f, 0.38f);
        var steel = MakeMaterial(new Color("405A69"), 0.62f, 0.30f);
        var ivory = MakeMaterial(new Color("EFE7D6"), 0.10f, 0.34f);
        var whiteGlow = MakeMaterial(new Color("FFFFFF"), 0.02f, 0.12f, new Color("C9F8FF"), 1.65f);
        var crystal = MakeMaterial(new Color("6ED7EE"), 0.42f, 0.14f, new Color("35B9DB"), 0.72f);

        // Compass ring and drafting pips slowly rotating behind the sigil.
        var compass = new Node3D { Position = new Vector3(0f, 0f, -0.095f) };
        root.AddChild(compass);
        AddTorus(compass, 0.552f, 0.584f, cyanDim, Vector3.Zero, new Vector3(90f, 0f, 0f), 64, 12);
        for (var i = 0; i < 4; i++)
        {
            var angle = i * 90f + 45f;
            var rad = angle * MathF.PI / 180f;
            AddSphere(compass, i == 1 ? 0.027f : 0.019f, (i & 1) == 0 ? cyan : coral,
                new Vector3(MathF.Cos(rad) * 0.568f, MathF.Sin(rad) * 0.568f, 0f));
        }

        _spinners.Add((compass, Vector3.Back, 0.20f));

        // Coral Echo diamond set behind the cyan Actual square.
        var echo = new Node3D
        {
            Position = new Vector3(0.018f, 0.004f, -0.018f),
            RotationDegrees = new Vector3(0f, 0f, 45f)
        };
        root.AddChild(echo);
        const float echoHalf = 0.320f;
        const float echoThickness = 0.048f;
        AddSquareFrame(echo, echoHalf, echoThickness, 0.050f, coral, 0f);
        foreach (var sx in new[] { -1f, 1f })
        {
            foreach (var sy in new[] { -1f, 1f })
            {
                AddSphere(echo, 0.026f, ivory, new Vector3(sx * echoHalf, sy * echoHalf, 0.030f));
            }
        }

        // Cyan Actual square, crisp in front of the Echo.
        var actual = new Node3D { Position = new Vector3(-0.010f, 0.002f, 0.032f) };
        root.AddChild(actual);
        const float actualHalf = 0.344f;
        AddSquareFrame(actual, actualHalf, 0.056f, 0.058f, cyan, 0f);
        foreach (var sx in new[] { -1f, 1f })
        {
            foreach (var sy in new[] { -1f, 1f })
            {
                AddSphere(actual, 0.028f, ivory, new Vector3(sx * actualHalf, sy * actualHalf, 0.034f));
            }
        }

        // Central rule lozenge: cyan rim, dark drafting plate, glowing crystal.
        AddPrism(root, MakeLozengePoints(0.152f, 0.276f), 0.038f, cyanDim, new Vector3(0f, 0f, 0.070f));
        AddPrism(root, MakeLozengePoints(0.128f, 0.238f), 0.034f, graphite, new Vector3(0f, 0f, 0.094f));

        var gem = new Node3D { Position = new Vector3(0f, 0f, 0.162f) };
        root.AddChild(gem);
        AddMesh(gem, CreateGemMesh(0.206f, 0.472f, 0.160f), crystal, Vector3.Zero, Vector3.Zero);
        AddMesh(gem, CreateGemMesh(0.074f, 0.170f, 0.050f), whiteGlow, new Vector3(0f, 0f, 0.060f), Vector3.Zero);
        _spinners.Add((gem, Vector3.Up, 0.62f));

        // Redline and blueprint measurement rules flanking the sigil.
        foreach (var side in new[] { 1f, -1f })
        {
            AddBox(root, new Vector3(0.540f, 0.026f, 0.028f), cyanDim, new Vector3(side * 0.965f, 0.010f, -0.145f), Vector3.Zero);
            AddBox(root, new Vector3(0.030f, 0.192f, 0.030f), coralBright, new Vector3(side * 1.255f, 0.010f, -0.145f), Vector3.Zero);
            AddBox(root, new Vector3(0.022f, 0.108f, 0.028f), steel, new Vector3(side * 0.700f, 0.010f, -0.145f), Vector3.Zero);
            AddBox(root, new Vector3(0.048f, 0.048f, 0.030f), ivory, new Vector3(side * 0.965f, 0.010f, -0.070f), new Vector3(0f, 0f, 45f));
        }
    }

    // ---------------------------------------------------------------------
    // Geometry and material helpers.
    // ---------------------------------------------------------------------
    private static StandardMaterial3D MakeMaterial(
        Color color,
        float metallic,
        float roughness,
        Color? emission = null,
        float emissionEnergy = 0f)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = color,
            Metallic = metallic,
            Roughness = roughness,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled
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

    private static void AddPrism(
        Node3D parent,
        Vector2[] points,
        float depth,
        Material material,
        Vector3 position,
        Vector3? rotationDegrees = null)
    {
        var mesh = CreatePrismMesh(points, depth);
        AddMesh(parent, mesh, material, position, rotationDegrees ?? Vector3.Zero);
    }

    private static void AddLeaf(
        Node3D parent,
        Vector2 center,
        float angleDegrees,
        float length,
        float width,
        float depth,
        Material material,
        float z)
    {
        AddPrism(parent, MakeLeafPoints(length, width), depth, material,
            new Vector3(center.X, center.Y, z), new Vector3(0f, 0f, angleDegrees));
    }

    private static void AddSquareFrame(
        Node3D parent,
        float half,
        float thickness,
        float depth,
        Material material,
        float z)
    {
        var length = half * 2f + thickness;
        for (var i = 0; i < 4; i++)
        {
            var sign = (i & 1) == 0 ? -1f : 1f;
            if (i < 2)
            {
                AddBox(parent, new Vector3(length, thickness, depth), material, new Vector3(0f, sign * half, z), Vector3.Zero);
            }
            else
            {
                AddBox(parent, new Vector3(thickness, length, depth), material, new Vector3(sign * half, 0f, z), Vector3.Zero);
            }
        }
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

    private static Vector2[] MirrorXIf(Vector2[] points, float side)
    {
        if (side > 0f)
        {
            return points;
        }

        var result = new Vector2[points.Length];
        for (var i = 0; i < points.Length; i++)
        {
            var point = points[points.Length - 1 - i];
            result[i] = new Vector2(-point.X, point.Y);
        }

        return result;
    }

    private static Vector2[] MakeLeafPoints(float length, float width, int segments = 12)
    {
        var points = new List<Vector2>(segments * 2);
        for (var i = 0; i <= segments; i++)
        {
            var t = i / (float)segments;
            var x = (t - 0.5f) * length;
            var wave = i is 0 || i == segments ? 0f : MathF.Max(0f, MathF.Sin(MathF.PI * t));
            var y = width * 0.5f * MathF.Pow(wave, 0.82f);
            points.Add(new Vector2(x, y));
        }

        for (var i = segments - 1; i >= 1; i--)
        {
            var t = i / (float)segments;
            var x = (t - 0.5f) * length;
            var wave = MathF.Max(0f, MathF.Sin(MathF.PI * t));
            var y = width * 0.5f * MathF.Pow(wave, 0.82f);
            points.Add(new Vector2(x, -y));
        }

        return points.ToArray();
    }

    private static Vector2[] MakeLozengePoints(float halfWidth, float halfHeight) => new[]
    {
        new Vector2(0f, halfHeight),
        new Vector2(halfWidth, 0f),
        new Vector2(0f, -halfHeight),
        new Vector2(-halfWidth, 0f)
    };

    private static Vector2[] MakeDiamondPoints(float length, float width) => new[]
    {
        new Vector2(length * 0.5f, 0f),
        new Vector2(0f, width * 0.5f),
        new Vector2(-length * 0.5f, 0f),
        new Vector2(0f, -width * 0.5f)
    };

    private static ArrayMesh CreatePrismMesh(Vector2[] polygon, float depth)
    {
        var points = NormalizePolygon(polygon);
        var count = points.Length;
        var halfDepth = depth * 0.5f;
        var vertices = new List<Vector3>(count * 6);
        var normals = new List<Vector3>(count * 6);
        var indices = new List<int>(count * 12);

        // Front and back faces.
        for (var i = 0; i < count; i++)
        {
            vertices.Add(new Vector3(points[i].X, points[i].Y, halfDepth));
            normals.Add(new Vector3(0f, 0f, 1f));
        }

        for (var i = 0; i < count; i++)
        {
            vertices.Add(new Vector3(points[i].X, points[i].Y, -halfDepth));
            normals.Add(new Vector3(0f, 0f, -1f));
        }

        var triangles = Geometry2D.TriangulatePolygon(points);
        if (triangles is null || triangles.Length < 3)
        {
            triangles = new int[(count - 2) * 3];
            for (var i = 0; i < count - 2; i++)
            {
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = i + 2;
            }
        }

        for (var i = 0; i < triangles.Length; i += 3)
        {
            indices.Add(triangles[i]);
            indices.Add(triangles[i + 1]);
            indices.Add(triangles[i + 2]);
            indices.Add(count + triangles[i + 2]);
            indices.Add(count + triangles[i + 1]);
            indices.Add(count + triangles[i]);
        }

        // Extruded side walls with outward normals.
        for (var i = 0; i < count; i++)
        {
            var a = points[i];
            var b = points[(i + 1) % count];
            var edge = b - a;
            var edgeLength = edge.Length();
            if (edgeLength < 0.00001f)
            {
                continue;
            }

            var normal = new Vector3(edge.Y / edgeLength, -edge.X / edgeLength, 0f);
            var baseIndex = vertices.Count;
            vertices.Add(new Vector3(a.X, a.Y, halfDepth));
            vertices.Add(new Vector3(a.X, a.Y, -halfDepth));
            vertices.Add(new Vector3(b.X, b.Y, halfDepth));
            vertices.Add(new Vector3(b.X, b.Y, -halfDepth));
            for (var n = 0; n < 4; n++)
            {
                normals.Add(normal);
            }

            indices.Add(baseIndex);
            indices.Add(baseIndex + 2);
            indices.Add(baseIndex + 1);
            indices.Add(baseIndex + 1);
            indices.Add(baseIndex + 2);
            indices.Add(baseIndex + 3);
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    private static Vector2[] NormalizePolygon(Vector2[] polygon)
    {
        var points = new Vector2[polygon.Length];
        Array.Copy(polygon, points, polygon.Length);
        var area = 0f;
        for (var i = 0; i < points.Length; i++)
        {
            var a = points[i];
            var b = points[(i + 1) % points.Length];
            area += a.X * b.Y - b.X * a.Y;
        }

        if (area < 0f)
        {
            Array.Reverse(points);
        }

        return points;
    }

    private static ArrayMesh CreateGemMesh(float width, float height, float depth)
    {
        var halfWidth = width * 0.5f;
        var halfHeight = height * 0.5f;
        var halfDepth = depth * 0.5f;
        var top = new Vector3(0f, halfHeight, 0f);
        var bottom = new Vector3(0f, -halfHeight, 0f);
        var equator = new[]
        {
            new Vector3(halfWidth, 0f, 0f),
            new Vector3(0f, 0f, halfDepth),
            new Vector3(-halfWidth, 0f, 0f),
            new Vector3(0f, 0f, -halfDepth)
        };

        var vertices = new List<Vector3>(24);
        var normals = new List<Vector3>(24);
        var uvs = new List<Vector2>(24);
        var indices = new List<int>(24);

        void AddFace(Vector3 a, Vector3 b, Vector3 c)
        {
            var normal = (b - a).Cross(c - a).Normalized();
            var centroid = (a + b + c) / 3f;
            if (normal.Dot(centroid) < 0f)
            {
                normal = -normal;
            }

            var baseIndex = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            for (var i = 0; i < 3; i++)
            {
                normals.Add(normal);
                uvs.Add(new Vector2(i == 1 ? 1f : 0f, i == 2 ? 1f : 0f));
                indices.Add(baseIndex + i);
            }
        }

        for (var i = 0; i < 4; i++)
        {
            var a = equator[i];
            var b = equator[(i + 1) % 4];
            AddFace(top, a, b);
            AddFace(bottom, b, a);
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
