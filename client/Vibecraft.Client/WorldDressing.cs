using Godot;
using Vibecraft.Sim;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Terrain;

namespace Vibecraft.Client;

/// <summary>
/// Deterministic non-colliding environmental dressing (cliff crags, pines, precursor
/// pillars, shoreline reeds, grass tufts and ramp-head cairns) batched into a handful
/// of MultiMeshInstance3D draw calls with fog-of-war aware prop shading.
/// </summary>
internal static class WorldDressing
{
    public static int Build(
        Node3D root,
        TerrainField field,
        TerrainGrid grid,
        MatchScenario scenario,
        BiomeLook look,
        ImageTexture fogTexture,
        byte[]? maskPixels,
        int maskWidth,
        int maskHeight,
        List<ShaderMaterial>? outMaterials = null)
    {
        var rng = new Random(unchecked((int)(TerrainField.StableSeed(scenario.Id + "-dressing") * 1000003f)));
        var anchors = BuildAnchors(scenario);
        var width = grid.Width;
        var height = grid.Height;

        bool RoadNear(float x, float z, float threshold = 0.16f)
        {
            if (maskPixels is null || maskWidth <= 0 || maskHeight <= 0)
            {
                return false;
            }

            return field.SampleRoadWeight(maskPixels, maskWidth, maskHeight, x, z) > threshold;
        }

        bool AnchorBlocked(float x, float z, float extra = 0f)
        {
            foreach (var (pos, radius) in anchors)
            {
                var dx = pos.X - x;
                var dz = pos.Y - z;
                var r = radius + extra;
                if (dx * dx + dz * dz < r * r)
                {
                    return true;
                }
            }

            return false;
        }

        bool RampOrBridgeNear(int cellX, int cellY, int radius = 1)
        {
            for (var dy = -radius; dy <= radius; dy++)
            {
                for (var dx = -radius; dx <= radius; dx++)
                {
                    var nx = cellX + dx;
                    var ny = cellY + dy;
                    if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                    {
                        continue;
                    }

                    var cell = new GridPos(nx, ny);
                    if (grid[cell] == TerrainKind.Bridge ||
                        (grid.HasElevation && grid.IsRamp(cell)))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        bool WaterNear(int cellX, int cellY, int radius = 1)
        {
            for (var dy = -radius; dy <= radius; dy++)
            {
                for (var dx = -radius; dx <= radius; dx++)
                {
                    var nx = cellX + dx;
                    var ny = cellY + dy;
                    if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                    {
                        continue;
                    }

                    if (grid[nx, ny] is TerrainKind.ShallowWater or TerrainKind.DeepWater)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        bool CliffNear(int cellX, int cellY, int radius = 1)
        {
            for (var dy = -radius; dy <= radius; dy++)
            {
                for (var dx = -radius; dx <= radius; dx++)
                {
                    var nx = cellX + dx;
                    var ny = cellY + dy;
                    if (nx >= 0 && ny >= 0 && nx < width && ny < height && grid[nx, ny] == TerrainKind.Cliff)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        var propShader = new Shader { Code = WorldShaders.Prop };
        ShaderMaterial Material(Color tint, float roughness, float emission = 0f)
        {
            var material = new ShaderMaterial { Shader = propShader, RenderPriority = 2 };
            var fog = look.FogColor ?? new Color(0.018f, 0.028f, 0.044f);
            material.SetShaderParameter("fog_tex", fogTexture);
            material.SetShaderParameter("fog_world_size", new Vector2(width, height));
            material.SetShaderParameter("fog_color", new Vector3(fog.R, fog.G, fog.B));
            material.SetShaderParameter("playable_size", new Vector2(width, height));
            material.SetShaderParameter("tint", new Vector3(tint.R, tint.G, tint.B));
            material.SetShaderParameter("roughness", roughness);
            material.SetShaderParameter("emission_strength", emission);
            outMaterials?.Add(material);
            return material;
        }

        void AddBatch(string name, ArrayMesh mesh, List<Transform3D> transforms, ShaderMaterial material)
        {
            if (transforms.Count == 0)
            {
                return;
            }

            var multiMesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = mesh,
                InstanceCount = transforms.Count
            };
            for (var i = 0; i < transforms.Count; i++)
            {
                multiMesh.SetInstanceTransform(i, transforms[i]);
            }

            root.AddChild(new MultiMeshInstance3D
            {
                Name = name,
                Multimesh = multiMesh,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
        }

        var style = look.DressingStyle;
        var areaFactor = Math.Clamp(width * height / 2400f, 0.8f, 3.0f);
        var treeDensity = style switch
        {
            "origin_land" => 0.95f,
            "heartgrove" => 1.50f,
            "chorus_sanctum" => 0.18f,
            "thin_margin" => 0.08f,
            _ => 1.0f
        };
        var treeScale = style switch
        {
            "origin_land" => 1.08f,
            "heartgrove" => 1.28f,
            "chorus_sanctum" => 0.92f,
            "thin_margin" => 0.80f,
            _ => 1.0f
        };
        var coniferChance = style switch
        {
            "origin_land" => 0.22,
            "heartgrove" => 0.12,
            "chorus_sanctum" => 0.30,
            "thin_margin" => 0.35,
            _ => 0.64
        };
        var pillarDensity = style switch
        {
            "origin_land" => 1.20f,
            "heartgrove" => 0.45f,
            "chorus_sanctum" => 2.10f,
            "thin_margin" => 1.65f,
            _ => 1.0f
        };
        var grassDensity = style switch
        {
            "origin_land" => 1.50f,
            "heartgrove" => 1.35f,
            "chorus_sanctum" => 0.45f,
            "thin_margin" => 0.28f,
            _ => 1.0f
        };
        var reedDensity = style switch
        {
            "origin_land" => 0.90f,
            "heartgrove" => 1.35f,
            "chorus_sanctum" => 0.55f,
            "thin_margin" => 0.35f,
            _ => 1.0f
        };
        var stoneDensity = style switch
        {
            "origin_land" => 0.85f,
            "heartgrove" => 0.60f,
            "chorus_sanctum" => 1.0f,
            "thin_margin" => 0.55f,
            _ => 1.0f
        };
        var cliffRockChance = style switch
        {
            "origin_land" => 0.34f,
            "heartgrove" => 0.40f,
            "chorus_sanctum" => 0.30f,
            "thin_margin" => 0.28f,
            _ => 0.42f
        };

        Transform3D MakeTransform(float x, float z, float y, float yaw, float scale, float verticalScale = 1f)
        {
            var basis = Basis.Identity.Rotated(Vector3.Up, yaw).Scaled(new Vector3(scale, scale * verticalScale, scale));
            return new Transform3D(basis, new Vector3(x, y, z));
        }

        // ---------------------------------------------------------------- Rocks
        var rockTransforms = new List<Transform3D>();
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (grid[x, y] != TerrainKind.Cliff)
                {
                    continue;
                }

                var roll = TerrainField.Hash2D(x, y, 31.7f);
                if (roll < cliffRockChance)
                {
                    var jx = x + 0.25f + TerrainField.Hash2D(x, y, 7.1f) * 0.5f;
                    var jz = y + 0.25f + TerrainField.Hash2D(x, y, 11.3f) * 0.5f;
                    if (!RampOrBridgeNear(x, y, 1) && !RoadNear(jx, jz, 0.25f))
                    {
                        var s = 0.45f + TerrainField.Hash2D(x, y, 19.9f) * 0.65f;
                        rockTransforms.Add(MakeTransform(jx, jz,
                            field.VisualHeightAt(jx, jz) + 0.14f * s,
                            TerrainField.Hash2D(x, y, 23.1f) * MathF.Tau, s, 0.72f));
                    }
                }

                // A few mossy crags spill along the cliff foot.
                for (var k = 0; k < 2; k++)
                {
                    var dx = (TerrainField.Hash2D(x, y, 41.2f + k * 5.3f) - 0.5f) * 2f;
                    var dz = (TerrainField.Hash2D(x, y, 47.7f + k * 3.9f) - 0.5f) * 2f;
                    var px = x + 0.5f + dx * 1.15f;
                    var pz = y + 0.5f + dz * 1.15f;
                    var cell = GridGeometry.CellOf(new Vec2(px, pz));
                    if (!grid.InBounds(cell) || grid[cell] == TerrainKind.Cliff || grid[cell] != TerrainKind.Land)
                    {
                        continue;
                    }

                    if (field.VisualHeightAt(px, pz) < TerrainField.WaterLevel + 0.05f ||
                        RampOrBridgeNear(cell.X, cell.Y, 1) ||
                        RoadNear(px, pz, 0.20f) ||
                        AnchorBlocked(px, pz, 1.2f))
                    {
                        continue;
                    }

                    var s = 0.35f + TerrainField.Hash2D(x, y, 53.1f + k * 7.7f) * 0.45f;
                    rockTransforms.Add(MakeTransform(px, pz,
                        field.VisualHeightAt(px, pz) + 0.05f,
                        TerrainField.Hash2D(x, y, 59.3f + k) * MathF.Tau, s, 0.70f));
                }
            }
        }

        // Weathered flat stones on open land and river stepping stones.
        var flatStoneCount = Math.Clamp((int)(320f * areaFactor * stoneDensity), 60, 700);
        for (var i = 0; i < flatStoneCount; i++)
        {
            var px = 1f + (float)rng.NextDouble() * (width - 2f);
            var pz = 1f + (float)rng.NextDouble() * (height - 2f);
            var cell = GridGeometry.CellOf(new Vec2(px, pz));
            if (!grid.InBounds(cell))
            {
                continue;
            }

            var kind = grid[cell];
            var shallow = kind == TerrainKind.ShallowWater;
            if (kind != TerrainKind.Land && !shallow)
            {
                continue;
            }

            if (shallow && grid.HasElevation && grid.IsRamp(cell))
            {
                continue;
            }

            if (kind == TerrainKind.Bridge || grid.IsRamp(cell) ||
                RampOrBridgeNear(cell.X, cell.Y, 1) ||
                RoadNear(px, pz, 0.18f) ||
                AnchorBlocked(px, pz, 0.6f))
            {
                continue;
            }

            if (kind == TerrainKind.Land && (CliffNear(cell.X, cell.Y, 1) || WaterNear(cell.X, cell.Y, 1)))
            {
                continue;
            }

            if (kind == TerrainKind.Land && TerrainField.Hash2D((int)(px * 10), (int)(pz * 10), 73.1f) > 0.55f)
            {
                continue;
            }

            var s = 0.26f + (float)rng.NextDouble() * 0.32f;
            var y = shallow ? TerrainField.WaterLevel + 0.012f : field.VisualHeightAt(px, pz) + 0.015f;
            rockTransforms.Add(MakeTransform(px, pz, y, (float)rng.NextDouble() * MathF.Tau, s, 0.22f));
        }

        // --------------------------------------------------------------- Trees
        var coniferTransforms = new List<Transform3D>();
        var broadleafTransforms = new List<Transform3D>();
        var treePositions = new List<Vector2>();
        var treeTarget = Math.Clamp((int)MathF.Round(58f * areaFactor * treeDensity), 4, 190);
        var treeAttempts = Math.Max(1400, treeTarget * 28);
        for (var attempt = 0; attempt < treeAttempts && treePositions.Count < treeTarget; attempt++)
        {
            var px = 0.8f + (float)rng.NextDouble() * (width - 1.6f);
            var pz = 0.8f + (float)rng.NextDouble() * (height - 1.6f);
            var cell = GridGeometry.CellOf(new Vec2(px, pz));
            if (!grid.InBounds(cell) || grid[cell] != TerrainKind.Land)
            {
                continue;
            }

            if (grid.HasElevation && grid.IsRamp(cell))
            {
                continue;
            }

            if (WaterNear(cell.X, cell.Y, 1) || !CliffNear(cell.X, cell.Y, 3) && TerrainField.Hash2D((int)(px * 7), (int)(pz * 7), 91.3f) < 0.70f)
            {
                continue;
            }

            if (RampOrBridgeNear(cell.X, cell.Y, 1) || RoadNear(px, pz, 0.22f) || AnchorBlocked(px, pz, 1.4f))
            {
                continue;
            }

            var tooClose = false;
            foreach (var existing in treePositions)
            {
                var dx = existing.X - px;
                var dz = existing.Y - pz;
                if (dx * dx + dz * dz < 0.72f * 0.72f)
                {
                    tooClose = true;
                    break;
                }
            }

            if (tooClose)
            {
                continue;
            }

            var s = (0.62f + (float)rng.NextDouble() * 0.75f) * treeScale;
            var y = field.VisualHeightAt(px, pz);
            var transform = MakeTransform(px, pz, y, (float)rng.NextDouble() * MathF.Tau, s, 0.9f + (float)rng.NextDouble() * 0.25f);
            treePositions.Add(new Vector2(px, pz));
            if (rng.NextDouble() < coniferChance)
            {
                coniferTransforms.Add(transform);
            }
            else
            {
                broadleafTransforms.Add(transform);
            }
        }

        // ---------------------------------------------------- Precursor pillars
        var pillarTransforms = new List<Transform3D>();
        var pillarPositions = new List<Vector2>();
        var pillarTarget = Math.Clamp((int)MathF.Round(14f * areaFactor * pillarDensity), 0, 48);
        var pillarAttempts = Math.Max(700, pillarTarget * 60);
        var pillarSpacing = style switch
        {
            "chorus_sanctum" => 5.2f,
            "thin_margin" => 5.6f,
            _ => 6.0f
        };
        for (var attempt = 0; attempt < pillarAttempts && pillarPositions.Count < pillarTarget; attempt++)
        {
            var px = 1.2f + (float)rng.NextDouble() * (width - 2.4f);
            var pz = 1.2f + (float)rng.NextDouble() * (height - 2.4f);
            var cell = GridGeometry.CellOf(new Vec2(px, pz));
            if (!grid.InBounds(cell) || grid[cell] != TerrainKind.Land)
            {
                continue;
            }

            if (grid.HasElevation && grid.IsRamp(cell))
            {
                continue;
            }

            if (WaterNear(cell.X, cell.Y, 1) || RampOrBridgeNear(cell.X, cell.Y, 2) ||
                RoadNear(px, pz, 0.26f) || AnchorBlocked(px, pz, 2.6f))
            {
                continue;
            }

            var tooClose = false;
            foreach (var existing in pillarPositions)
            {
                var dx = existing.X - px;
                var dz = existing.Y - pz;
                if (dx * dx + dz * dz < pillarSpacing * pillarSpacing)
                {
                    tooClose = true;
                    break;
                }
            }

            if (tooClose)
            {
                continue;
            }

            pillarPositions.Add(new Vector2(px, pz));
            var s = 0.72f + (float)rng.NextDouble() * 0.55f;
            pillarTransforms.Add(MakeTransform(px, pz, field.VisualHeightAt(px, pz), (float)rng.NextDouble() * MathF.Tau, s));
        }

        // Faint precursor survey markers along the playable boundary.
        for (var side = 0; side < 4; side++)
        {
            var horizontal = side < 2;
            var edges = horizontal ? width : height;
            for (var d = 4f; d < edges - 2f; d += 7.5f)
            {
                var px = side switch
                {
                    0 => d,
                    1 => d,
                    2 => 1.05f,
                    _ => width - 1.05f
                };
                var pz = side switch
                {
                    0 => 1.05f,
                    1 => height - 1.05f,
                    2 => d,
                    _ => d
                };
                var cell = GridGeometry.CellOf(new Vec2(px, pz));
                if (!grid.InBounds(cell) || grid[cell] != TerrainKind.Land ||
                    RoadNear(px, pz, 0.12f) || AnchorBlocked(px, pz, 0.8f) || RampOrBridgeNear(cell.X, cell.Y, 1))
                {
                    continue;
                }

                pillarTransforms.Add(MakeTransform(px, pz, field.VisualHeightAt(px, pz),
                    TerrainField.Hash2D(cell.X, cell.Y, 13.1f) * 0.4f, 0.36f));
            }
        }

        // ------------------------------------------------- Shore reeds & pads
        var reedTransforms = new List<Transform3D>();
        for (var y = 1; y < height - 1; y++)
        {
            for (var x = 1; x < width - 1; x++)
            {
                if (grid[x, y] != TerrainKind.Land && grid[x, y] != TerrainKind.ShallowWater)
                {
                    continue;
                }

                if (!WaterNear(x, y, 1) || RampOrBridgeNear(x, y, 1))
                {
                    continue;
                }

                var h = TerrainField.Hash2D(x, y, 127.1f);
                var chance = Math.Min(0.78f,
                    (grid[x, y] == TerrainKind.ShallowWater ? 0.34f : 0.42f) * reedDensity);
                if (h > chance)
                {
                    continue;
                }

                var jx = x + 0.2f + TerrainField.Hash2D(x, y, 131.7f) * 0.6f;
                var jz = y + 0.2f + TerrainField.Hash2D(x, y, 137.9f) * 0.6f;
                if (RoadNear(jx, jz, 0.15f) || AnchorBlocked(jx, jz, 0.8f))
                {
                    continue;
                }

                var onWater = grid[x, y] == TerrainKind.ShallowWater;
                var yPos = onWater ? TerrainField.WaterLevel + 0.008f : field.VisualHeightAt(jx, jz) + 0.01f;
                var s = 0.62f + TerrainField.Hash2D(x, y, 149.3f) * 0.55f;
                reedTransforms.Add(MakeTransform(jx, jz, yPos, TerrainField.Hash2D(x, y, 151.1f) * MathF.Tau, s, 0.85f + h));
            }
        }

        // ---------------------------------------------------------- Grass tufts
        var grassTransforms = new List<Transform3D>();
        var grassTarget = Math.Clamp((int)MathF.Round(130f * areaFactor * grassDensity), 12, 360);
        var grassAttempts = Math.Max(500, grassTarget * 5);
        for (var attempt = 0; attempt < grassAttempts && grassTransforms.Count < grassTarget; attempt++)
        {
            var px = 0.8f + (float)rng.NextDouble() * (width - 1.6f);
            var pz = 0.8f + (float)rng.NextDouble() * (height - 1.6f);
            var cell = GridGeometry.CellOf(new Vec2(px, pz));
            if (!grid.InBounds(cell) || grid[cell] != TerrainKind.Land)
            {
                continue;
            }

            if (grid.HasElevation && grid.IsRamp(cell))
            {
                continue;
            }

            if (WaterNear(cell.X, cell.Y, 1) || CliffNear(cell.X, cell.Y, 1) ||
                RampOrBridgeNear(cell.X, cell.Y, 1) || RoadNear(px, pz, 0.18f) || AnchorBlocked(px, pz, 0.7f))
            {
                continue;
            }

            var s = 0.55f + (float)rng.NextDouble() * 0.55f;
            grassTransforms.Add(MakeTransform(px, pz, field.VisualHeightAt(px, pz) + 0.005f,
                (float)rng.NextDouble() * MathF.Tau, s, 0.8f + (float)rng.NextDouble() * 0.35f));
        }

        // --------------------------------------------------------- Ramp cairns
        var cairnTransforms = new List<Transform3D>();
        var cairnKeys = new HashSet<Vector2I>();
        if (grid.HasElevation)
        {
            for (var y = 1; y < height - 1; y++)
            {
                for (var x = 1; x < width - 1; x++)
                {
                    var cell = new GridPos(x, y);
                    if (!grid.IsRamp(cell))
                    {
                        continue;
                    }

                    var level = grid.GetElevation(cell);
                    var gradient = Vector2.Zero;
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        var neighbor = new GridPos(x + dx, y + dy);
                        if (!grid.InBounds(neighbor) || grid[neighbor] != TerrainKind.Land)
                        {
                            continue;
                        }

                        var diff = grid.GetElevation(neighbor) - (int)level;
                        if (MathF.Abs(diff) == 1)
                        {
                            gradient += new Vector2(dx, dy) * MathF.Sign(diff);
                        }
                    }

                    var perp = gradient.LengthSquared() > 0.01f
                        ? new Vector2(-gradient.Y, gradient.X).Normalized()
                        : new Vector2(0.7071f, 0.7071f);
                    foreach (var side in new[] { -1f, 1f })
                    {
                        var px = x + 0.5f + perp.X * side * 1.02f;
                        var pz = y + 0.5f + perp.Y * side * 1.02f;
                        var targetCell = GridGeometry.CellOf(new Vec2(px, pz));
                        if (!grid.InBounds(targetCell) || grid[targetCell] != TerrainKind.Land ||
                            (grid.IsRamp(targetCell)))
                        {
                            continue;
                        }

                        var key = new Vector2I((int)MathF.Round(px * 10f), (int)MathF.Round(pz * 10f));
                        if (!cairnKeys.Add(key))
                        {
                            continue;
                        }

                        if (RoadNear(px, pz, 0.35f) || AnchorBlocked(px, pz, 0.2f))
                        {
                            continue;
                        }

                        var s = 0.56f + TerrainField.Hash2D(targetCell.X, targetCell.Y, 163.7f) * 0.18f;
                        cairnTransforms.Add(MakeTransform(px, pz, field.VisualHeightAt(px, pz), 0f, s));
                    }
                }
            }
        }

        // ------------------------------------------- Race-style focal dressing
        var mushroomTransforms = new List<Transform3D>();
        if (style == "heartgrove")
        {
            var mushroomPositions = new List<Vector2>();
            var mushroomTarget = Math.Clamp((int)(46f * areaFactor), 18, 130);
            for (var attempt = 0; attempt < mushroomTarget * 28 && mushroomTransforms.Count < mushroomTarget; attempt++)
            {
                var px = 1.0f + (float)rng.NextDouble() * (width - 2.0f);
                var pz = 1.0f + (float)rng.NextDouble() * (height - 2.0f);
                var cell = GridGeometry.CellOf(new Vec2(px, pz));
                if (!grid.InBounds(cell) || grid[cell] != TerrainKind.Land ||
                    (grid.HasElevation && grid.IsRamp(cell)) ||
                    RampOrBridgeNear(cell.X, cell.Y, 1) || RoadNear(px, pz, 0.22f) ||
                    AnchorBlocked(px, pz, 0.9f))
                {
                    continue;
                }

                var tooClose = false;
                foreach (var existing in mushroomPositions)
                {
                    var dx = existing.X - px;
                    var dz = existing.Y - pz;
                    if (dx * dx + dz * dz < 1.0f)
                    {
                        tooClose = true;
                        break;
                    }
                }

                if (tooClose)
                {
                    continue;
                }

                mushroomPositions.Add(new Vector2(px, pz));
                var s = 0.55f + (float)rng.NextDouble() * 0.95f;
                mushroomTransforms.Add(MakeTransform(
                    px, pz, field.VisualHeightAt(px, pz) + 0.01f,
                    (float)rng.NextDouble() * MathF.Tau, s, 0.85f + (float)rng.NextDouble() * 0.55f));
            }
        }

        var monumentTransforms = new List<Transform3D>();
        if (style == "chorus_sanctum")
        {
            var monumentPositions = new List<Vector2>();
            var monumentTarget = Math.Clamp((int)(18f * areaFactor), 8, 48);
            for (var attempt = 0; attempt < monumentTarget * 60 && monumentTransforms.Count < monumentTarget; attempt++)
            {
                var px = 1.6f + (float)rng.NextDouble() * (width - 3.2f);
                var pz = 1.6f + (float)rng.NextDouble() * (height - 3.2f);
                var cell = GridGeometry.CellOf(new Vec2(px, pz));
                if (!grid.InBounds(cell) || grid[cell] != TerrainKind.Land ||
                    (grid.HasElevation && grid.IsRamp(cell)) ||
                    WaterNear(cell.X, cell.Y, 1) || RampOrBridgeNear(cell.X, cell.Y, 2) ||
                    RoadNear(px, pz, 0.22f) || AnchorBlocked(px, pz, 2.6f))
                {
                    continue;
                }

                var tooClose = false;
                foreach (var existing in monumentPositions)
                {
                    var dx = existing.X - px;
                    var dz = existing.Y - pz;
                    if (dx * dx + dz * dz < 30.0f)
                    {
                        tooClose = true;
                        break;
                    }
                }

                if (tooClose)
                {
                    continue;
                }

                monumentPositions.Add(new Vector2(px, pz));
                var s = 0.82f + (float)rng.NextDouble() * 0.55f;
                monumentTransforms.Add(MakeTransform(
                    px, pz, field.VisualHeightAt(px, pz), (float)rng.NextDouble() * MathF.Tau, s));
            }
        }

        var shardTransforms = new List<Transform3D>();
        if (style == "thin_margin")
        {
            var shardPositions = new List<Vector2>();
            var shardTarget = Math.Clamp((int)(52f * areaFactor), 20, 150);
            for (var attempt = 0; attempt < shardTarget * 24 && shardTransforms.Count < shardTarget; attempt++)
            {
                var px = 1.0f + (float)rng.NextDouble() * (width - 2.0f);
                var pz = 1.0f + (float)rng.NextDouble() * (height - 2.0f);
                var cell = GridGeometry.CellOf(new Vec2(px, pz));
                if (!grid.InBounds(cell) ||
                    (grid[cell] != TerrainKind.Land && grid[cell] != TerrainKind.ShallowWater) ||
                    (grid.HasElevation && grid.IsRamp(cell)) ||
                    RampOrBridgeNear(cell.X, cell.Y, 1) || RoadNear(px, pz, 0.22f) ||
                    AnchorBlocked(px, pz, 1.0f))
                {
                    continue;
                }

                var tooClose = false;
                foreach (var existing in shardPositions)
                {
                    var dx = existing.X - px;
                    var dz = existing.Y - pz;
                    if (dx * dx + dz * dz < 1.3f)
                    {
                        tooClose = true;
                        break;
                    }
                }

                if (tooClose)
                {
                    continue;
                }

                shardPositions.Add(new Vector2(px, pz));
                var s = 0.55f + (float)rng.NextDouble() * 0.95f;
                var onWater = grid[cell] == TerrainKind.ShallowWater;
                var y = onWater
                    ? TerrainField.WaterLevel + 0.02f
                    : field.VisualHeightAt(px, pz) + 0.14f;
                shardTransforms.Add(MakeTransform(
                    px, pz, y, (float)rng.NextDouble() * MathF.Tau, s, 0.8f + (float)rng.NextDouble() * 0.65f));
            }
        }

        // -------------------------------------------------------- Build meshes
        var rockMesh = BuildRockMesh(look);
        var treeMesh = BuildTreeMesh(look);
        var broadleafMesh = BuildBroadleafTreeMesh(look);
        var pillarMesh = BuildPillarMesh(look);
        var reedMesh = BuildReedMesh(look);
        var grassMesh = BuildGrassMesh(look);
        var cairnMesh = BuildCairnMesh(look);

        AddBatch("Dressing_Rocks", rockMesh, rockTransforms, Material(Colors.White, 0.93f));
        AddBatch("Dressing_Trees", treeMesh, coniferTransforms, Material(Colors.White, 0.88f));
        AddBatch("Dressing_TreesBroadleaf", broadleafMesh, broadleafTransforms, Material(Colors.White, 0.90f));
        AddBatch("Dressing_Pillars", pillarMesh, pillarTransforms, Material(Colors.White, 0.86f));
        AddBatch("Dressing_Reeds", reedMesh, reedTransforms, Material(Colors.White, 0.90f));
        AddBatch("Dressing_Grass", grassMesh, grassTransforms, Material(Colors.White, 0.94f));
        AddBatch("Dressing_Cairns", cairnMesh, cairnTransforms, Material(Colors.White, 0.84f, 0.12f));
        if (mushroomTransforms.Count > 0)
        {
            AddBatch("Dressing_Mushrooms", BuildMushroomMesh(look), mushroomTransforms, Material(Colors.White, 0.78f, 0.32f));
        }
        if (monumentTransforms.Count > 0)
        {
            AddBatch("Dressing_Monuments", BuildMonumentMesh(look), monumentTransforms, Material(Colors.White, 0.72f, 0.16f));
        }
        if (shardTransforms.Count > 0)
        {
            AddBatch("Dressing_Shards", BuildShardMesh(look), shardTransforms, Material(Colors.White, 0.55f, 0.36f));
        }

        // ------------------------------------------------ Narrative v3 props
        var narrativeRoot = new Node3D { Name = "NarrativeProps" };
        root.AddChild(narrativeRoot);
        var builtProps = 0;
        foreach (var prop in scenario.Props)
        {
            var node = BuildNarrativePropPreview(field, prop, look, outMaterials);
            if (node is null)
            {
                continue;
            }

            narrativeRoot.AddChild(node);
            builtProps++;
        }

        return builtProps;
    }

    /// <summary>Builds a procedural visual for a v3 narrative landmark prop (monolith/shrine/beacon/wreck/rift etc.).</summary>
    public static Node3D? BuildNarrativePropPreview(
        TerrainField field,
        MapPropDefinition prop,
        BiomeLook look,
        List<ShaderMaterial>? outMaterials = null)
    {
        if (field is null || prop is null)
        {
            return null;
        }

        var kind = (prop.PropKind ?? string.Empty).Trim().ToLowerInvariant();
        var glow = ParseGlowColor(prop.GlowColor, look);
        var y = field.VisualHeightAt(prop.Position.X, prop.Position.Y);
        var node = new Node3D
        {
            Name = $"Prop_{prop.Id}",
            Position = new Vector3(prop.Position.X, y, prop.Position.Y),
            RotationDegrees = new Vector3(0f, prop.YawDeg, 0f),
            Scale = Vector3.One * MathF.Max(0.1f, prop.Scale)
        };

        var mesh = kind switch
        {
            var k when k.Contains("monolith") || k.Contains("memory") || k.Contains("tablet") => BuildMonumentMesh(look),
            var k when k.Contains("pillar") || k.Contains("column") || k.Contains("lens") => BuildPillarMesh(look),
            var k when k.Contains("shard") || k.Contains("rift") || k.Contains("quiet") || k.Contains("scar") => BuildShardMesh(look),
            var k when k.Contains("tree") || k.Contains("grove") => BuildBroadleafTreeMesh(look),
            var k when k.Contains("wreck") || k.Contains("bulkhead") || k.Contains("ark") => BuildWreckPropMesh(look, glow),
            var k when k.Contains("shrine") || k.Contains("beacon") || k.Contains("altar") => BuildShrineBeaconPropMesh(look, glow),
            _ => BuildLandmarkPropMesh(look, glow)
        };

        var material = new ShaderMaterial { Shader = new Shader { Code = WorldShaders.Prop }, RenderPriority = 2 };
        var fog = look.FogColor ?? new Color(0.018f, 0.028f, 0.044f);
        var glowEmission = kind.Contains("beacon") || kind.Contains("shrine") || kind.Contains("rift") || kind.Contains("quiet") ? 0.55f : 0.16f;
        material.SetShaderParameter("fog_color", new Vector3(fog.R, fog.G, fog.B));
        material.SetShaderParameter("tint", new Vector3(glow.R, glow.G, glow.B));
        material.SetShaderParameter("roughness", 0.78f);
        material.SetShaderParameter("emission_strength", glowEmission);
        outMaterials?.Add(material);

        node.AddChild(new MeshInstance3D
        {
            Name = "LandmarkMesh",
            Mesh = mesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On
        });

        if (prop.Blocking)
        {
            node.AddChild(new MeshInstance3D
            {
                Name = "BlockingMarker",
                Mesh = new CylinderMesh
                {
                    TopRadius = 0.72f,
                    BottomRadius = 0.78f,
                    Height = 0.04f,
                    RadialSegments = 20,
                    Rings = 1
                },
                Position = new Vector3(0f, 0.025f, 0f),
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(glow.R, glow.G, glow.B, 0.20f),
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
                },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
        }

        if (!string.IsNullOrWhiteSpace(prop.Label))
        {
            node.AddChild(new Label3D
            {
                Name = "PropLabel",
                Text = prop.Label!,
                Position = new Vector3(0f, 2.35f, 0f),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                PixelSize = 0.006f,
                FontSize = 28,
                Modulate = new Color(glow.R, glow.G, glow.B, 0.85f),
                OutlineSize = 6,
                NoDepthTest = true
            });
        }

        return node;
    }

    private static Color ParseGlowColor(string? value, BiomeLook look)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            var text = value.Trim();
            if (!text.StartsWith('#'))
            {
                text = "#" + text;
            }

            try
            {
                return Color.FromHtml(text);
            }
            catch
            {
                // Fall through to biome accent.
            }
        }

        return look.AccentColor ?? look.Ramp;
    }

    private static ArrayMesh BuildWreckPropMesh(BiomeLook look, Color glow)
    {
        var builder = new MeshBuilder();
        var hull = Tint(new Color("4d4b48"), look, 0.18f);
        var dark = hull.Darkened(0.24f);
        var rust = Tint(new Color("8a5a3a"), look, 0.12f);
        builder.Box(new Vector3(0f, 0.18f, 0f), new Vector3(1.5f, 0.30f, 0.85f), dark);
        builder.Box(new Vector3(0.25f, 0.42f, 0.05f), new Vector3(-0.20f, 0.62f, 0.10f), hull);
        builder.Box(new Vector3(0.18f, 0.30f, 0.05f), new Vector3(0.40f, 0.48f, -0.18f), rust);
        builder.Frustum(new Vector3(0.55f, 0.10f, 0.32f), 0.18f, 0.12f, 0.42f, 6, hull, 0.4f);
        builder.Frustum(new Vector3(-0.44f, 0.14f, -0.32f), 0.14f, 0.08f, 0.34f, 5, dark, 1.1f);
        builder.Blob(new Vector3(0.10f, 0.58f, 0.14f), new Vector3(0.12f, 0.10f, 0.12f), 3, 6, glow.Lightened(0.15f), 0.2f, 0.06f);
        return builder.Build();
    }

    private static ArrayMesh BuildShrineBeaconPropMesh(BiomeLook look, Color glow)
    {
        var builder = new MeshBuilder();
        var stone = Tint(new Color("8f8774"), look, 0.20f);
        var gold = Tint(new Color("d9b56a"), look, 0.10f);
        builder.Box(new Vector3(0f, 0.12f, 0f), new Vector3(0.72f, 0.24f, 0.72f), stone.Darkened(0.14f));
        builder.Frustum(new Vector3(0f, 0.24f, 0f), 0.26f, 0.20f, 0.40f, 6, stone);
        builder.Frustum(new Vector3(0f, 0.64f, 0f), 0.20f, 0.12f, 0.78f, 6, stone.Lightened(0.06f));
        builder.Box(new Vector3(0f, 1.04f, 0f), new Vector3(0.58f, 0.08f, 0.58f), gold);
        builder.Blob(new Vector3(0f, 1.34f, 0f), new Vector3(0.22f, 0.22f, 0.22f), 4, 8, glow, 0.5f, 0.05f);
        for (var i = 0; i < 4; i++)
        {
            var angle = i * MathF.Tau / 4f + MathF.PI * 0.25f;
            var dir = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
            builder.Branch(dir * 0.50f + new Vector3(0f, 1.06f, 0f), dir * 0.30f + new Vector3(0f, 0.78f, 0f), 0.03f, 0.015f, 4, gold);
        }

        return builder.Build();
    }

    private static ArrayMesh BuildLandmarkPropMesh(BiomeLook look, Color glow)
    {
        var builder = new MeshBuilder();
        var stone = Tint(new Color("7f7a6c"), look, 0.18f);
        builder.Box(new Vector3(0f, 0.10f, 0f), new Vector3(0.62f, 0.20f, 0.62f), stone.Darkened(0.16f));
        builder.Frustum(new Vector3(0f, 0.20f, 0f), 0.25f, 0.17f, 0.70f, 6, stone);
        builder.Frustum(new Vector3(0f, 0.90f, 0f), 0.16f, 0.04f, 0.72f, 4, glow, 0.65f);
        builder.Blob(new Vector3(0f, 1.42f, 0f), new Vector3(0.18f, 0.14f, 0.18f), 3, 7, glow.Lightened(0.10f), 0.7f, 0.05f);
        return builder.Build();
    }

    private static List<(Vec2 Position, float Radius)> BuildAnchors(MatchScenario scenario)
    {
        var anchors = new List<(Vec2, float)>();
        foreach (var start in scenario.Starts)
        {
            anchors.Add((start.Center, 3.1f));
        }

        foreach (var node in scenario.Nodes)
        {
            anchors.Add((node.Position, 2.05f));
        }

        foreach (var tower in scenario.Watchtowers)
        {
            anchors.Add((tower.Position, 2.3f));
        }

        foreach (var destructible in scenario.Destructibles)
        {
            anchors.Add((destructible.Position, 1.5f));
        }

        foreach (var site in scenario.BaseSites)
        {
            anchors.Add((site, 2.8f));
        }

        return anchors;
    }

    private sealed class MeshBuilder
    {
        private readonly List<Vector3> _vertices = new();
        private readonly List<Vector3> _normals = new();
        private readonly List<Color> _colors = new();
        private readonly List<int> _indices = new();

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color, Vector3 outward)
        {
            var n = (b - a).Cross(c - a);
            if (n.LengthSquared() < 1e-10f)
            {
                return;
            }

            // Godot uses clockwise front faces; keep the stored normal pointing outward
            // while winding triangles clockwise when viewed from outside.
            if (n.Dot(outward) > 0f)
            {
                (b, c) = (c, b);
                n = -n;
            }

            n = (-n).Normalized();
            var start = _vertices.Count;
            _vertices.Add(a);
            _vertices.Add(b);
            _vertices.Add(c);
            _normals.Add(n);
            _normals.Add(n);
            _normals.Add(n);
            _colors.Add(color);
            _colors.Add(color);
            _colors.Add(color);
            _indices.Add(start);
            _indices.Add(start + 1);
            _indices.Add(start + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, Vector3 outward)
        {
            Triangle(a, b, c, color, outward);
            Triangle(a, c, d, color, outward);
        }

        public void Frustum(Vector3 baseCenter, float bottomRadius, float topRadius, float height, int segments, Color color, float yawOffset = 0f)
        {
            Vector3 Ring(float radius, float y, int i)
            {
                var angle = yawOffset + i * MathF.Tau / segments;
                return baseCenter + new Vector3(MathF.Cos(angle) * radius, y, MathF.Sin(angle) * radius);
            }

            for (var i = 0; i < segments; i++)
            {
                var angle = yawOffset + (i + 0.5f) * MathF.Tau / segments;
                var outward = new Vector3(MathF.Cos(angle), 0.15f, MathF.Sin(angle));
                var b0 = Ring(bottomRadius, 0f, i);
                var b1 = Ring(bottomRadius, 0f, i + 1);
                var t0 = Ring(topRadius, height, i);
                var t1 = Ring(topRadius, height, i + 1);
                if (topRadius > 0.0001f)
                {
                    Triangle(b0, b1, t1, color, outward);
                    Triangle(b0, t1, t0, color, outward);
                }
                else
                {
                    var tip = baseCenter + new Vector3(0f, height, 0f);
                    Triangle(b0, b1, tip, color, outward);
                }
            }

            var bottomCenter = baseCenter;
            for (var i = 0; i < segments; i++)
            {
                var b0 = Ring(bottomRadius, 0f, i);
                var b1 = Ring(bottomRadius, 0f, i + 1);
                Triangle(bottomCenter, b1, b0, color, Vector3.Down);
            }

            if (topRadius > 0.0001f)
            {
                var topCenter = baseCenter + new Vector3(0f, height, 0f);
                for (var i = 0; i < segments; i++)
                {
                    var t0 = Ring(topRadius, height, i);
                    var t1 = Ring(topRadius, height, i + 1);
                    Triangle(topCenter, t0, t1, color, Vector3.Up);
                }
            }
        }

        public void Branch(Vector3 start, Vector3 end, float startRadius, float endRadius, int segments, Color color)
        {
            var axis = end - start;
            var length = axis.Length();
            if (length < 0.0001f)
            {
                return;
            }

            axis /= length;
            var reference = MathF.Abs(axis.Y) > 0.92f ? Vector3.Right : Vector3.Up;
            var side = axis.Cross(reference).Normalized();
            var up = axis.Cross(side).Normalized();
            Vector3 Ring(Vector3 center, float radius, int index)
            {
                var angle = index * MathF.Tau / segments;
                return center + side * (MathF.Cos(angle) * radius) + up * (MathF.Sin(angle) * radius);
            }

            for (var i = 0; i < segments; i++)
            {
                var midAngle = (i + 0.5f) * MathF.Tau / segments;
                var outward = side * MathF.Cos(midAngle) + up * MathF.Sin(midAngle) + axis * 0.1f;
                var b0 = Ring(start, startRadius, i);
                var b1 = Ring(start, startRadius, i + 1);
                if (endRadius > 0.0005f)
                {
                    var t0 = Ring(end, endRadius, i);
                    var t1 = Ring(end, endRadius, i + 1);
                    Triangle(b0, b1, t1, color, outward);
                    Triangle(b0, t1, t0, color, outward);
                }
                else
                {
                    Triangle(b0, b1, end, color, outward);
                }
            }
        }

        public void Blob(Vector3 center, Vector3 radii, int rings, int segments, Color color, float phase = 0f, float shadeJitter = 0.10f)
        {
            Vector3 Point(int ring, int segment)
            {
                var theta = ring / (float)rings * MathF.PI;
                var phi = phase + segment * MathF.Tau / segments;
                var sinTheta = MathF.Sin(theta);
                return center + new Vector3(
                    MathF.Cos(phi) * sinTheta * radii.X,
                    MathF.Cos(theta) * radii.Y,
                    MathF.Sin(phi) * sinTheta * radii.Z);
            }

            Color Shade(int ring, int segment)
            {
                var hash = MathF.Sin((ring * 37.1f + segment * 17.3f + phase * 3.7f) * 12.9898f) * 43758.5453f;
                var unit = hash - MathF.Floor(hash);
                var sideLight = MathF.Cos((segment + 0.5f) / segments * MathF.Tau) * 0.045f;
                var shade = (unit - 0.5f) * 2f * shadeJitter + sideLight;
                return shade >= 0f ? color.Lightened(shade) : color.Darkened(-shade);
            }

            for (var ring = 0; ring < rings; ring++)
            {
                for (var segment = 0; segment < segments; segment++)
                {
                    var a = Point(ring, segment);
                    var b = Point(ring, segment + 1);
                    var c = Point(ring + 1, segment + 1);
                    var d = Point(ring + 1, segment);
                    var outward = (a + b + c + d) * 0.25f - center;
                    Quad(a, b, c, d, Shade(ring, segment), outward);
                }
            }
        }

        public void Box(Vector3 center, Vector3 size, Color color)
        {
            var h = size * 0.5f;
            var p000 = center + new Vector3(-h.X, -h.Y, -h.Z);
            var p100 = center + new Vector3(h.X, -h.Y, -h.Z);
            var p010 = center + new Vector3(-h.X, h.Y, -h.Z);
            var p110 = center + new Vector3(h.X, h.Y, -h.Z);
            var p001 = center + new Vector3(-h.X, -h.Y, h.Z);
            var p101 = center + new Vector3(h.X, -h.Y, h.Z);
            var p011 = center + new Vector3(-h.X, h.Y, h.Z);
            var p111 = center + new Vector3(h.X, h.Y, h.Z);
            Quad(p010, p110, p111, p011, color, Vector3.Up);
            Quad(p000, p001, p101, p100, color, Vector3.Down);
            Quad(p000, p010, p011, p001, color, Vector3.Back);
            Quad(p100, p101, p111, p110, color, Vector3.Forward);
            Quad(p000, p100, p110, p010, color, Vector3.Left);
            Quad(p001, p011, p111, p101, color, Vector3.Right);
        }

        public ArrayMesh Build()
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Godot.Mesh.ArrayType.Max);
            arrays[(int)Godot.Mesh.ArrayType.Vertex] = _vertices.ToArray();
            arrays[(int)Godot.Mesh.ArrayType.Normal] = _normals.ToArray();
            arrays[(int)Godot.Mesh.ArrayType.Color] = _colors.ToArray();
            arrays[(int)Godot.Mesh.ArrayType.Index] = _indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
            return mesh;
        }
    }

    private static Color Tint(Color baseColor, BiomeLook look, float amount = 0.25f) =>
        baseColor.Lerp(look.Land.Lightened(0.10f), amount);

    private static ArrayMesh BuildRockMesh(BiomeLook look)
    {
        var builder = new MeshBuilder();
        var stone = Tint(new Color("6d665b"), look, 0.18f);
        builder.Frustum(new Vector3(0f, -0.05f, 0f), 0.52f, 0.27f, 0.58f, 6, stone, 0.3f);
        builder.Frustum(new Vector3(0.20f, -0.02f, 0.14f), 0.28f, 0.12f, 0.34f, 5, stone.Darkened(0.10f), 1.1f);
        return builder.Build();
    }

    private static ArrayMesh BuildTreeMesh(BiomeLook look)
    {
        var builder = new MeshBuilder();
        var bark = Tint(new Color("4c3a28"), look, 0.12f);
        var barkLight = bark.Lightened(0.14f);
        var barkDark = bark.Darkened(0.18f);
        var needle = Tint(new Color("2f4c34"), look, 0.25f);
        var needleLight = needle.Lightened(0.16f);
        var needleDeep = needle.Darkened(0.14f);

        // Flared root collar and spreading surface roots anchor the trunk.
        builder.Frustum(new Vector3(0f, -0.03f, 0f), 0.19f, 0.105f, 0.22f, 9, barkDark, 0.2f);
        for (var i = 0; i < 4; i++)
        {
            var angle = i * MathF.Tau / 4f + 0.45f;
            var dir = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
            builder.Branch(new Vector3(0f, 0.10f, 0f) + dir * 0.04f, new Vector3(0f, 0.01f, 0f) + dir * 0.24f, 0.055f, 0.014f, 5, barkDark);
        }

        // Tapered, slightly crooked trunk with faceted bark bands.
        var trunkPoints = new[]
        {
            new Vector3(0f, 0.08f, 0f),
            new Vector3(0.018f, 0.42f, 0.012f),
            new Vector3(-0.014f, 0.78f, 0.020f),
            new Vector3(0.012f, 1.12f, 0.005f),
            new Vector3(0f, 1.48f, 0f)
        };
        var trunkRadii = new[] { 0.105f, 0.086f, 0.068f, 0.050f, 0.028f };
        for (var i = 0; i < trunkPoints.Length - 1; i++)
        {
            builder.Branch(trunkPoints[i], trunkPoints[i + 1], trunkRadii[i], trunkRadii[i + 1], 8, i % 2 == 0 ? bark : barkLight);
        }

        // Five dense, overlapping needle tiers with drooping bough whorls.
        var tierBase = new[] { 0.42f, 0.63f, 0.83f, 1.02f, 1.20f, 1.37f };
        var tierRadius = new[] { 0.47f, 0.42f, 0.36f, 0.30f, 0.23f, 0.15f };
        var tierHeight = new[] { 0.42f, 0.40f, 0.38f, 0.35f, 0.32f, 0.42f };
        var tierColors = new[] { needle, needleDeep, needle, needleLight, needle, needleLight };
        var tierSegments = new[] { 11, 11, 10, 10, 9, 8 };
        for (var i = 0; i < tierBase.Length; i++)
        {
            var yaw = i * 0.37f;
            var topRadius = i == tierBase.Length - 1 ? 0f : tierRadius[i] * 0.32f;
            builder.Frustum(new Vector3(0f, tierBase[i], 0f), tierRadius[i], topRadius, tierHeight[i], tierSegments[i], tierColors[i], yaw);

            var boughCount = i < 4 ? 6 : 5;
            for (var b = 0; b < boughCount; b++)
            {
                var angle = yaw + b * MathF.Tau / boughCount + (i % 2) * 0.2f;
                var dir = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
                var start = new Vector3(0f, tierBase[i] + tierHeight[i] * 0.42f, 0f) + dir * (tierRadius[i] * 0.26f);
                var end = new Vector3(
                    dir.X * tierRadius[i] * 1.18f,
                    tierBase[i] - 0.06f + (b % 2) * 0.035f,
                    dir.Z * tierRadius[i] * 1.18f);
                builder.Branch(start, end, 0.052f, 0.006f, 4, b % 2 == 0 ? needleLight : needle);
            }
        }

        return builder.Build();
    }

    private static ArrayMesh BuildBroadleafTreeMesh(BiomeLook look)
    {
        var builder = new MeshBuilder();
        var bark = Tint(new Color("5a4530"), look, 0.12f);
        var barkLight = bark.Lightened(0.15f);
        var barkDark = bark.Darkened(0.18f);
        var leaf = Tint(new Color("3f6238"), look, 0.28f);
        var leafLight = leaf.Lightened(0.18f);
        var leafDeep = leaf.Darkened(0.16f);

        builder.Frustum(new Vector3(0f, -0.03f, 0f), 0.17f, 0.10f, 0.20f, 8, barkDark, 0.1f);
        for (var i = 0; i < 4; i++)
        {
            var angle = i * MathF.Tau / 4f + 0.2f;
            var dir = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
            builder.Branch(new Vector3(0f, 0.09f, 0f) + dir * 0.03f, new Vector3(0f, 0.01f, 0f) + dir * 0.22f, 0.05f, 0.012f, 5, barkDark);
        }

        var trunkPoints = new[]
        {
            new Vector3(0f, 0.08f, 0f),
            new Vector3(0.02f, 0.40f, 0.01f),
            new Vector3(-0.02f, 0.74f, 0.025f),
            new Vector3(0f, 1.04f, 0f)
        };
        var trunkRadii = new[] { 0.10f, 0.082f, 0.064f, 0.046f };
        for (var i = 0; i < trunkPoints.Length - 1; i++)
        {
            builder.Branch(trunkPoints[i], trunkPoints[i + 1], trunkRadii[i], trunkRadii[i + 1], 8, i % 2 == 0 ? bark : barkLight);
        }

        // Main limbs fork out from the upper trunk into a rounded crown.
        var limbEnds = new[]
        {
            new Vector3(0.36f, 1.38f, 0.10f),
            new Vector3(-0.34f, 1.42f, -0.12f),
            new Vector3(0.10f, 1.44f, -0.36f),
            new Vector3(-0.08f, 1.50f, 0.32f),
            new Vector3(0.04f, 1.68f, -0.04f)
        };
        for (var i = 0; i < limbEnds.Length; i++)
        {
            var start = trunkPoints[2 + (i % 2)] + new Vector3(0f, 0.06f, 0f);
            builder.Branch(start, limbEnds[i], 0.048f, 0.020f, 6, i % 2 == 0 ? bark : barkLight);
            var twigDir = new Vector3(limbEnds[i].X * 0.25f, 0.16f, limbEnds[i].Z * 0.25f);
            builder.Branch(limbEnds[i], limbEnds[i] + twigDir, 0.020f, 0.006f, 5, barkLight);
        }

        var lobes = new (Vector3 Center, Vector3 Radii, Color Color)[]
        {
            (new Vector3(0f, 1.56f, 0f), new Vector3(0.44f, 0.32f, 0.42f), leaf),
            (new Vector3(0.34f, 1.44f, 0.08f), new Vector3(0.34f, 0.27f, 0.33f), leafLight),
            (new Vector3(-0.32f, 1.48f, -0.10f), new Vector3(0.35f, 0.28f, 0.33f), leaf),
            (new Vector3(0.08f, 1.38f, -0.32f), new Vector3(0.30f, 0.25f, 0.31f), leafDeep),
            (new Vector3(-0.12f, 1.64f, 0.18f), new Vector3(0.29f, 0.24f, 0.30f), leafLight),
            (new Vector3(0.22f, 1.68f, -0.12f), new Vector3(0.27f, 0.23f, 0.28f), leaf),
            (new Vector3(-0.22f, 1.66f, 0.14f), new Vector3(0.26f, 0.22f, 0.27f), leafDeep),
            (new Vector3(0.01f, 1.83f, 0.01f), new Vector3(0.25f, 0.21f, 0.25f), leafLight)
        };
        for (var i = 0; i < lobes.Length; i++)
        {
            var lobe = lobes[i];
            builder.Blob(lobe.Center, lobe.Radii, 5, 9, lobe.Color, i * 0.73f, 0.11f);
        }

        return builder.Build();
    }

    private static ArrayMesh BuildPillarMesh(BiomeLook look)
    {
        var builder = new MeshBuilder();
        var stone = Tint(new Color("7f7a6c"), look, 0.18f);
        var bronze = Tint(new Color("9b7b3f"), look, 0.12f);
        builder.Box(new Vector3(0f, 0.08f, 0f), new Vector3(0.40f, 0.16f, 0.40f), stone.Darkened(0.12f));
        builder.Frustum(new Vector3(0f, 0.16f, 0f), 0.17f, 0.125f, 1.10f, 6, stone);
        builder.Frustum(new Vector3(0f, 1.23f, 0f), 0.23f, 0.19f, 0.105f, 6, bronze);
        builder.Box(new Vector3(0f, 1.38f, 0f), new Vector3(0.30f, 0.06f, 0.30f), stone);
        builder.Frustum(new Vector3(0f, 1.41f, 0f), 0.08f, 0.0f, 0.20f, 4, bronze, 0.78f);
        return builder.Build();
    }

    private static ArrayMesh BuildReedMesh(BiomeLook look)
    {
        var builder = new MeshBuilder();
        var pad = Tint(new Color("3e5d3d"), look, 0.20f);
        var reed = Tint(new Color("628348"), look, 0.18f);
        var reedTip = Tint(new Color("9a9a55"), look, 0.10f);
        builder.Frustum(new Vector3(0f, 0.0f, 0f), 0.24f, 0.22f, 0.035f, 8, pad);
        builder.Frustum(new Vector3(-0.06f, 0.02f, 0.02f), 0.022f, 0.010f, 0.48f, 4, reed);
        builder.Frustum(new Vector3(0.05f, 0.02f, -0.04f), 0.020f, 0.008f, 0.40f, 4, reed, 0.9f);
        builder.Frustum(new Vector3(0.01f, 0.02f, 0.07f), 0.018f, 0.006f, 0.34f, 4, reed, 1.7f);
        builder.Frustum(new Vector3(-0.02f, 0.46f, 0.02f), 0.028f, 0.0f, 0.14f, 4, reedTip);
        return builder.Build();
    }

    private static ArrayMesh BuildGrassMesh(BiomeLook look)
    {
        var builder = new MeshBuilder();
        var grass = Tint(new Color("566e3f"), look, 0.32f);
        var grassLight = grass.Lightened(0.10f);
        builder.Frustum(new Vector3(0f, 0f, 0f), 0.020f, 0.004f, 0.22f, 3, grass);
        builder.Frustum(new Vector3(0.06f, 0f, 0.03f), 0.018f, 0.003f, 0.18f, 3, grassLight, 0.5f);
        builder.Frustum(new Vector3(-0.05f, 0f, 0.04f), 0.017f, 0.003f, 0.16f, 3, grass, 1.1f);
        builder.Frustum(new Vector3(0.01f, 0f, -0.06f), 0.016f, 0.003f, 0.19f, 3, grassLight, 1.9f);
        return builder.Build();
    }

    private static ArrayMesh BuildMushroomMesh(BiomeLook look)
    {
        var builder = new MeshBuilder();
        var stem = Tint(new Color("d8d3b0"), look, 0.18f);
        var cap = Tint(new Color("2f9b78"), look, 0.22f).Lightened(0.12f);
        var glow = Tint(new Color("8fffe0"), look, 0.10f);
        builder.Frustum(new Vector3(0f, 0f, 0f), 0.12f, 0.065f, 0.44f, 7, stem);
        builder.Blob(new Vector3(0f, 0.50f, 0f), new Vector3(0.34f, 0.16f, 0.34f), 4, 9, cap, 0.3f, 0.12f);
        builder.Blob(new Vector3(0.02f, 0.52f, -0.01f), new Vector3(0.23f, 0.11f, 0.23f), 3, 8, glow, 1.1f, 0.08f);
        builder.Frustum(new Vector3(0.20f, 0.02f, 0.08f), 0.065f, 0.015f, 0.22f, 5, stem.Lightened(0.08f), 0.4f);
        builder.Blob(new Vector3(0.20f, 0.27f, 0.08f), new Vector3(0.15f, 0.08f, 0.15f), 3, 8, cap.Lightened(0.15f), 0.9f, 0.10f);
        return builder.Build();
    }

    private static ArrayMesh BuildMonumentMesh(BiomeLook look)
    {
        var builder = new MeshBuilder();
        var stone = Tint(new Color("8b7a5a"), look, 0.20f);
        var stoneDark = stone.Darkened(0.18f);
        var gold = Tint(new Color("e2b85f"), look, 0.10f);
        builder.Box(new Vector3(0f, 0.10f, 0f), new Vector3(0.52f, 0.20f, 0.52f), stoneDark);
        builder.Frustum(new Vector3(0f, 0.20f, 0f), 0.22f, 0.15f, 0.32f, 6, stone);
        builder.Frustum(new Vector3(0f, 0.50f, 0f), 0.15f, 0.085f, 1.28f, 4, stone.Lightened(0.05f), 0.78f);
        builder.Frustum(new Vector3(0f, 1.76f, 0f), 0.15f, 0.05f, 0.22f, 4, gold, 0.78f);
        builder.Box(new Vector3(0f, 1.52f, 0f), new Vector3(0.36f, 0.06f, 0.36f), gold);
        builder.Box(new Vector3(0f, 0.66f, 0f), new Vector3(0.42f, 0.05f, 0.42f), gold.Darkened(0.08f));
        for (var i = 0; i < 4; i++)
        {
            var angle = i * MathF.Tau / 4f + MathF.PI * 0.25f;
            var dir = new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle));
            builder.Branch(dir * 0.42f + new Vector3(0f, 1.70f, 0f), dir * 0.28f + new Vector3(0f, 1.70f, 0f), 0.025f, 0.012f, 4, gold);
        }
        return builder.Build();
    }

    private static ArrayMesh BuildShardMesh(BiomeLook look)
    {
        var builder = new MeshBuilder();
        var crystal = Tint(new Color("b8d9e8"), look, 0.16f);
        var glow = crystal.Lightened(0.30f);
        var dark = crystal.Darkened(0.12f);
        builder.Frustum(new Vector3(0f, -0.05f, 0f), 0.15f, 0.015f, 0.90f, 4, crystal, 0.4f);
        builder.Frustum(new Vector3(0.18f, 0f, 0.08f), 0.09f, 0.008f, 0.58f, 4, glow, 1.0f);
        builder.Frustum(new Vector3(-0.14f, 0.02f, -0.10f), 0.085f, 0.006f, 0.44f, 4, dark, 1.8f);
        builder.Frustum(new Vector3(0.02f, 0.66f, -0.03f), 0.055f, 0.010f, 0.28f, 4, glow, 2.4f);
        return builder.Build();
    }

    private static ArrayMesh BuildCairnMesh(BiomeLook look)
    {
        var builder = new MeshBuilder();
        var stone = Tint(new Color("777164"), look, 0.16f);
        var lantern = Tint(new Color("e1ae55"), look, 0.05f);
        builder.Frustum(Vector3.Zero, 0.20f, 0.15f, 0.18f, 6, stone);
        builder.Frustum(new Vector3(0f, 0.18f, 0f), 0.15f, 0.11f, 0.14f, 6, stone.Lightened(0.06f), 0.4f);
        builder.Frustum(new Vector3(0f, 0.32f, 0f), 0.115f, 0.07f, 0.34f, 6, stone.Darkened(0.10f));
        builder.Frustum(new Vector3(0f, 0.66f, 0f), 0.09f, 0.0f, 0.14f, 6, stone);
        builder.Frustum(new Vector3(0f, 0.82f, 0f), 0.06f, 0.0f, 0.16f, 5, lantern);
        return builder.Build();
    }
}
