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
