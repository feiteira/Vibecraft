using Godot;

namespace Vibecraft.Client;

/// <summary>
/// Extracts a rigid-group, multi-instance friendly rendering representation from an
/// imported model template. Every preserved transform node (Root, Body, LegL, Weapon,
/// Spin, Glow, ...) becomes a group with its own meshes, while animation clips are
/// copied into lightweight keyframe tables. Combined with MultiMesh rendering this
/// keeps every model part, material, texture, shadow and animation intact while
/// replacing dozens of nodes/draw calls per instance with a handful of batched calls.
/// </summary>
internal readonly struct FastTransform
{
    public readonly Vector3 X;
    public readonly Vector3 Y;
    public readonly Vector3 Z;
    public readonly Vector3 O;

    public FastTransform(Vector3 x, Vector3 y, Vector3 z, Vector3 o)
    {
        X = x;
        Y = y;
        Z = z;
        O = o;
    }

    public static FastTransform FromGodot(Transform3D t)
    {
        var b = t.Basis;
        return new FastTransform(b.X, b.Y, b.Z, t.Origin);
    }

    public Transform3D ToGodot() => new(new Basis(X, Y, Z), O);

    public static FastTransform Multiply(in FastTransform a, in FastTransform b)
    {
        // Basis columns are transformed by a; local origin becomes a * b.O + a.O.
        var bx = b.X;
        var by = b.Y;
        var bz = b.Z;
        var bo = b.O;
        return new FastTransform(
            new Vector3(
                a.X.X * bx.X + a.Y.X * bx.Y + a.Z.X * bx.Z,
                a.X.Y * bx.X + a.Y.Y * bx.Y + a.Z.Y * bx.Z,
                a.X.Z * bx.X + a.Y.Z * bx.Y + a.Z.Z * bx.Z),
            new Vector3(
                a.X.X * by.X + a.Y.X * by.Y + a.Z.X * by.Z,
                a.X.Y * by.X + a.Y.Y * by.Y + a.Z.Y * by.Z,
                a.X.Z * by.X + a.Y.Z * by.Y + a.Z.Z * by.Z),
            new Vector3(
                a.X.X * bz.X + a.Y.X * bz.Y + a.Z.X * bz.Z,
                a.X.Y * bz.X + a.Y.Y * bz.Y + a.Z.Y * bz.Z,
                a.X.Z * bz.X + a.Y.Z * bz.Y + a.Z.Z * bz.Z),
            new Vector3(
                a.X.X * bo.X + a.Y.X * bo.Y + a.Z.X * bo.Z + a.O.X,
                a.X.Y * bo.X + a.Y.Y * bo.Y + a.Z.Y * bo.Z + a.O.Y,
                a.X.Z * bo.X + a.Y.Z * bo.Y + a.Z.Z * bo.Z + a.O.Z));
    }

    public static FastTransform Lerp(in FastTransform a, in FastTransform b, float t)
    {
        var inv = 1f - t;
        return new FastTransform(
            new Vector3(a.X.X * inv + b.X.X * t, a.X.Y * inv + b.X.Y * t, a.X.Z * inv + b.X.Z * t),
            new Vector3(a.Y.X * inv + b.Y.X * t, a.Y.Y * inv + b.Y.Y * t, a.Y.Z * inv + b.Y.Z * t),
            new Vector3(a.Z.X * inv + b.Z.X * t, a.Z.Y * inv + b.Z.Y * t, a.Z.Z * inv + b.Z.Z * t),
            new Vector3(a.O.X * inv + b.O.X * t, a.O.Y * inv + b.O.Y * t, a.O.Z * inv + b.O.Z * t));
    }
}

internal sealed class BatchModelTemplate
{
    public required List<BatchGroupTemplate> Groups { get; init; }
    public required Dictionary<string, int> GroupByName { get; init; }
    public required Dictionary<string, BatchClipTemplate> Clips { get; init; }
    public required FastTransform[] RestRootTransforms { get; init; }

