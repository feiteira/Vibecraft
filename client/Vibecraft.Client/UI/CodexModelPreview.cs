using Godot;
using Vibecraft.Client;

namespace Vibecraft.Client.UI;

/// <summary>
/// Live 3D render of a roster unit for the Help &amp; Codex, using the same imported
/// glTF/GLB models as battle. Only one preview stage exists; selecting another unit
/// replaces the displayed model.
/// </summary>
public partial class CodexModelPreview : PanelContainer
{
    private readonly Dictionary<string, Node3D?> _templates = new(StringComparer.Ordinal);
    private string _assetsRoot = string.Empty;
    private SubViewport? _viewport;
    private Camera3D? _camera;
    private SubViewportContainer? _stageContainer;
    private Control? _stageHost;
    private Viewport? _rootViewport;
    private Node3D? _pivot;
    private Node3D? _model;
    private StandardMaterial3D? _ringMaterial;
    private Label? _fallback;
    private Color _accent = Colors.White;
    private UiPalette _palette = UiPalette.Create(false);

    public string? CurrentModelId { get; private set; }

    public bool CurrentModelIsBuilding { get; private set; }

    public bool AutoRotate { get; set; } = true;

    public bool HasModel => _model is not null;

    public int CachedTemplateCount => _templates.Values.Count(template => template is not null);

    public bool HasRenderStage => _viewport is not null && _viewport.OwnWorld3D;

    public Vector2I RenderStageLogicalSize => _viewport?.Size2DOverride ?? Vector2I.Zero;

    public Vector2I RenderStagePixelSize => _viewport?.Size ?? Vector2I.Zero;

    public Viewport.Msaa RenderStageMsaa => _viewport?.Msaa3D ?? Viewport.Msaa.Disabled;

    public void GetCachedTextureMipmapStats(out int textureCount, out int mipmappedCount)
    {
        textureCount = 0;
        mipmappedCount = 0;
        foreach (var template in _templates.Values)
        {
            if (template is null || !IsInstanceValid(template))
            {
                continue;
            }

            RuntimeGltf.CountTextureMipmaps(template, out var templateTextures, out var templateMipmapped);
            textureCount += templateTextures;
            mipmappedCount += templateMipmapped;
        }
    }

    public void Configure(string assetsRoot, UiPalette palette)
    {
        _assetsRoot = assetsRoot;
        _palette = palette;
        MouseFilter = MouseFilterEnum.Ignore;
        ClipContents = true;
        ApplyPalette(palette);
        if (_viewport is not null)
        {
            return;
        }

        _viewport = new SubViewport
        {
            OwnWorld3D = true,
            TransparentBg = false,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            Size = new Vector2I(300, 184),
            Size2DOverride = new Vector2I(300, 184),
            Size2DOverrideStretch = true,
            Msaa3D = Viewport.Msaa.Msaa4X,
            HandleInputLocally = false
        };
        _stageHost = new Control
        {
            MouseFilter = MouseFilterEnum.Ignore,
            ClipContents = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _stageHost.Resized += UpdateRenderStageResolution;
        _stageContainer = new SubViewportContainer
        {
            Stretch = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _stageContainer.AddChild(_viewport);
        _stageHost.AddChild(_stageContainer);
        AddChild(_stageHost);
        Resized += UpdateRenderStageResolution;
        HookRootViewport();
        UpdateRenderStageResolution();

        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color("0A1017"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.58f, 0.66f, 0.78f),
            AmbientLightEnergy = 0.72f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic
        };
        _viewport.AddChild(new WorldEnvironment { Environment = environment });

        var keyLight = new DirectionalLight3D
        {
            LightColor = new Color(1.0f, 0.93f, 0.82f),
            LightEnergy = 2.1f,
            ShadowEnabled = true,
            RotationDegrees = new Vector3(-42f, -38f, 0f)
        };
        _viewport.AddChild(keyLight);
        var fillLight = new DirectionalLight3D
        {
            LightColor = new Color(0.62f, 0.82f, 1.0f),
            LightEnergy = 0.9f,
            RotationDegrees = new Vector3(-12f, 142f, 0f)
        };
        _viewport.AddChild(fillLight);

        var camera = new Camera3D
        {
            Projection = Camera3D.ProjectionType.Orthogonal,
            Size = 2.25f,
            Current = true,
            Near = 0.05f,
            Far = 40f
        };
        _camera = camera;
        _viewport.AddChild(camera);
        camera.Position = new Vector3(2.8f, 2.05f, 3.4f);
        camera.LookAt(new Vector3(0f, 0.05f, 0f), Vector3.Up);

        _viewport.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh
            {
                TopRadius = 0.86f,
                BottomRadius = 0.92f,
                Height = 0.04f,
                RadialSegments = 48
            },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color("101923"),
                Roughness = 0.95f,
                Metallic = 0.12f
            },
            Position = new Vector3(0f, -0.84f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        _ringMaterial = new StandardMaterial3D
        {
            AlbedoColor = _accent,
            EmissionEnabled = true,
            Emission = _accent,
            EmissionEnergyMultiplier = 1.1f,
            Roughness = 0.4f
        };
        _viewport.AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh
            {
                InnerRadius = 0.86f,
                OuterRadius = 0.90f,
                Rings = 48,
                RingSegments = 8
            },
            MaterialOverride = _ringMaterial,
            Position = new Vector3(0f, -0.83f, 0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });

        _pivot = new Node3D();
        _viewport.AddChild(_pivot);

        _fallback = HearthlineUi.Label(_palette, new GameFonts(), "3D model unavailable", 12, _palette.Muted, wrap: true);
        _fallback.HorizontalAlignment = HorizontalAlignment.Center;
        _fallback.VerticalAlignment = VerticalAlignment.Center;
        _fallback.Visible = false;
        AddChild(_fallback);
    }

