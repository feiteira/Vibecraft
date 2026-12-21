using Godot;

namespace Vibecraft.Client;

/// <summary>
/// Runtime glTF/GLB loading helper. Godot's runtime GltfDocument embeds binary
/// images as ImageTextures without mipmaps even when the glTF sampler asks for
/// LINEAR_MIPMAP_LINEAR, so high-resolution unit/resource atlases shimmer when
/// minified in battle or the Codex preview. Generate mipmaps for every material
/// texture after the scene is built.
/// </summary>
internal static class RuntimeGltf
{
    private static readonly BaseMaterial3D.TextureParam[] AllTextureParams = Enum
        .GetValues<BaseMaterial3D.TextureParam>()
        .Where(parameter => parameter != BaseMaterial3D.TextureParam.Max)
        .ToArray();

    public static Node3D? LoadScene(string path, out Error error)
    {
        var document = new GltfDocument();
        var state = new GltfState();
        error = document.AppendFromFile(path, state);
        if (error != Error.Ok)
        {
            return null;
        }

        var scene = document.GenerateScene(state) as Node3D;
        if (scene is not null)
        {
            EnsureTextureMipmaps(scene);
            CompressStaticMeshes(scene);
        }

        return scene;
    }

    /// <summary>
    /// Generates mipmaps for every ImageTexture reachable from BaseMaterial3D
    /// materials in <paramref name="root"/>. Returns the number of textures fixed.
    /// </summary>
    public static int EnsureTextureMipmaps(Node root)
    {
        var scan = new TextureScanState(generateMipmaps: true);
        scan.Visit(root);
        return scan.Generated;
    }


    private static readonly HashSet<string> PreservedModelNodes = new(StringComparer.Ordinal)
    {
        "Root", "Spin", "SpinInner", "Glow", "Muzzle", "LegL", "LegR", "WingL", "WingR",
        "Banner", "Quill", "EdictSeal", "Pannier", "PannierL", "PannierR", "Tail",
        "Shoots", "GlowCore", "SpinShards", "Body", "Weapon"
    };

    /// <summary>
    /// Blender-authored models are built from dozens to hundreds of rigid mesh objects
    /// (usually one MeshInstance3D per sculpted part). Instancing one such model creates
    /// one node and one draw call per part, which floods the renderer in large battles
    /// (even resource beds with over a hundred pieces). Merge every non-animated,
    /// non-hook mesh under its nearest preserved transform group into one multi-surface
    /// mesh per material. Geometry, transforms, materials, textures, animation tracks and
    /// hook nodes are kept exactly as imported, so the rendered result is unchanged while
    /// node and draw-call counts drop by an order of magnitude.
    /// </summary>
    public static int CompressStaticMeshes(Node root)
    {
        var preservedNames = new HashSet<string>(PreservedModelNodes, StringComparer.Ordinal);
        GatherAnimationTargetNames(root, preservedNames);

        var groups = new Dictionary<Node3D, List<(MeshInstance3D Mesh, Transform3D Relative)>>();

        void Walk(Node node, Node3D? group, Transform3D relative)
        {
            var startsGroup = node is Node3D node3D &&
                              (node is not MeshInstance3D || preservedNames.Contains(node3D.Name.ToString()));
            if (startsGroup && node is Node3D groupNode)
            {
                group = groupNode;
                relative = Transform3D.Identity;
            }
            else if (group is not null && node is MeshInstance3D meshInstance && meshInstance.GetChildCount() == 0)
            {
                if (!groups.TryGetValue(group, out var list))
                {
                    list = new List<(MeshInstance3D, Transform3D)>();
                    groups[group] = list;
                }

                list.Add((meshInstance, relative));
            }

            foreach (Node child in node.GetChildren())
            {
                var childRelative = relative;
                if (node is Node3D && child is Node3D child3D)
                {
                    childRelative = relative * child3D.Transform;
                }

                Walk(child, group, childRelative);
            }
        }

        Walk(root, null, Transform3D.Identity);

        var removedMeshes = 0;
        foreach (var (group, entries) in groups)
        {
            if (entries.Count == 0)
            {
                continue;
            }

            var mergedMesh = BuildMergedMesh(entries);
            if (mergedMesh is null)
            {
                continue;
            }

            var merged = new MeshInstance3D
            {
                Name = group.Name + "_Merged",
                Mesh = mergedMesh
            };
            var first = entries[0].Mesh;
            merged.CastShadow = first.CastShadow;
            merged.VisibilityRangeBegin = first.VisibilityRangeBegin;
            merged.VisibilityRangeEnd = first.VisibilityRangeEnd;
            merged.VisibilityRangeFadeMode = first.VisibilityRangeFadeMode;
            group.AddChild(merged);

            foreach (var (meshInstance, _) in entries)
            {
                meshInstance.GetParent()?.RemoveChild(meshInstance);
                meshInstance.Free();
                removedMeshes++;
            }
        }

        return removedMeshes;
    }