    public static BatchModelTemplate? Extract(
        Node3D templateRoot,
        bool requireAllClips,
        int emissiveStyle = BatchMaterials.EmissiveStyleUnit)
    {
        var rawGroups = new List<(int Index, int Parent, string Name, Transform3D RestLocal, List<(Mesh Mesh, int Surface, Material? Material)> Surfaces)>();
        var groupByName = new Dictionary<string, int>(StringComparer.Ordinal);

        void VisitRaw(Node3D node, int parentGroup)
        {
            var surfaceList = new List<(Mesh Mesh, int Surface, Material? Material)>();
            if (node is MeshInstance3D ownMesh && ownMesh.Mesh is not null)
            {
                for (var surface = 0; surface < ownMesh.Mesh.GetSurfaceCount(); surface++)
                {
                    surfaceList.Add((ownMesh.Mesh, surface, ownMesh.GetActiveMaterial(surface)));
                }
            }

            foreach (Node child in node.GetChildren())
            {
                if (child is MeshInstance3D mergedMesh &&
                    mergedMesh.Name.ToString().EndsWith("_Merged", StringComparison.Ordinal) &&
                    mergedMesh.Mesh is not null)
                {
                    for (var surface = 0; surface < mergedMesh.Mesh.GetSurfaceCount(); surface++)
                    {
                        surfaceList.Add((mergedMesh.Mesh, surface, mergedMesh.GetActiveMaterial(surface)));
                    }
                }
            }

            var index = rawGroups.Count;
            var groupName = node.Name.ToString();
            if (!groupByName.ContainsKey(groupName))
            {
                groupByName[groupName] = index;
            }

            rawGroups.Add((index, parentGroup, groupName, node.Transform, surfaceList));
            foreach (Node child in node.GetChildren())
            {
                if (child is not Node3D childNode)
                {
                    continue;
                }

                if (child is MeshInstance3D meshChild &&
                    meshChild.Name.ToString().EndsWith("_Merged", StringComparison.Ordinal))
                {
                    continue;
                }

                VisitRaw(childNode, index);
            }
        }

        VisitRaw(templateRoot, -1);

        var groups = new List<BatchGroupTemplate>(rawGroups.Count);
        if (emissiveStyle != BatchMaterials.EmissiveStyleResource &&
            TryBuildUnifiedGroups(rawGroups, groups, emissiveStyle))
        {
            // Groups built with a single unified surface per rigid transform group.
        }
        else
        {
            groups.Clear();
            foreach (var raw in rawGroups)
            {
                var restSurfaces = new List<(Mesh Mesh, int Surface, Material? Material)>();
                var ownerSurfaces = new List<(Mesh Mesh, int Surface, Color Params)>();
                foreach (var entry in raw.Surfaces)
                {
                    var material = entry.Material;
                    var name = material?.ResourceName ?? string.Empty;
                    if (name is "OwnerPrimary" or "OwnerSecondary" or "OwnerAccent")
                    {
                        var mode = name == "OwnerPrimary" ? 0f : name == "OwnerSecondary" ? 1f : 2f;
                        var standard = material as StandardMaterial3D;
                        ownerSurfaces.Add((entry.Mesh, entry.Surface, new Color(
                            mode * 0.5f,
                            standard?.Roughness ?? 0.68f,
                            standard?.Metallic ?? 0f,
                            standard?.MetallicSpecular ?? 0.5f)));
                    }
                    else if (material is StandardMaterial3D standard && IsPulsingEmissive(standard))
                    {
                        restSurfaces.Add((entry.Mesh, entry.Surface, BatchMaterials.Emissive(standard, emissiveStyle)));
                    }
                    else
                    {
                        restSurfaces.Add((entry.Mesh, entry.Surface, material));
                    }
                }

                groups.Add(new BatchGroupTemplate(
                    raw.Index,
                    raw.Parent,
                    raw.Name,
                    raw.RestLocal,
                    BuildGroupMesh(restSurfaces, ownerSurfaces)));
            }
        }

        var restRoot = new FastTransform[groups.Count];
        for (var i = 0; i < groups.Count; i++)
        {
            var group = groups[i];
            var local = FastTransform.FromGodot(group.RestLocal);
            restRoot[i] = group.ParentIndex >= 0
                ? FastTransform.Multiply(restRoot[group.ParentIndex], local)
                : local;
        }

        var clips = new Dictionary<string, BatchClipTemplate>(StringComparer.Ordinal);
        var player = FindAnimationPlayer(templateRoot);
        if (player is not null)
        {
            foreach (var clipName in new[] { "idle", "move", "attack", "cast", "death" })
            {
                if (!player.HasAnimation(clipName))
                {
                    if (requireAllClips)
                    {
                        return null;
                    }

                    continue;
                }

                var animation = player.GetAnimation(clipName);
                if (animation is null)
                {
                    if (requireAllClips)
                    {
                        return null;
                    }

                    continue;
                }

                var tracks = new GroupTrackSet?[groups.Count];
                for (var track = 0; track < animation.GetTrackCount(); track++)
                {
                    var path = animation.TrackGetPath(track).ToString();
                    var colon = path.IndexOf(':');
                    if (colon >= 0)
                    {
                        path = path[..colon];
                    }

                    var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length == 0)
                    {
                        continue;
                    }

                    if (!groupByName.TryGetValue(parts[^1], out var groupIndex))
                    {
                        continue;
                    }

                    var type = animation.TrackGetType(track);
                    var keyCount = animation.TrackGetKeyCount(track);
                    if (keyCount == 0)
                    {
                        continue;
                    }

                    var trackSet = tracks[groupIndex] ??= new GroupTrackSet();
                    var times = new float[keyCount];
                    for (var key = 0; key < keyCount; key++)
                    {
                        times[key] = (float)animation.TrackGetKeyTime(track, key);
                    }

                    if (type == Animation.TrackType.Position3D)
                    {
                        var values = new Vector3[keyCount];
                        for (var key = 0; key < keyCount; key++)
                        {
                            values[key] = animation.TrackGetKeyValue(track, key).AsVector3();
                        }

                        trackSet.PositionTimes = times;
                        trackSet.Positions = values;
                    }
                    else if (type == Animation.TrackType.Rotation3D)
                    {
                        var values = new Quaternion[keyCount];
                        for (var key = 0; key < keyCount; key++)
                        {
                            values[key] = animation.TrackGetKeyValue(track, key).AsQuaternion();
                        }

                        trackSet.RotationTimes = times;
                        trackSet.Rotations = values;
                    }
                    else if (type == Animation.TrackType.Scale3D)
                    {
                        var values = new Vector3[keyCount];
                        for (var key = 0; key < keyCount; key++)
                        {
                            values[key] = animation.TrackGetKeyValue(track, key).AsVector3();
                        }

                        trackSet.ScaleTimes = times;
                        trackSet.Scales = values;
                    }
                }

                clips[clipName] = BuildClip(
                    clipName,
                    (float)animation.Length,
                    !string.Equals(clipName, "death", StringComparison.Ordinal),
                    tracks,
                    groups);
            }
        }
        else if (requireAllClips)
        {
            return null;
        }

        if (groups.Count == 0)
        {
            return null;
        }