    public void ApplyPalette(UiPalette palette)
    {
        _palette = palette;
        AddThemeStyleboxOverride("panel", HearthlineUi.PanelStyle(
            palette,
            new Color("070D14"),
            new Color(palette.Teal, 0.55f),
            1,
            6));
        UpdateRenderStageResolution();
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
            _rootViewport.SizeChanged -= UpdateRenderStageResolution;
        }

        _rootViewport = viewport;
        if (_rootViewport is not null)
        {
            _rootViewport.SizeChanged += UpdateRenderStageResolution;
        }
    }

    private Vector2 ContentLogicalSize()
    {
        var content = Size;
        if (GetThemeStylebox("panel") is StyleBox style)
        {
            content.X -= style.GetMargin(Side.Left) + style.GetMargin(Side.Right);
            content.Y -= style.GetMargin(Side.Top) + style.GetMargin(Side.Bottom);
        }

        return new Vector2(Mathf.Max(2f, content.X), Mathf.Max(2f, content.Y));
    }

    private void UpdateRenderStageResolution()
    {
        if (_viewport is null || _stageContainer is null)
        {
            return;
        }

        var logical = _stageHost is not null && _stageHost.Size.X >= 1f && _stageHost.Size.Y >= 1f
            ? _stageHost.Size
            : ContentLogicalSize();
        RenderStage.ApplyResolution(
            _viewport,
            _stageContainer,
            logical,
            RenderStage.RenderPixelScale(this));
    }

    public bool ShowModel(string? typeId, bool building, Color accent)
    {
        _accent = accent;
        if (_ringMaterial is not null)
        {
            _ringMaterial.AlbedoColor = accent;
            _ringMaterial.Emission = accent;
        }

        if (string.IsNullOrWhiteSpace(typeId) || _pivot is null)
        {
            ClearModel();
            CurrentModelId = null;
            CurrentModelIsBuilding = false;
            if (_fallback is not null)
            {
                _fallback.Visible = false;
            }

            return false;
        }

        var cacheKey = (building ? "building:" : "unit:") + typeId;
        if (string.Equals(CurrentModelId, typeId, StringComparison.Ordinal) &&
            CurrentModelIsBuilding == building &&
            _model is not null)
        {
            if (_fallback is not null)
            {
                _fallback.Visible = false;
            }

            return true;
        }

        ClearModel();
        CurrentModelId = typeId;
        CurrentModelIsBuilding = building;
        var template = GetOrLoadTemplate(cacheKey, typeId, building);
        if (template is null)
        {
            if (_fallback is not null)
            {
                _fallback.Visible = true;
            }

            return false;
        }

        var instance = template.Duplicate() as Node3D;
        if (instance is null)
        {
            if (_fallback is not null)
            {
                _fallback.Visible = true;
            }

            return false;
        }

        ApplyOwnerTint(instance, accent);
        NormalizeModel(instance, targetSize: 1.68f, floorY: -0.80f);
        _pivot.Rotation = new Vector3(0f, 0.55f, 0f);
        _pivot.AddChild(instance);
        _model = instance;
        if (_fallback is not null)
        {
            _fallback.Visible = false;
        }

        return true;
    }

    public override void _Process(double delta)
    {
        if (AutoRotate && _pivot is not null && _model is not null && Visible)
        {
            _pivot.RotateY((float)delta * 0.42f);
        }
    }

    /// <summary>Captures the live 3D model stage (without panel chrome) as a PNG-ready image.</summary>
    public Image? CaptureRenderStageImage(int squareSize = 0)
    {
        try
        {
            if (_viewport is null || _model is null || DisplayServer.GetName() == "headless")
            {
                return null;
            }

            if (squareSize > 0)
            {
                _viewport.Size = new Vector2I(squareSize, squareSize);
                _viewport.Size2DOverride = new Vector2I(squareSize, squareSize);
                _viewport.Size2DOverrideStretch = true;
                if (_camera is not null)
                {
                    _camera.Size = 2.7f;
                    _camera.LookAt(new Vector3(0f, -0.05f, 0f), Vector3.Up);
                }
            }

            RenderingServer.ForceDraw();
            var image = _viewport.GetTexture()?.GetImage();
            if (image is null || image.GetWidth() <= 0 || image.GetHeight() <= 0)
            {
                return null;
            }

            return image;
        }
        catch
        {
            return null;
        }
    }

    public override void _ExitTree()
    {
        if (_rootViewport is not null && IsInstanceValid(_rootViewport))
        {
            _rootViewport.SizeChanged -= UpdateRenderStageResolution;
        }
        _rootViewport = null;
        ClearModel();
        foreach (var template in _templates.Values)
        {
            if (template is not null && IsInstanceValid(template))
            {
                template.Free();
            }
        }

        _templates.Clear();
        _stageHost = null;
        _stageContainer = null;
        base._ExitTree();
    }

    private void ClearModel()
    {
        if (_model is not null && IsInstanceValid(_model))
        {
            _model.QueueFree();
        }

        _model = null;
    }

    private Node3D? GetOrLoadTemplate(string cacheKey, string typeId, bool building)
    {
        if (_templates.TryGetValue(cacheKey, out var cached))
        {
            return cached is not null && IsInstanceValid(cached) ? cached : null;
        }

        Node3D? template = null;
        var sanitized = typeId.Replace('.', '_');
        if (!string.IsNullOrWhiteSpace(_assetsRoot))
        {
            var modelDir = Path.Combine(_assetsRoot, "models", building ? "buildings" : "units");
            var path = Path.Combine(modelDir, $"{sanitized}.glb");
            if (!File.Exists(path))
            {
                path = Path.Combine(modelDir, $"{sanitized}.gltf");
            }

            if (File.Exists(path))
            {
                try
                {
                    var scene = RuntimeGltf.LoadScene(path, out var error);
                    if (error == Error.Ok)
                    {
                        template = scene;
                        if (template is not null)
                        {
                            template.Name = sanitized;
                        }
                    }
                    else
                    {
                        GD.PushWarning($"Codex preview could not import '{path}': {error}");
                    }
                }
                catch (Exception exception)
                {
                    GD.PushWarning($"Codex preview could not import '{path}': {exception.Message}");
                }
            }
        }

        _templates[cacheKey] = template;
        return template;
    }

    private static void ApplyOwnerTint(Node node, Color owner)
    {
        if (node is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
        {
            var surfaceCount = meshInstance.Mesh.GetSurfaceCount();
            for (var surface = 0; surface < surfaceCount; surface++)
            {
                if (meshInstance.GetActiveMaterial(surface) is not StandardMaterial3D material ||
                    !material.ResourceName.StartsWith("Owner", StringComparison.Ordinal))
                {
                    continue;
                }

                var tinted = (StandardMaterial3D)material.Duplicate();
                tinted.AlbedoColor = material.ResourceName switch
                {
                    "OwnerSecondary" => owner.Darkened(0.28f),
                    "OwnerAccent" => owner.Lightened(0.38f),
                    _ => owner
                };
                meshInstance.SetSurfaceOverrideMaterial(surface, tinted);
            }
        }

        foreach (Node child in node.GetChildren())
        {
            ApplyOwnerTint(child, owner);
        }
    }

    private static void NormalizeModel(Node3D model, float targetSize, float floorY)
    {
        var min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
        var any = false;
        void Visit(Node node, Transform3D parent)
        {
            var transform = parent;
            if (node is Node3D node3D)
            {
                transform = parent * node3D.Transform;
            }

            if (node is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
            {
                var aabb = meshInstance.Mesh.GetAabb();
                for (var corner = 0; corner < 8; corner++)
                {
                    var local = aabb.Position + new Vector3(
                        (corner & 1) != 0 ? aabb.Size.X : 0f,
                        (corner & 2) != 0 ? aabb.Size.Y : 0f,
                        (corner & 4) != 0 ? aabb.Size.Z : 0f);
                    var point = transform * local;
                    min = new Vector3(MathF.Min(min.X, point.X), MathF.Min(min.Y, point.Y), MathF.Min(min.Z, point.Z));
                    max = new Vector3(MathF.Max(max.X, point.X), MathF.Max(max.Y, point.Y), MathF.Max(max.Z, point.Z));
                    any = true;
                }
            }

            foreach (Node child in node.GetChildren())
            {
                Visit(child, transform);
            }
        }

        Visit(model, Transform3D.Identity);
        if (!any)
        {
            return;
        }

        var size = max - min;
        var maxDimension = MathF.Max(size.X, MathF.Max(size.Y, size.Z));
        if (!float.IsFinite(maxDimension) || maxDimension <= 0.001f)
        {
            return;
        }

        var scale = targetSize / maxDimension;
        var center = (min + max) * 0.5f;
        var shiftY = floorY + size.Y * 0.5f * scale;
        model.Scale = Vector3.One * scale;
        model.Position = new Vector3(-center.X * scale, -center.Y * scale + shiftY, -center.Z * scale);
    }
}