    private static void GatherAnimationTargetNames(Node node, HashSet<string> names)
    {
        if (node is AnimationPlayer player)
        {
            foreach (var animationName in player.GetAnimationList())
            {
                var animation = player.GetAnimation(animationName);
                if (animation is null)
                {
                    continue;
                }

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

                    var leaf = parts[^1];
                    if (leaf is not ("." or ".."))
                    {
                        names.Add(leaf);
                    }
                }
            }
        }

        foreach (Node child in node.GetChildren())
        {
            GatherAnimationTargetNames(child, names);
        }
    }

    private sealed class MergedSurface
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

    private static ArrayMesh? BuildMergedMesh(List<(MeshInstance3D Mesh, Transform3D Relative)> entries)
    {
        var surfaces = new Dictionary<ulong, MergedSurface>();
        var ordered = new List<MergedSurface>();

        foreach (var (meshInstance, relative) in entries)
        {
            var sourceMesh = meshInstance.Mesh;
            if (sourceMesh is null)
            {
                continue;
            }

            var surfaceCount = sourceMesh.GetSurfaceCount();
            var primitiveType = sourceMesh is ArrayMesh arraySource
                ? arraySource.SurfaceGetPrimitiveType(0)
                : Mesh.PrimitiveType.Triangles;
            for (var surface = 0; surface < surfaceCount; surface++)
            {
                if (sourceMesh is ArrayMesh surfaceArray)
                {
                    primitiveType = surfaceArray.SurfaceGetPrimitiveType(surface);
                }

                if (primitiveType != Mesh.PrimitiveType.Triangles)
                {
                    continue;
                }

                var arrays = sourceMesh.SurfaceGetArrays(surface);
                var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                if (vertices.Length == 0)
                {
                    continue;
                }

                var material = meshInstance.GetActiveMaterial(surface) ?? sourceMesh.SurfaceGetMaterial(surface);
                var key = material is null ? 0UL : material.GetInstanceId();
                if (!surfaces.TryGetValue(key, out var bucket))
                {
                    bucket = new MergedSurface { Material = material };
                    surfaces[key] = bucket;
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
                PadSurfaceAttributes(bucket, hasUvs, hasColors, hasTangents);

                var baseVertex = bucket.Vertices.Count;
                var basis = relative.Basis;
                var normalBasis = basis.Inverse().Transposed();
                var determinantNegative = basis.Determinant() < 0f;
                for (var i = 0; i < vertices.Length; i++)
                {
                    bucket.Vertices.Add(relative * vertices[i]);
                    var normal = i < normals.Length ? normalBasis * normals[i] : Vector3.Up;
                    var lengthSquared = normal.LengthSquared();
                    bucket.Normals.Add(lengthSquared > 1e-10f ? normal / MathF.Sqrt(lengthSquared) : Vector3.Up);
                    if (bucket.HasUvs)
                    {
                        bucket.Uvs.Add(hasUvs ? uvs[i] : Vector2.Zero);
                    }

                    if (bucket.HasColors)
                    {
                        bucket.Colors.Add(hasColors ? colors[i] : Colors.White);
                    }

                    if (bucket.HasTangents)
                    {
                        if (hasTangents)
                        {
                            var tangent = new Vector3(tangents[i * 4], tangents[i * 4 + 1], tangents[i * 4 + 2]);
                            var transformed = normalBasis * tangent;
                            var tangentLengthSquared = transformed.LengthSquared();
                            if (tangentLengthSquared > 1e-10f)
                            {
                                transformed /= MathF.Sqrt(tangentLengthSquared);
                            }

                            bucket.Tangents.Add(transformed.X);
                            bucket.Tangents.Add(transformed.Y);
                            bucket.Tangents.Add(transformed.Z);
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
                        if (determinantNegative)
                        {
                            bucket.Indices.Add(baseVertex + indices[i]);
                            bucket.Indices.Add(baseVertex + indices[i + 2]);
                            bucket.Indices.Add(baseVertex + indices[i + 1]);
                        }
                        else
                        {
                            bucket.Indices.Add(baseVertex + indices[i]);
                            bucket.Indices.Add(baseVertex + indices[i + 1]);
                            bucket.Indices.Add(baseVertex + indices[i + 2]);
                        }
                    }
                }
                else
                {
                    for (var i = 0; i + 2 < vertices.Length; i += 3)
                    {
                        bucket.Indices.Add(baseVertex + i);
                        bucket.Indices.Add(determinantNegative ? baseVertex + i + 2 : baseVertex + i + 1);
                        bucket.Indices.Add(determinantNegative ? baseVertex + i + 1 : baseVertex + i + 2);
                    }
                }
            }
        }

        if (ordered.Count == 0)
        {
            return null;
        }

        var merged = new ArrayMesh();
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
            if (bucket.HasUvs)
            {
                arrays[(int)Mesh.ArrayType.TexUV] = bucket.Uvs.ToArray();
            }

            if (bucket.HasColors)
            {
                arrays[(int)Mesh.ArrayType.Color] = bucket.Colors.ToArray();
            }

            if (bucket.HasTangents)
            {
                arrays[(int)Mesh.ArrayType.Tangent] = bucket.Tangents.ToArray();
            }

            arrays[(int)Mesh.ArrayType.Index] = bucket.Indices.ToArray();
            merged.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            var added = merged.GetSurfaceCount() - 1;
            merged.SurfaceSetMaterial(added, bucket.Material);
        }

        return merged;
    }

    private static void PadSurfaceAttributes(MergedSurface bucket, bool hasUvs, bool hasColors, bool hasTangents)
    {
        var existing = bucket.Vertices.Count;
        if (hasUvs && !bucket.HasUvs)
        {
            bucket.Uvs.Clear();
            for (var i = 0; i < existing; i++)
            {
                bucket.Uvs.Add(Vector2.Zero);
            }

            bucket.HasUvs = true;
        }

        if (hasColors && !bucket.HasColors)
        {
            bucket.Colors.Clear();
            for (var i = 0; i < existing; i++)
            {
                bucket.Colors.Add(Colors.White);
            }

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
    }

    /// <summary>
    /// Inspects material textures in <paramref name="root"/> and reports how many
    /// unique textures already carry mip data on their backing Image. Note that
    /// Godot 4.7's Texture2D.HasMipmaps() returns false for ImageTexture even after
    /// mipmaps are uploaded, so the backing Image is checked directly.
    /// </summary>
    public static void CountTextureMipmaps(Node root, out int textureCount, out int mipmappedCount)
    {
        var scan = new TextureScanState(generateMipmaps: false);
        scan.Visit(root);
        textureCount = scan.CountedTextures;
        mipmappedCount = scan.CountedMipmapped;
    }

    private sealed class TextureScanState
    {
        private readonly bool _generateMipmaps;
        private readonly HashSet<ulong> _visitedMaterials = new();
        private readonly HashSet<ulong> _visitedTextures = new();

        public TextureScanState(bool generateMipmaps)
        {
            _generateMipmaps = generateMipmaps;
        }

        public int Generated { get; private set; }

        public int CountedTextures { get; private set; }

        public int CountedMipmapped { get; private set; }

        public void Visit(Node node)
        {
            if (node is MeshInstance3D meshInstance && meshInstance.Mesh is not null)
            {
                var surfaceCount = meshInstance.Mesh.GetSurfaceCount();
                for (var surface = 0; surface < surfaceCount; surface++)
                {
                    if (meshInstance.GetActiveMaterial(surface) is BaseMaterial3D material)
                    {
                        InspectMaterial(material);
                    }
                }
            }

            foreach (Node child in node.GetChildren())
            {
                Visit(child);
            }
        }

        private void InspectMaterial(BaseMaterial3D material)
        {
            if (!_visitedMaterials.Add(material.GetInstanceId()))
            {
                return;
            }

            foreach (var parameter in AllTextureParams)
            {
                if (material.GetTexture(parameter) is not ImageTexture imageTexture ||
                    !_visitedTextures.Add(imageTexture.GetInstanceId()))
                {
                    continue;
                }

                var image = imageTexture.GetImage();
                if (image is null)
                {
                    continue;
                }

                if (_generateMipmaps)
                {
                    if (image.HasMipmaps())
                    {
                        continue;
                    }

                    if (image.GenerateMipmaps() == Error.Ok)
                    {
                        imageTexture.SetImage(image);
                        Generated++;
                    }
                }
                else
                {
                    CountedTextures++;
                    if (image.HasMipmaps())
                    {
                        CountedMipmapped++;
                    }
                }
            }
        }
    }
}