        return new BatchModelTemplate
        {
            Groups = groups,
            GroupByName = groupByName,
            Clips = clips,
            RestRootTransforms = restRoot
        };
    }

    private static bool TryBuildUnifiedGroups(
        List<(int Index, int Parent, string Name, Transform3D RestLocal, List<(Mesh Mesh, int Surface, Material? Material)> Surfaces)> rawGroups,
        List<BatchGroupTemplate> output,
        int emissiveStyle)
    {
        Material? atlasMaterial = null;
        var ownerMaterials = new StandardMaterial3D?[3];
        var otherSlots = new Dictionary<ulong, int>();
        var otherStandard = new List<StandardMaterial3D?>();
        var otherRaw = new List<Material?>();

        foreach (var raw in rawGroups)
        {
            foreach (var entry in raw.Surfaces)
            {
                var material = entry.Material;
                var name = material?.ResourceName ?? string.Empty;
                if (name is "OwnerPrimary" or "OwnerSecondary" or "OwnerAccent")
                {
                    if (material is StandardMaterial3D standard)
                    {
                        ownerMaterials[name == "OwnerPrimary" ? 0 : name == "OwnerSecondary" ? 1 : 2] ??= standard;
                    }

                    continue;
                }

                if (material is StandardMaterial3D textured && textured.AlbedoTexture is not null)
                {
                    if (atlasMaterial is not null && !ReferenceEquals(atlasMaterial, material))
                    {
                        return false;
                    }

                    atlasMaterial = material;
                    continue;
                }

                if (material is null)
                {
                    continue;
                }

                var id = material.GetInstanceId();
                if (otherSlots.ContainsKey(id))
                {
                    continue;
                }

                if (otherRaw.Count >= 12)
                {
                    return false;
                }

                otherSlots[id] = 4 + otherRaw.Count;
                otherRaw.Add(material);
                otherStandard.Add(material as StandardMaterial3D);
            }
        }

        var palette = new UnifiedPalette();
        if (atlasMaterial is StandardMaterial3D pbrStandard)
        {
            palette.AtlasTexture = pbrStandard.AlbedoTexture;
            palette.AtlasTint = pbrStandard.AlbedoColor;
            palette.Pbr[0] = new Vector4(
                pbrStandard.Roughness,
                pbrStandard.Metallic,
                pbrStandard.MetallicSpecular,
                0f);
        }
        else
        {
            palette.Pbr[0] = new Vector4(0.85f, 0f, 0.5f, 0f);
        }

        for (var i = 0; i < 3; i++)
        {
            var source = ownerMaterials[i];
            palette.Pbr[1 + i] = new Vector4(
                source?.Roughness ?? 0.68f,
                source?.Metallic ?? 0f,
                source?.MetallicSpecular ?? 0.5f,
                0f);
        }

        for (var i = 0; i < otherRaw.Count; i++)
        {
            var slot = 4 + i;
            var source = otherStandard[i];
            if (source is null)
            {
                palette.Albedo[slot] = Vector3.One;
                palette.Pbr[slot] = new Vector4(0.85f, 0f, 0.5f, 0f);
                continue;
            }

            palette.Albedo[slot] = ToLinearVector(source.AlbedoColor);
            palette.Emission[slot] = IsPulsingEmissive(source)
                ? ToLinearVector(source.Emission) * MathF.Max(0.25f, source.EmissionEnergyMultiplier)
                : Vector3.Zero;
            palette.Pbr[slot] = new Vector4(source.Roughness, source.Metallic, source.MetallicSpecular, 0f);
        }

        palette.Build(emissiveStyle);
        foreach (var raw in rawGroups)
        {
            var mesh = MergeUnifiedSurfaces(raw.Surfaces, palette, atlasMaterial, otherSlots);
            output.Add(new BatchGroupTemplate(raw.Index, raw.Parent, raw.Name, raw.RestLocal, mesh));
        }

        return true;
    }

    private static Vector3 ToLinearVector(Color color) => new(
        SrgbToLinear(color.R),
        SrgbToLinear(color.G),
        SrgbToLinear(color.B));

    private static float SrgbToLinear(float value) => value <= 0.04045f
        ? value / 12.92f
        : MathF.Pow((value + 0.055f) / 1.055f, 2.4f);

    private static ArrayMesh? MergeUnifiedSurfaces(
        List<(Mesh Mesh, int Surface, Material? Material)> surfaces,
        UnifiedPalette palette,
        Material? atlasMaterial,
        Dictionary<ulong, int> otherSlots)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var colors = new List<Color>();
        var indices = new List<int>();
        foreach (var (source, surface, material) in surfaces)
        {
            if (source.GetSurfaceCount() <= surface)
            {
                continue;
            }

            var arrays = source.SurfaceGetArrays(surface);
            var v = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            if (v.Length == 0)
            {
                continue;
            }

            var name = material?.ResourceName ?? string.Empty;
            var slot = 0;
            if (name == "OwnerPrimary")
            {
                slot = 1;
            }
            else if (name == "OwnerSecondary")
            {
                slot = 2;
            }
            else if (name == "OwnerAccent")
            {
                slot = 3;
            }
            else if (material is StandardMaterial3D standard && standard.AlbedoTexture is not null)
            {
                slot = 0;
            }
            else if (material is not null)
            {
                if (!otherSlots.TryGetValue(material.GetInstanceId(), out slot))
                {
                    return null;
                }
            }

            var n = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            var srcIndices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            var vertexColor = new Color(slot / 16f, 0f, 0f, 1f);
            var baseVertex = vertices.Count;
            for (var i = 0; i < v.Length; i++)
            {
                vertices.Add(v[i]);
                normals.Add(i < n.Length ? n[i] : Vector3.Up);
                uvs.Add(i < uv.Length ? uv[i] : Vector2.Zero);
                colors.Add(vertexColor);
            }

            if (srcIndices.Length >= 3)
            {
                for (var i = 0; i < srcIndices.Length; i++)
                {
                    indices.Add(baseVertex + srcIndices[i]);
                }
            }
            else
            {
                for (var i = 0; i < v.Length; i++)
                {
                    indices.Add(baseVertex + i);
                }
            }
        }

        if (vertices.Count == 0)
        {
            return null;
        }

        var output = new Godot.Collections.Array();
        output.Resize((int)Mesh.ArrayType.Max);
        output[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        output[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        output[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        output[(int)Mesh.ArrayType.Color] = colors.ToArray();
        output[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, output);
        mesh.SurfaceSetMaterial(0, palette.Material);
        return mesh;
    }

    private static bool IsPulsingEmissive(StandardMaterial3D material)
    {
        if (!material.EmissionEnabled || material.ResourceName.StartsWith("Owner", StringComparison.Ordinal))
        {
            return false;
        }

        var emission = material.Emission;
        return emission.R + emission.G + emission.B > 0.01f;
    }

    private static BatchClipTemplate BuildClip(
        string name,
        float length,
        bool loop,
        GroupTrackSet?[] tracks,
        List<BatchGroupTemplate> groups)
    {
        var groupCount = groups.Count;
        var timeList = new List<float>();
        void AddTimes(float[]? times)
        {
            if (times is not null)
            {
                for (var i = 0; i < times.Length; i++)
                {
                    timeList.Add(times[i]);
                }
            }
        }

        foreach (var track in tracks)
        {
            if (track is null)
            {
                continue;
            }

            AddTimes(track.PositionTimes);
            AddTimes(track.RotationTimes);
            AddTimes(track.ScaleTimes);
        }

        timeList.Sort();
        var frameTimes = new List<float>(timeList.Count);
        for (var i = 0; i < timeList.Count; i++)
        {
            if (frameTimes.Count == 0 || MathF.Abs(timeList[i] - frameTimes[^1]) > 1e-4f)
            {
                frameTimes.Add(timeList[i]);
            }
        }

        if (frameTimes.Count == 0)
        {
            frameTimes.Add(0f);
        }

        var frameCount = frameTimes.Count;
        var firstTime = frameTimes[0];
        var step = frameCount > 1 ? frameTimes[1] - frameTimes[0] : 0f;
        var uniformGrid = frameCount <= 1 || step > 1e-5f;
        if (uniformGrid)
        {
            for (var i = 2; i < frameCount; i++)
            {
                if (MathF.Abs((frameTimes[i] - frameTimes[i - 1]) - step) > 1e-4f)
                {
                    uniformGrid = false;
                    break;
                }
            }
        }

        var frameModelTransforms = new FastTransform[frameCount * groupCount];
        for (var frame = 0; frame < frameCount; frame++)
        {
            var time = frameTimes[frame];
            for (var g = 0; g < groupCount; g++)
            {
                var group = groups[g];
                var p = group.RestPosition;
                var r = group.RestRotation;
                var s = group.RestScale;
                var trackSet = tracks[g];
                if (trackSet is not null)
                {
                    if (trackSet.PositionTimes is { } posTimes && trackSet.Positions is { } posValues)
                    {
                        p = SampleVector3At(posTimes, posValues, time);
                    }

                    if (trackSet.RotationTimes is { } rotTimes && trackSet.Rotations is { } rotValues)
                    {
                        r = SampleRotationAt(rotTimes, rotValues, time);
                    }

                    if (trackSet.ScaleTimes is { } scaleTimes && trackSet.Scales is { } scaleValues)
                    {
                        s = SampleVector3At(scaleTimes, scaleValues, time);
                    }
                }

                var local = FastTransform.FromGodot(new Transform3D(new Basis(r).Scaled(s), p));
                var offset = frame * groupCount + g;
                frameModelTransforms[offset] = group.ParentIndex >= 0
                    ? FastTransform.Multiply(frameModelTransforms[frame * groupCount + group.ParentIndex], local)
                    : local;
            }
        }

        var animated = new bool[groupCount];
        for (var g = 0; g < groupCount; g++)
        {
            animated[g] = tracks[g] is not null;
        }

        for (var g = 0; g < groupCount; g++)
        {
            var parent = groups[g].ParentIndex;
            if (parent >= 0 && animated[parent])
            {
                animated[g] = true;
            }
        }

        return new BatchClipTemplate(
            name,
            MathF.Max(0.0001f, length),
            loop,
            groupCount,
            frameCount,
            frameTimes.ToArray(),
            uniformGrid,
            firstTime,
            step > 1e-6f ? 1f / step : 0f,
            frameModelTransforms,
            animated);
    }

    private static Vector3 SampleVector3At(float[] times, Vector3[] values, float time)
    {
        var (i0, i1, t) = FindRawSegment(times, time);
        return values[i0] + (values[i1] - values[i0]) * t;
    }

    private static Quaternion SampleRotationAt(float[] times, Quaternion[] values, float time)
    {
        var (i0, i1, t) = FindRawSegment(times, time);
        return Nlerp(values[i0], values[i1], t);
    }

    private static (int I0, int I1, float T) FindRawSegment(float[] times, float time)
    {
        var count = times.Length;
        if (count <= 1)
        {
            return (0, 0, 0f);
        }

        if (time <= times[0])
        {
            return (0, 0, 0f);
        }

        if (time >= times[count - 1])
        {
            return (count - 1, count - 1, 0f);
        }

        var lo = 0;
        var hi = count - 1;
        while (hi - lo > 1)
        {
            var mid = (lo + hi) >> 1;
            if (times[mid] <= time)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }

        var span = times[hi] - times[lo];
        return (lo, hi, span > 1e-7f ? (time - times[lo]) / span : 0f);
    }

    private static ArrayMesh? BuildGroupMesh(
        List<(Mesh Mesh, int Surface, Material? Material)> restSurfaces,
        List<(Mesh Mesh, int Surface, Color Params)> ownerSurfaces)
    {
        if (restSurfaces.Count == 0 && ownerSurfaces.Count == 0)
        {
            return null;
        }

        var mesh = new ArrayMesh();
        foreach (var (source, surface, material) in restSurfaces)
        {
            if (source.GetSurfaceCount() <= surface)
            {
                continue;
            }

            if (source is ArrayMesh arraySource &&
                arraySource.SurfaceGetPrimitiveType(surface) != Mesh.PrimitiveType.Triangles)
            {
                continue;
            }

            var arrays = source.SurfaceGetArrays(surface);
            if (arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length == 0)
            {
                continue;
            }

            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            var added = mesh.GetSurfaceCount() - 1;
            mesh.SurfaceSetMaterial(added, material);
        }

        if (ownerSurfaces.Count > 0)
        {
            var ownerArrays = MergeOwnerSurfaces(ownerSurfaces);
            if (ownerArrays is not null)
            {
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, ownerArrays);
                var added = mesh.GetSurfaceCount() - 1;
                mesh.SurfaceSetMaterial(added, BatchMaterials.OwnerCombined());
            }
        }

        return mesh.GetSurfaceCount() > 0 ? mesh : null;
    }

    private static Godot.Collections.Array? MergeOwnerSurfaces(List<(Mesh Mesh, int Surface, Color Params)> surfaces)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var colors = new List<Color>();
        var indices = new List<int>();
        var hasUvs = false;
        foreach (var (source, surface, parameters) in surfaces)
        {
            if (source.GetSurfaceCount() <= surface)
            {
                continue;
            }

            var arrays = source.SurfaceGetArrays(surface);
            var v = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            if (v.Length == 0)
            {
                continue;
            }

            var n = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            var srcIndices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            var surfaceHasUvs = uv.Length == v.Length;
            if (surfaceHasUvs && !hasUvs)
            {
                for (var i = 0; i < vertices.Count; i++)
                {
                    uvs.Add(Vector2.Zero);
                }

                hasUvs = true;
            }

            var baseVertex = vertices.Count;
            for (var i = 0; i < v.Length; i++)
            {
                vertices.Add(v[i]);
                normals.Add(i < n.Length ? n[i] : Vector3.Up);
                colors.Add(parameters);
                if (hasUvs)
                {
                    uvs.Add(surfaceHasUvs ? uv[i] : Vector2.Zero);
                }
            }

            if (srcIndices.Length >= 3)
            {
                for (var i = 0; i < srcIndices.Length; i++)
                {
                    indices.Add(baseVertex + srcIndices[i]);
                }
            }
            else
            {
                for (var i = 0; i < v.Length; i++)
                {
                    indices.Add(baseVertex + i);
                }
            }
        }

        if (vertices.Count == 0)
        {
            return null;
        }

        var output = new Godot.Collections.Array();
        output.Resize((int)Mesh.ArrayType.Max);
        output[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        output[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        output[(int)Mesh.ArrayType.Color] = colors.ToArray();
        if (hasUvs)
        {
            output[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        }

        output[(int)Mesh.ArrayType.Index] = indices.ToArray();
        return output;
    }

    private static AnimationPlayer? FindAnimationPlayer(Node node)
    {
        if (node is AnimationPlayer player)
        {
            return player;
        }

        foreach (Node child in node.GetChildren())
        {
            var found = FindAnimationPlayer(child);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    public bool TryGetGroup(string name, out int index) => GroupByName.TryGetValue(name, out index);

    public static Quaternion Nlerp(Quaternion a, Quaternion b, float t)
    {
        var dot = a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W;
        if (dot < 0f)
        {
            b = new Quaternion(-b.X, -b.Y, -b.Z, -b.W);
        }

        var inv = 1f - t;
        var x = a.X * inv + b.X * t;
        var y = a.Y * inv + b.Y * t;
        var z = a.Z * inv + b.Z * t;
        var w = a.W * inv + b.W * t;
        var lengthSquared = x * x + y * y + z * z + w * w;
        if (lengthSquared <= 1e-12f)
        {
            return a;
        }

        var invLength = 1f / MathF.Sqrt(lengthSquared);
        return new Quaternion(x * invLength, y * invLength, z * invLength, w * invLength);
    }

    public static FastTransform SampleModelTransform(
        BatchClipTemplate clip,
        int group,
        float time)
    {
        int i0;
        int i1;
        var alpha = 0f;
        if (clip.UniformGrid)
        {
            if (clip.FrameCount <= 1)
            {
                i0 = i1 = 0;
            }
            else
            {
                var scaled = (time - clip.FirstTime) * clip.InvStep;
                if (scaled <= 0f)
                {
                    i0 = i1 = 0;
                }
                else if (scaled >= clip.FrameCount - 1)
                {
                    i0 = i1 = clip.FrameCount - 1;
                }
                else
                {
                    i0 = (int)scaled;
                    i1 = i0 + 1;
                    alpha = scaled - i0;
                }
            }
        }
        else
        {
            var times = clip.FrameTimes;
            if (clip.FrameCount <= 1 || time <= times[0])
            {
                i0 = i1 = 0;
            }
            else if (time >= times[clip.FrameCount - 1])
            {
                i0 = i1 = clip.FrameCount - 1;
            }
            else
            {
                var lo = 0;
                var hi = clip.FrameCount - 1;
                while (hi - lo > 1)
                {
                    var mid = (lo + hi) >> 1;
                    if (times[mid] <= time)
                    {
                        lo = mid;
                    }
                    else
                    {
                        hi = mid;
                    }
                }

                i0 = lo;
                i1 = hi;
                var span = times[hi] - times[lo];
                alpha = span > 1e-7f ? (time - times[lo]) / span : 0f;
            }
        }

        var groupCount = clip.GroupCount;
        var offset0 = i0 * groupCount + group;
        if (i1 == i0 || alpha <= 0f)
        {
            return clip.FrameModelTransforms[offset0];
        }

        var offset1 = i1 * groupCount + group;
        return FastTransform.Lerp(clip.FrameModelTransforms[offset0], clip.FrameModelTransforms[offset1], alpha);
    }

}

internal sealed class UnifiedPalette
{
    public Texture2D? AtlasTexture;
    public Color AtlasTint = Colors.White;
    public readonly Vector3[] Albedo = new Vector3[16];
    public readonly Vector3[] Emission = new Vector3[16];
    public readonly Vector4[] Pbr = new Vector4[16];
    public ShaderMaterial Material { get; private set; } = null!;

    public void Build(int pulseStyle)
    {
        Material = BatchMaterials.CreateUnified(this, pulseStyle);
    }
}

internal sealed class BatchGroupTemplate
{
    public BatchGroupTemplate(
        int index,
        int parentIndex,
        string name,
        Transform3D restLocal,
        ArrayMesh? mesh)
    {
        Index = index;
        ParentIndex = parentIndex;
        Name = name;
        RestLocal = restLocal;
        RestMesh = mesh;
        RestRotation = restLocal.Basis.GetRotationQuaternion();
        RestScale = restLocal.Basis.Scale;
        RestPosition = restLocal.Origin;
    }

    public int Index { get; }
    public int ParentIndex { get; }
    public string Name { get; }
    public Transform3D RestLocal { get; }
    public Vector3 RestPosition { get; }
    public Quaternion RestRotation { get; }
    public Vector3 RestScale { get; }
    public ArrayMesh? RestMesh { get; }
    public bool HasMesh => RestMesh is not null;
}

internal sealed class BatchClipTemplate
{
    public BatchClipTemplate(
        string name,
        float length,
        bool loop,
        int groupCount,
        int frameCount,
        float[] frameTimes,
        bool uniformGrid,
        float firstTime,
        float invStep,
        FastTransform[] frameModelTransforms,
        bool[] groupAnimated)
    {
        Name = name;
        Length = length;
        Loop = loop;
        GroupCount = groupCount;
        FrameCount = frameCount;
        FrameTimes = frameTimes;
        UniformGrid = uniformGrid;
        FirstTime = firstTime;
        InvStep = invStep;
        FrameModelTransforms = frameModelTransforms;
        GroupAnimated = groupAnimated;
    }

    public string Name { get; }
    public float Length { get; }
    public bool Loop { get; }
    public int GroupCount { get; }
    public int FrameCount { get; }
    public float[] FrameTimes { get; }
    public bool UniformGrid { get; }
    public float FirstTime { get; }
    public float InvStep { get; }
    public FastTransform[] FrameModelTransforms { get; }
    public bool[] GroupAnimated { get; }
}

internal sealed class GroupTrackSet
{
    public float[]? PositionTimes;
    public Vector3[]? Positions;
    public float[]? RotationTimes;
    public Quaternion[]? Rotations;
    public float[]? ScaleTimes;
    public Vector3[]? Scales;
}

/// <summary>
/// Shared batch materials: owner-tinted PBR surfaces read the per-instance owner colour
/// from MultiMesh custom data, while pulsing emissive surfaces reproduce the previous
/// per-instance StandardMaterial3D pulse using INSTANCE_CUSTOM phase data. All other
/// materials keep their exact imported StandardMaterial3D instance.
/// </summary>
internal static class BatchMaterials
{
    private static Shader? _ownerShader;
    private static Shader? _unifiedShader;
    private static Shader? _ownerCombinedShader;
    private static ShaderMaterial? _ownerCombinedMaterial;
    private static Shader? _emissiveShader;
    private static readonly Dictionary<(ulong MaterialId, int Mode), ShaderMaterial> OwnerCache = new();
    private static readonly Dictionary<(ulong MaterialId, int Style), ShaderMaterial> EmissiveCache = new();

    private const string OwnerTintCode = """
        shader_type spatial;
        render_mode cull_disabled;

        uniform float roughness : hint_range(0.0, 1.0) = 0.68;
        uniform float metallic : hint_range(0.0, 1.0) = 0.0;
        uniform float specular : hint_range(0.0, 1.0) = 0.5;
        uniform int owner_mode = 0;

        varying vec3 v_owner;

        vec3 srgb_to_linear(vec3 c) {
            vec3 low = c / 12.92;
            vec3 high = pow((c + 0.055) / 1.055, vec3(2.4));
            return mix(high, low, step(c, vec3(0.04045)));
        }

        void vertex() {
            v_owner = INSTANCE_CUSTOM.rgb;
        }

        void fragment() {
            vec3 c = v_owner;
            if (owner_mode == 1) {
                c *= 0.72;
            } else if (owner_mode == 2) {
                c = c + (vec3(1.0) - c) * 0.38;
            }
            ALBEDO = srgb_to_linear(c);
            ROUGHNESS = roughness;
            METALLIC = metallic;
            SPECULAR = specular;
        }
        """;

    private const string OwnerCombinedCode = """
        shader_type spatial;
        render_mode cull_disabled;

        varying vec3 v_owner;
        varying vec4 v_params;

        vec3 srgb_to_linear(vec3 c) {
            vec3 low = c / 12.92;
            vec3 high = pow((c + 0.055) / 1.055, vec3(2.4));
            return mix(high, low, step(c, vec3(0.04045)));
        }

        void vertex() {
            v_owner = INSTANCE_CUSTOM.rgb;
            v_params = COLOR;
        }

        void fragment() {
            float mode = v_params.r * 2.0;
            vec3 c = v_owner;
            if (mode > 0.5 && mode < 1.5) {
                c *= 0.72;
            } else if (mode >= 1.5) {
                c = c + (vec3(1.0) - c) * 0.38;
            }
            ALBEDO = srgb_to_linear(c);
            ROUGHNESS = v_params.g;
            METALLIC = v_params.b;
            SPECULAR = v_params.a;
        }
        """;

    private const string UnifiedCode = """
        shader_type spatial;
        render_mode cull_disabled;

        uniform sampler2D atlas_tex : source_color, filter_linear_mipmap, repeat_enable;
        uniform vec4 atlas_tint : source_color = vec4(1.0, 1.0, 1.0, 1.0);
        uniform vec3 mat_albedo[16];
        uniform vec3 mat_emission[16];
        uniform vec4 mat_pbr[16];
        uniform float pulse_speed = 2.6;
        uniform float pulse_base = 0.78;
        uniform float pulse_amplitude = 0.42;
        uniform int pulse_style = 1;

        varying vec4 v_custom;
        varying float v_mat;

        vec3 srgb_to_linear(vec3 c) {
            vec3 low = c / 12.92;
            vec3 high = pow((c + 0.055) / 1.055, vec3(2.4));
            return mix(high, low, step(c, vec3(0.04045)));
        }

        void vertex() {
            v_custom = INSTANCE_CUSTOM;
            v_mat = COLOR.r * 16.0;
        }

        void fragment() {
            int idx = int(v_mat + 0.5);
            vec3 albedo;
            if (idx == 0) {
                albedo = texture(atlas_tex, UV).rgb * atlas_tint.rgb;
            } else if (idx >= 1 && idx <= 3) {
                vec3 c = v_custom.rgb;
                if (idx == 2) {
                    c *= 0.72;
                } else if (idx == 3) {
                    c = c + (vec3(1.0) - c) * 0.38;
                }
                albedo = srgb_to_linear(c);
            } else {
                albedo = mat_albedo[idx];
            }
            vec4 pbr = mat_pbr[idx];
            ALBEDO = albedo;
            ROUGHNESS = pbr.x;
            METALLIC = pbr.y;
            SPECULAR = pbr.z;

            float pulse_value = v_custom.w;
            float boost = 1.0;
            if (pulse_style == 1) {
                float attacking = step(500.0, pulse_value);
                pulse_value -= attacking * 1000.0;
                boost = mix(1.0, 1.18, attacking);
            }
            float pulse = pulse_base + pulse_amplitude * (0.5 + 0.5 * sin(TIME * pulse_speed + pulse_value));
            EMISSION = mat_emission[idx] * boost * pulse;
        }
        """;

    private const string EmissiveCode = """
        shader_type spatial;
        render_mode cull_disabled;

        uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_enable;
        uniform bool use_albedo_tex = false;
        uniform vec4 albedo_color : source_color = vec4(1.0, 1.0, 1.0, 1.0);
        uniform vec3 emission_color : source_color = vec3(0.0, 0.0, 0.0);
        uniform float base_emission = 1.0;
        uniform float roughness : hint_range(0.0, 1.0) = 0.5;
        uniform float metallic : hint_range(0.0, 1.0) = 0.0;
        uniform float specular : hint_range(0.0, 1.0) = 0.5;
        uniform float pulse_speed = 2.6;
        uniform float pulse_base = 0.78;
        uniform float pulse_amplitude = 0.42;
        uniform int pulse_style = 0;

        varying float v_pulse;

        void vertex() {
            v_pulse = INSTANCE_CUSTOM.w;
        }

        void fragment() {
            vec4 tint = albedo_color;
            if (use_albedo_tex) {
                tint *= texture(albedo_tex, UV);
            }
            float pulse_value = v_pulse;
            float boost = 1.0;
            if (pulse_style == 1) {
                float attacking = step(500.0, pulse_value);
                pulse_value -= attacking * 1000.0;
                boost = mix(1.0, 1.18, attacking);
            }
            float pulse = pulse_base + pulse_amplitude * (0.5 + 0.5 * sin(TIME * pulse_speed + pulse_value));
            ALBEDO = tint.rgb;
            ROUGHNESS = roughness;
            METALLIC = metallic;
            SPECULAR = specular;
            EMISSION = emission_color * base_emission * boost * pulse;
        }
        """;

    public const int EmissiveStyleResource = 0;
    public const int EmissiveStyleUnit = 1;
    public const int EmissiveStyleBuilding = 2;

    public static void ResetCaches()
    {
        OwnerCache.Clear();
        EmissiveCache.Clear();
        _ownerCombinedMaterial = null;
    }

    public static ShaderMaterial CreateUnified(UnifiedPalette palette, int pulseStyle)
    {
        _unifiedShader ??= new Shader { Code = UnifiedCode };
        var material = new ShaderMaterial { Shader = _unifiedShader };
        if (palette.AtlasTexture is not null)
        {
            material.SetShaderParameter("atlas_tex", palette.AtlasTexture);
        }

        material.SetShaderParameter("atlas_tint", palette.AtlasTint);
        material.SetShaderParameter("mat_albedo", palette.Albedo);
        material.SetShaderParameter("mat_emission", palette.Emission);
        material.SetShaderParameter("mat_pbr", palette.Pbr);
        if (pulseStyle == EmissiveStyleBuilding)
        {
            material.SetShaderParameter("pulse_speed", 2.3f);
            material.SetShaderParameter("pulse_base", 0.78f);
            material.SetShaderParameter("pulse_amplitude", 0.42f);
        }
        else
        {
            material.SetShaderParameter("pulse_speed", 2.6f);
            material.SetShaderParameter("pulse_base", 0.78f);
            material.SetShaderParameter("pulse_amplitude", 0.42f);
        }

        material.SetShaderParameter("pulse_style", pulseStyle == EmissiveStyleUnit ? 1 : 0);
        return material;
    }

    public static ShaderMaterial OwnerCombined()
    {
        if (_ownerCombinedMaterial is not null)
        {
            return _ownerCombinedMaterial;
        }

        _ownerCombinedShader ??= new Shader { Code = OwnerCombinedCode };
        _ownerCombinedMaterial = new ShaderMaterial { Shader = _ownerCombinedShader };
        return _ownerCombinedMaterial;
    }

    public static ShaderMaterial Owner(Material sourceMaterial, int mode)
    {
        var key = (sourceMaterial.GetInstanceId(), mode);
        if (OwnerCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        _ownerShader ??= new Shader { Code = OwnerTintCode };
        var standard = sourceMaterial as StandardMaterial3D;
        var material = new ShaderMaterial { Shader = _ownerShader };
        material.SetShaderParameter("roughness", standard?.Roughness ?? 0.68f);
        material.SetShaderParameter("metallic", standard?.Metallic ?? 0f);
        material.SetShaderParameter("specular", standard?.MetallicSpecular ?? 0.5f);
        material.SetShaderParameter("owner_mode", mode);
        OwnerCache[key] = material;
        return material;
    }

    public static ShaderMaterial Emissive(StandardMaterial3D source, int style = EmissiveStyleUnit)
    {
        var key = (source.GetInstanceId(), style);
        if (EmissiveCache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        _emissiveShader ??= new Shader { Code = EmissiveCode };
        var material = new ShaderMaterial { Shader = _emissiveShader };
        material.SetShaderParameter("albedo_tex", source.AlbedoTexture);
        material.SetShaderParameter("use_albedo_tex", source.AlbedoTexture is not null);
        material.SetShaderParameter("albedo_color", source.AlbedoColor);
        material.SetShaderParameter("emission_color", source.Emission);
        material.SetShaderParameter("base_emission", MathF.Max(0.25f, source.EmissionEnergyMultiplier));
        material.SetShaderParameter("roughness", source.Roughness);
        material.SetShaderParameter("metallic", source.Metallic);
        material.SetShaderParameter("specular", source.MetallicSpecular);
        material.SetShaderParameter("pulse_style", style);
        if (style == EmissiveStyleUnit)
        {
            material.SetShaderParameter("pulse_speed", 2.6f);
            material.SetShaderParameter("pulse_base", 0.78f);
            material.SetShaderParameter("pulse_amplitude", 0.42f);
        }
        else
        {
            material.SetShaderParameter("pulse_speed", 2.2f);
            material.SetShaderParameter("pulse_base", 0.78f);
            material.SetShaderParameter("pulse_amplitude", 0.40f);
        }

        EmissiveCache[key] = material;
        return material;
    }
}


internal enum BatchSurfaceKind
{
    Rest = 0,
    OwnerPrimary = 1,
    OwnerSecondary = 2,
    OwnerAccent = 3
}

internal sealed class BatchMultiMeshEntry
{
    public required BatchGroupTemplate Group { get; init; }
    public required BatchSurfaceKind Kind { get; init; }
    public required Mesh Mesh { get; init; }
    public required MultiMeshInstance3D Node { get; init; }
    public required MultiMesh MultiMesh { get; set; }
    public bool NeedsCustomData { get; init; }
    public Vector3[]? TransformBuffer { get; set; }
}

/// <summary>
/// One set of MultiMeshInstance3D objects for a model type. Each entry covers one
/// transform group and material family, so every instance of the model type costs a
/// few tiny buffer writes instead of a node graph and dozens of draw calls.
/// </summary>
internal sealed class ModelMultiMeshSet
{
    private readonly Aabb _aabb;
    private readonly bool _castShadow;
    private readonly Node3D _parent;

    public ModelMultiMeshSet(
        BatchModelTemplate template,
        Node3D parent,
        string debugName,
        Aabb aabb,
        int initialCapacity,
        bool castShadow = true)
    {
        Template = template;
        _aabb = aabb;
        _castShadow = castShadow;
        _parent = parent;
        Capacity = 0;
        foreach (var group in template.Groups)
        {
            AddEntry(parent, debugName, group, group.RestMesh);
        }

        EnsureCapacity(initialCapacity);
    }

    public void AddExtraEntry(BatchGroupTemplate group, string name, ArrayMesh mesh, bool castShadow = true)
    {
        var multiMesh = CreateMultiMesh(mesh, Math.Max(1, Capacity));
        multiMesh.VisibleInstanceCount = Count;
        var instance = new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = multiMesh,
            CastShadow = castShadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
        };
        _parent.AddChild(instance);
        Entries.Add(new BatchMultiMeshEntry
        {
            Group = group,
            Kind = BatchSurfaceKind.Rest,
            Mesh = mesh,
            Node = instance,
            MultiMesh = multiMesh,
            NeedsCustomData = MeshNeedsCustomData(mesh)
        });
    }

    public BatchModelTemplate Template { get; }
    public List<BatchMultiMeshEntry> Entries { get; } = new();
    public int Capacity { get; private set; }
    public int Count { get; private set; }
    public bool Dirty { get; private set; }

    private static bool MeshNeedsCustomData(Mesh mesh)
    {
        for (var surface = 0; surface < mesh.GetSurfaceCount(); surface++)
        {
            if (mesh.SurfaceGetMaterial(surface) is ShaderMaterial)
            {
                return true;
            }
        }

        return false;
    }

    private void AddEntry(Node3D parent, string debugName, BatchGroupTemplate group, ArrayMesh? mesh)
    {
        if (mesh is null)
        {
            return;
        }

        var multiMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = false,
            UseCustomData = true,
            Mesh = mesh,
            InstanceCount = 0
        };
        var instance = new MultiMeshInstance3D
        {
            Name = $"{debugName}_{group.Name}",
            Multimesh = multiMesh,
            CastShadow = _castShadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
        };
        parent.AddChild(instance);
        Entries.Add(new BatchMultiMeshEntry
        {
            Group = group,
            Kind = BatchSurfaceKind.Rest,
            Mesh = mesh,
            Node = instance,
            MultiMesh = multiMesh,
            NeedsCustomData = MeshNeedsCustomData(mesh)
        });
    }

    private MultiMesh CreateMultiMesh(Mesh mesh, int capacity)
    {
        var multiMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = false,
            UseCustomData = true,
            Mesh = mesh,
            InstanceCount = Math.Max(1, capacity),
            VisibleInstanceCount = 0
        };
        multiMesh.CustomAabb = _aabb;
        return multiMesh;
    }

    public void EnsureCapacity(int capacity)
    {
        if (capacity <= Capacity)
        {
            return;
        }

        var newCapacity = Math.Max(capacity, Math.Max(8, Capacity * 2));
        foreach (var entry in Entries)
        {
            var multiMesh = CreateMultiMesh(entry.Mesh, newCapacity);
            multiMesh.VisibleInstanceCount = Count;
            entry.Node.Multimesh = multiMesh;
            entry.MultiMesh = multiMesh;
        }

        Capacity = newCapacity;
        Dirty = true;
    }

    public void SetCount(int count)
    {
        Count = Math.Clamp(count, 0, Capacity);
        foreach (var entry in Entries)
        {
            entry.MultiMesh.VisibleInstanceCount = Count;
        }
    }

    public void ClearDirty() => Dirty = false;

    public void SetAllTransforms(int slot, Transform3D[] transforms)
    {
        foreach (var entry in Entries)
        {
            entry.MultiMesh.SetInstanceTransform(slot, transforms[entry.Group.Index]);
        }
    }

    public void SetCustomData(int slot, Color custom)
    {
        foreach (var entry in Entries)
        {
            entry.MultiMesh.SetInstanceCustomData(slot, custom);
        }
    }
}


internal static class StaticMeshComposer
{
    public static ArrayMesh? Compose(
        IReadOnlyList<(PrimitiveMesh Mesh, Material? Material, Transform3D Transform)> parts)
    {
        if (parts.Count == 0)
        {
            return null;
        }

        var output = new ArrayMesh();
        foreach (var (primitive, material, transform) in parts)
        {
            if (primitive is null || primitive.GetSurfaceCount() == 0)
            {
                continue;
            }

            var source = primitive.SurfaceGetArrays(0);
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            for (var i = 0; i < (int)Mesh.ArrayType.Max; i++)
            {
                arrays[i] = source[i];
            }

            var vertices = source[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            if (vertices.Length == 0)
            {
                continue;
            }

            var basis = transform.Basis;
            var normalBasis = basis.Inverse().Transposed();
            var determinantNegative = basis.Determinant() < 0f;
            var transformedVertices = new Vector3[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                transformedVertices[i] = transform * vertices[i];
            }

            arrays[(int)Mesh.ArrayType.Vertex] = transformedVertices;
            var normals = source[(int)Mesh.ArrayType.Normal].AsVector3Array();
            if (normals.Length == vertices.Length)
            {
                var transformedNormals = new Vector3[normals.Length];
                for (var i = 0; i < normals.Length; i++)
                {
                    var normal = normalBasis * normals[i];
                    var lengthSquared = normal.LengthSquared();
                    transformedNormals[i] = lengthSquared > 1e-10f ? normal / MathF.Sqrt(lengthSquared) : Vector3.Up;
                }

                arrays[(int)Mesh.ArrayType.Normal] = transformedNormals;
            }

            var tangents = source[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
            if (tangents.Length == vertices.Length * 4)
            {
                var transformedTangents = new float[tangents.Length];
                for (var i = 0; i < vertices.Length; i++)
                {
                    var tangent = normalBasis * new Vector3(tangents[i * 4], tangents[i * 4 + 1], tangents[i * 4 + 2]);
                    var lengthSquared = tangent.LengthSquared();
                    if (lengthSquared > 1e-10f)
                    {
                        tangent /= MathF.Sqrt(lengthSquared);
                    }

                    transformedTangents[i * 4] = tangent.X;
                    transformedTangents[i * 4 + 1] = tangent.Y;
                    transformedTangents[i * 4 + 2] = tangent.Z;
                    transformedTangents[i * 4 + 3] = tangents[i * 4 + 3];
                }

                arrays[(int)Mesh.ArrayType.Tangent] = transformedTangents;
            }

            if (determinantNegative)
            {
                var indices = source[(int)Mesh.ArrayType.Index].AsInt32Array();
                if (indices.Length >= 3)
                {
                    for (var i = 0; i + 2 < indices.Length; i += 3)
                    {
                        (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
                    }

                    arrays[(int)Mesh.ArrayType.Index] = indices;
                }
            }

            output.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            var added = output.GetSurfaceCount() - 1;
            output.SurfaceSetMaterial(added, material);
        }

        return output.GetSurfaceCount() > 0 ? output : null;
    }
}


internal static class StaticMeshMerger
{
    private sealed class Bucket
    {
        public Material? Material;
        public readonly List<Vector3> Vertices = new();
        public readonly List<Vector3> Normals = new();
        public readonly List<Vector2> Uvs = new();
        public readonly List<Color> Colors = new();
        public readonly List<float> Tangents = new();
        public readonly List<int> Indices = new();
        public bool HasUvs;
        public bool HasColors;
        public bool HasTangents;
    }

    public static ArrayMesh? ComposeMergedByMaterial(
        IReadOnlyList<(PrimitiveMesh Mesh, Material? Material, Transform3D Transform)> parts)
    {
        if (parts.Count == 0)
        {
            return null;
        }

        var buckets = new Dictionary<ulong, Bucket>();
        var ordered = new List<Bucket>();
        foreach (var (primitive, material, transform) in parts)
        {
            if (primitive is null || primitive.GetSurfaceCount() == 0)
            {
                continue;
            }

            var arrays = primitive.SurfaceGetArrays(0);
            var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            if (vertices.Length == 0)
            {
                continue;
            }

            var key = material is null ? 0UL : material.GetInstanceId();
            if (!buckets.TryGetValue(key, out var bucket))
            {
                bucket = new Bucket { Material = material };
                buckets[key] = bucket;
                ordered.Add(bucket);
            }

            var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var uvs = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            var colors = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
            var tangents = arrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
            var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            var hasUvs = uvs.Length == vertices.Length;
            var hasColors = colors.Length == vertices.Length;
            var hasTangents = tangents.Length == vertices.Length * 4;

            var existing = bucket.Vertices.Count;
            if (hasUvs && !bucket.HasUvs)
            {
                bucket.Uvs.Clear();
                for (var i = 0; i < existing; i++) bucket.Uvs.Add(Vector2.Zero);
                bucket.HasUvs = true;
            }
            if (hasColors && !bucket.HasColors)
            {
                bucket.Colors.Clear();
                for (var i = 0; i < existing; i++) bucket.Colors.Add(Colors.White);
                bucket.HasColors = true;
            }
            if (hasTangents && !bucket.HasTangents)
            {
                bucket.Tangents.Clear();
                for (var i = 0; i < existing; i++)
                {
                    bucket.Tangents.Add(1f);
                    bucket.Tangents.Add(0f);
                    bucket.Tangents.Add(0f);
                    bucket.Tangents.Add(1f);
                }
                bucket.HasTangents = true;
            }

            var basis = transform.Basis;
            var normalBasis = basis.Inverse().Transposed();
            var determinantNegative = basis.Determinant() < 0f;
            var baseVertex = bucket.Vertices.Count;
            for (var i = 0; i < vertices.Length; i++)
            {
                bucket.Vertices.Add(transform * vertices[i]);
                var normal = i < normals.Length ? normalBasis * normals[i] : Vector3.Up;
                var normalLength = normal.LengthSquared();
                bucket.Normals.Add(normalLength > 1e-10f ? normal / MathF.Sqrt(normalLength) : Vector3.Up);
                if (bucket.HasUvs) bucket.Uvs.Add(hasUvs ? uvs[i] : Vector2.Zero);
                if (bucket.HasColors) bucket.Colors.Add(hasColors ? colors[i] : Colors.White);
                if (bucket.HasTangents)
                {
                    if (hasTangents)
                    {
                        var tangent = normalBasis * new Vector3(tangents[i * 4], tangents[i * 4 + 1], tangents[i * 4 + 2]);
                        var tangentLength = tangent.LengthSquared();
                        if (tangentLength > 1e-10f) tangent /= MathF.Sqrt(tangentLength);
                        bucket.Tangents.Add(tangent.X);
                        bucket.Tangents.Add(tangent.Y);
                        bucket.Tangents.Add(tangent.Z);
                        bucket.Tangents.Add(tangents[i * 4 + 3]);
                    }
                    else
                    {
                        bucket.Tangents.Add(1f);
                        bucket.Tangents.Add(0f);
                        bucket.Tangents.Add(0f);
                        bucket.Tangents.Add(1f);
                    }
                }
            }

            if (indices.Length >= 3)
            {
                for (var i = 0; i + 2 < indices.Length; i += 3)
                {
                    bucket.Indices.Add(baseVertex + indices[i]);
                    bucket.Indices.Add(baseVertex + (determinantNegative ? indices[i + 2] : indices[i + 1]));
                    bucket.Indices.Add(baseVertex + (determinantNegative ? indices[i + 1] : indices[i + 2]));
                }
            }
            else
            {
                for (var i = 0; i + 2 < vertices.Length; i += 3)
                {
                    bucket.Indices.Add(baseVertex + i);
                    bucket.Indices.Add(baseVertex + (determinantNegative ? i + 2 : i + 1));
                    bucket.Indices.Add(baseVertex + (determinantNegative ? i + 1 : i + 2));
                }
            }
        }

        if (ordered.Count == 0)
        {
            return null;
        }

        var output = new ArrayMesh();
        foreach (var bucket in ordered)
        {
            if (bucket.Vertices.Count == 0)
            {
                continue;
            }

            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = bucket.Vertices.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = bucket.Normals.ToArray();
            if (bucket.HasUvs) arrays[(int)Mesh.ArrayType.TexUV] = bucket.Uvs.ToArray();
            if (bucket.HasColors) arrays[(int)Mesh.ArrayType.Color] = bucket.Colors.ToArray();
            if (bucket.HasTangents) arrays[(int)Mesh.ArrayType.Tangent] = bucket.Tangents.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = bucket.Indices.ToArray();
            output.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            output.SurfaceSetMaterial(output.GetSurfaceCount() - 1, bucket.Material);
        }

        return output.GetSurfaceCount() > 0 ? output : null;
    }
}
