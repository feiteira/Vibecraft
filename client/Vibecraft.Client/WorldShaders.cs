using Godot;

namespace Vibecraft.Client;

/// <summary>
/// Biome palettes and procedural spatial shaders for the Phase 2 world overhaul.
/// The shaders stay dependency-free (no external texture assets) so headless CI and
/// exported builds render identically and deterministically.
/// </summary>
internal static class WorldShaders
{
    public const string Terrain = """
        shader_type spatial;
        render_mode cull_disabled;

        uniform sampler2D fog_tex : filter_linear, repeat_disable;
        uniform vec2 fog_world_size = vec2(48.0, 48.0);
        uniform vec3 fog_color = vec3(0.030, 0.045, 0.070);
        uniform sampler2D terrain_mask_tex : filter_linear, repeat_disable;
        uniform vec2 mask_world_min = vec2(-20.0, -20.0);
        uniform vec2 mask_world_size = vec2(88.0, 64.0);
        uniform vec2 playable_size = vec2(48.0, 48.0);
        uniform float water_level = -0.08;
        uniform vec3 land_color = vec3(0.28, 0.40, 0.25);
        uniform vec3 secondary_color = vec3(0.42, 0.37, 0.25);
        uniform vec3 cliff_color = vec3(0.36, 0.37, 0.39);
        uniform vec3 shore_color = vec3(0.55, 0.47, 0.34);
        uniform vec3 shallow_bed_color = vec3(0.25, 0.49, 0.47);
        uniform vec3 deep_bed_color = vec3(0.12, 0.27, 0.33);
        uniform vec3 road_color = vec3(0.52, 0.45, 0.34);
        uniform vec3 accent_color = vec3(0.85, 0.72, 0.42);
        uniform float accent_strength = 0.0;
        uniform int terrain_style = 0;
        uniform float u_quiet_intensity = 0.0;
        uniform vec3 u_tint_override = vec3(1.0, 1.0, 1.0);
        uniform float u_tint_strength = 0.0;
        uniform float u_fog_override = 0.0;
        uniform vec4 u_quiet_zone_centers[8];
        uniform vec4 u_quiet_zone_radii[8];

        varying vec3 v_world;
        varying vec3 v_world_normal;

        float hash21(vec2 p) {
            p = fract(p * vec2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return fract(p.x * p.y);
        }

        float value_noise(vec2 p) {
            vec2 i = floor(p);
            vec2 f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = hash21(i);
            float b = hash21(i + vec2(1.0, 0.0));
            float c = hash21(i + vec2(0.0, 1.0));
            float d = hash21(i + vec2(1.0, 1.0));
            return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
        }

        float fbm(vec2 p) {
            float value = 0.0;
            float amplitude = 0.5;
            for (int i = 0; i < 3; i++) {
                value += amplitude * value_noise(p);
                p = p * 2.07 + vec2(11.7, 5.3);
                amplitude *= 0.5;
            }
            return value;
        }

        float quiet_zone_field(vec2 p) {
            float field = 0.0;
            for (int i = 0; i < 8; i++) {
                float radius = u_quiet_zone_radii[i].x;
                if (radius <= 0.001) {
                    continue;
                }
                float dist = distance(p, u_quiet_zone_centers[i].xy);
                float inside = 1.0 - smoothstep(radius * 0.65, radius, dist);
                float fringe = smoothstep(radius * 0.80, radius, dist) * (1.0 - smoothstep(radius, radius * 1.10, dist));
                field = max(field, clamp(inside * 0.85 + fringe * 0.55, 0.0, 1.0));
            }
            return field;
        }

        void vertex() {
            v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
        }

        void fragment() {
            vec2 p = v_world.xz;
            float quiet_local_raw = quiet_zone_field(p);
            float quiet_global = clamp(u_quiet_intensity, 0.0, 1.0);
            if (quiet_local_raw > 0.001) {
                p += (vec2(fbm(p * 1.7 + vec2(TIME * 0.7, 3.1)), fbm(p * 1.7 + vec2(7.4, TIME * 0.6))) - 0.5) * 0.55 * quiet_local_raw * quiet_global;
            }
            float macro = fbm(p * 0.32);
            float micro = fbm(p * 1.75 + vec2(13.2, 7.7));
            float detail = value_noise(p * 4.7 + vec2(3.1, 8.2));
            vec2 warp = (vec2(fbm(p * 0.55), fbm(p * 0.55 + vec2(31.4, 17.2))) - 0.5) * 0.65;
            vec2 mask_uv = clamp((p + warp - mask_world_min) / mask_world_size, vec2(0.0), vec2(1.0));
            vec4 mask = texture(terrain_mask_tex, mask_uv);
            float height = v_world.y;
            float slope = 1.0 - clamp(normalize(v_world_normal).y, 0.0, 1.0);

            // 1. Base ground with dual-scale rotated painterly sampling.
            mat2 rot = mat2(vec2(0.8, -0.6), vec2(0.6, 0.8));
            float coarse = value_noise(rot * p * 2.15 + vec2(4.2, 9.1));
            float fine = value_noise(rot * p * 5.6 + vec2(17.3, 2.4));
            vec3 color = land_color * (0.84 + macro * 0.28) * (0.90 + 0.14 * coarse + 0.07 * fine);
            color += vec3(0.016, 0.030, 0.012) * smoothstep(0.56, 0.86, micro);
            color += vec3(0.022, 0.018, 0.008) * smoothstep(0.62, 0.90, fbm(p * 0.8 + vec2(4.0, 9.0)));

            // 2. Secondary ground on higher plateaus and mossy hollows.
            float highland = smoothstep(0.35, 1.9, height);
            float secondary_mix = clamp(smoothstep(0.38, 0.70, macro) * 0.55 + highland * 0.45, 0.0, 1.0);
            vec3 secondary = secondary_color * (0.84 + 0.30 * macro) * (0.92 + 0.12 * fine);
            color = mix(color, secondary, secondary_mix);

            // 3. Slope-driven cliff rock strata with dark foot ambient occlusion.
            float rock_mask = smoothstep(0.10, 0.34, slope + mask.g * 0.22);
            float strata = fbm(vec2(p.x * 0.55 + p.y * 0.35, height * 5.5 + p.x * 0.45));
            vec3 rock = cliff_color * (0.60 + 0.48 * strata);
            rock += vec3(0.045, 0.048, 0.052) * smoothstep(0.60, 0.90, micro);
            float foot_ao = smoothstep(-0.15, 0.55, height) * (1.0 - smoothstep(0.8, 2.3, height));
            rock *= mix(0.66, 1.0, foot_ao);
            color = mix(color, rock, clamp(rock_mask, 0.0, 1.0));

            // 4. Wet shore sand / river pebbles near water level and pebble beds underwater.
            float shore_band = 1.0 - smoothstep(0.02, 0.24, abs(height - (water_level + 0.02)));
            vec3 pebble = shore_color * (0.78 + 0.34 * fbm(p * 2.6));
            pebble += vec3(0.03, 0.028, 0.02) * smoothstep(0.62, 0.88, micro);
            color = mix(color, pebble, clamp(shore_band * 0.85, 0.0, 1.0));
            float underwater = 1.0 - smoothstep(water_level - 0.12, water_level + 0.02, height);
            float depth_factor = clamp((water_level - height) / 0.77, 0.0, 1.0);
            vec3 bed = mix(shallow_bed_color * (0.80 + 0.30 * micro), deep_bed_color * (0.74 + 0.26 * macro), smoothstep(0.15, 0.70, depth_factor));
            color = mix(color, bed, clamp(underwater, 0.0, 1.0));

            // 5. Worn footpaths / precursor causeways from the auto road mask.
            float road_noise = fbm(p * 3.2 + vec2(5.0, 1.0));
            float road = smoothstep(0.34, 0.74, mask.b * (0.78 + 0.36 * road_noise));
            vec3 road_col = road_color * (0.82 + 0.26 * fbm(p * 5.1 + vec2(1.0, 7.0)));
            float cobble = smoothstep(0.42, 0.72, value_noise(rot * p * 4.5));
            road_col *= 0.86 + 0.20 * cobble;
            color = mix(color, road_col, clamp(road * 0.86, 0.0, 1.0));

            // Race map-style surface language (layered on land, never over deep water).
            if (accent_strength > 0.001 && underwater < 0.55) {
                if (terrain_style == 1) {
                    // Origin Land: sunlit field furrows and scattered wildflower flecks.
                    float field_wave = fbm(p * 0.58 + vec2(3.1, 7.4));
                    float furrow = smoothstep(0.36, 0.64, abs(fract(p.x * 0.42 + p.y * 0.22 + field_wave * 1.35) - 0.5));
                    float blossom = smoothstep(0.78, 0.92, value_noise(p * 9.5 + vec2(5.2, 1.8)));
                    color = mix(color, accent_color * (0.86 + 0.22 * macro), clamp((furrow * 0.11 + blossom * 0.20) * accent_strength, 0.0, 0.5));
                } else if (terrain_style == 2) {
                    // Heartgrove: glowing mycelial veins and bioluminescent spore patches.
                    float vein_field = fbm(p * 0.85 + vec2(8.2, 2.6));
                    float vein = 1.0 - smoothstep(0.015, 0.075, abs(fract(vein_field * 4.5) - 0.5));
                    float spore = smoothstep(0.68, 0.86, micro) * smoothstep(0.42, 0.78, value_noise(p * 5.4 + vec2(2.2, 9.6)));
                    color += accent_color * clamp((vein * 0.22 + spore * 0.26) * accent_strength, 0.0, 0.6);
                } else if (terrain_style == 3) {
                    // Chorus Sanctum: inlaid bronze-gold geometric paving and diamond motifs.
                    vec2 tile = abs(fract(p * 0.28 + vec2(0.5)) - 0.5);
                    float grid = smoothstep(0.455, 0.495, max(tile.x, tile.y));
                    float diamond_field = abs(fract(p.x * 0.18 + p.y * 0.18) - 0.5) + abs(fract(p.x * 0.18 - p.y * 0.18 + 0.25) - 0.5);
                    float inlay = 1.0 - smoothstep(0.028, 0.075, abs(diamond_field - 0.5));
                    color = mix(color, accent_color * (0.82 + 0.20 * macro), clamp((grid * 0.10 + inlay * 0.18) * accent_strength, 0.0, 0.55));
                } else if (terrain_style == 4) {
                    // Thin Margin: drafting rulings, contour lines and sketched margin glitches.
                    float contour_field = fbm(p * 0.52 + vec2(2.6, 6.1));
                    float contour = 1.0 - smoothstep(0.018, 0.07, abs(fract(contour_field * 5.2) - 0.5));
                    float ruling = smoothstep(0.482, 0.498, abs(fract(p.x * 0.21 + p.y * 0.04) - 0.5));
                    float glitch = smoothstep(0.74, 0.90, value_noise(vec2(p.x * 0.8, p.y * 13.0)));
                    color = mix(color, accent_color, clamp((contour * 0.15 + ruling * 0.14 + glitch * 0.09) * accent_strength, 0.0, 0.55));
                }
            }

            // Playable boundary survey line + misty dusk vignette on the horizon skirt.
            vec2 inside = step(vec2(0.0), p) * step(p, playable_size);
            float inside_map = inside.x * inside.y;
            vec2 edge_dist = min(p, playable_size - p);
            float boundary_dist = min(edge_dist.x, edge_dist.y);
            float boundary_line = (1.0 - smoothstep(0.02, 0.11, abs(boundary_dist - 0.07))) * inside_map;
            color = mix(color, vec3(0.82, 0.72, 0.48), boundary_line * 0.42);
            vec2 over = max(vec2(0.0), max(-p, p - playable_size));
            float outside = clamp(max(over.x, over.y), 0.0, 1.0);
            float outside_fade = smoothstep(0.0, 2.2, outside);
            color = mix(color, color * 0.66 + vec3(0.015, 0.022, 0.040), outside_fade * 0.55);

            float roughness = mix(0.94, 0.98, rock_mask);
            roughness = mix(roughness, 0.40, clamp(shore_band * 0.9, 0.0, 1.0));
            roughness = mix(roughness, 0.86, clamp(road * 0.55, 0.0, 1.0));
            roughness = mix(roughness, 0.88, clamp(underwater, 0.0, 1.0));

            float quiet_local = quiet_local_raw * quiet_global;
            float quiet = clamp(quiet_global * 0.55 + quiet_local, 0.0, 1.0);
            if (quiet > 0.001) {
                float luma = dot(color, vec3(0.299, 0.587, 0.114));
                float flicker = 0.82 + 0.18 * sin(TIME * 7.0 + p.x * 3.1 + p.y * 4.7);
                vec3 quiet_color = mix(vec3(luma), vec3(0.19, 0.20, 0.44), 0.58) * flicker;
                color = mix(color, quiet_color, quiet * 0.72);
            }
            if (u_tint_strength > 0.001) {
                color *= mix(vec3(1.0), u_tint_override, clamp(u_tint_strength, 0.0, 1.0));
            }

            float fog = 0.0;
            if (inside_map > 0.5) {
                fog = texture(fog_tex, clamp(p / fog_world_size, vec2(0.0), vec2(1.0))).r;
            }
            fog *= (1.0 - clamp(u_fog_override, 0.0, 1.0));
            color = mix(color, fog_color, clamp(fog, 0.0, 1.0));

            ALBEDO = color;
            ROUGHNESS = roughness;
            SPECULAR = 0.12;
            METALLIC = 0.0;
        }
        """;

    public const string Water = """
        shader_type spatial;
        render_mode blend_mix, depth_draw_never, cull_disabled;

        uniform sampler2D fog_tex : filter_linear, repeat_disable;
        uniform vec2 fog_world_size = vec2(48.0, 48.0);
        uniform vec3 fog_color = vec3(0.030, 0.045, 0.070);
        uniform sampler2D terrain_height_tex : filter_linear, repeat_disable;
        uniform sampler2D terrain_mask_tex : filter_linear, repeat_disable;
        uniform vec2 mask_world_min = vec2(-20.0, -20.0);
        uniform vec2 mask_world_size = vec2(88.0, 64.0);
        uniform vec2 playable_size = vec2(48.0, 48.0);
        uniform float water_level = -0.08;
        uniform vec3 shallow_color = vec3(0.31, 0.68, 0.66);
        uniform vec3 wading_color = vec3(0.24, 0.59, 0.63);
        uniform vec3 deep_color = vec3(0.07, 0.21, 0.35);
        uniform vec3 foam_color = vec3(0.88, 0.97, 0.94);
        uniform float u_quiet_intensity = 0.0;
        uniform vec3 u_tint_override = vec3(1.0, 1.0, 1.0);
        uniform float u_tint_strength = 0.0;
        uniform float u_fog_override = 0.0;
        uniform vec4 u_quiet_zone_centers[8];
        uniform vec4 u_quiet_zone_radii[8];

        varying vec3 v_world;

        float hash21(vec2 p) {
            p = fract(p * vec2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return fract(p.x * p.y);
        }

        float value_noise(vec2 p) {
            vec2 i = floor(p);
            vec2 f = fract(p);
            f = f * f * (3.0 - 2.0 * f);
            float a = hash21(i);
            float b = hash21(i + vec2(1.0, 0.0));
            float c = hash21(i + vec2(0.0, 1.0));
            float d = hash21(i + vec2(1.0, 1.0));
            return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
        }

        float fbm(vec2 p) {
            float value = 0.0;
            float amplitude = 0.5;
            for (int i = 0; i < 3; i++) {
                value += amplitude * value_noise(p);
                p = p * 2.03 + vec2(7.1, 3.4);
                amplitude *= 0.5;
            }
            return value;
        }

        float quiet_zone_field(vec2 p) {
            float field = 0.0;
            for (int i = 0; i < 8; i++) {
                float radius = u_quiet_zone_radii[i].x;
                if (radius <= 0.001) {
                    continue;
                }
                float dist = distance(p, u_quiet_zone_centers[i].xy);
                float inside = 1.0 - smoothstep(radius * 0.65, radius, dist);
                float fringe = smoothstep(radius * 0.80, radius, dist) * (1.0 - smoothstep(radius, radius * 1.10, dist));
                field = max(field, clamp(inside * 0.85 + fringe * 0.55, 0.0, 1.0));
            }
            return field;
        }

        void vertex() {
            v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
        }

        void fragment() {
            vec2 p = v_world.xz;
            float quiet_local = quiet_zone_field(p) * clamp(u_quiet_intensity, 0.0, 1.0);
            float quiet_global = clamp(u_quiet_intensity, 0.0, 1.0);
            vec2 muv = clamp((p - mask_world_min) / mask_world_size, vec2(0.0), vec2(1.0));
            float terrain_height = texture(terrain_height_tex, muv).r;
            float depth = water_level - terrain_height;
            if (depth < 0.0) {
                discard;
            }

            float t = TIME * 0.55;
            float ripple = fbm(p * 1.35 + vec2(t * 0.32, -t * 0.20)) - 0.5;
            float ripple2 = fbm(p * 2.7 + vec2(-t * 0.26, t * 0.38)) - 0.5;
            float depth_ripple = depth + ripple * 0.035;

            vec3 color = shallow_color;
            float shallow_mix = smoothstep(0.02, 0.18, depth_ripple);
            float deep_mix = smoothstep(0.22, 0.46, depth_ripple);
            color = mix(shallow_color, wading_color, shallow_mix);
            color = mix(color, deep_color, deep_mix);

            // Caustics over the pebbled riverbed in clear shallows.
            float c1 = sin((p.x + ripple * 0.9) * 8.0 + t * 1.9);
            float c2 = cos((p.y + ripple2 * 0.9) * 7.0 - t * 1.5);
            float caustic = pow(max(0.0, 0.5 + 0.5 * c1 * c2), 4.0);
            color += vec3(0.20, 0.34, 0.30) * caustic * (1.0 - deep_mix) * 0.9;

            // Deep water dual-scrolling ripples and sun glints.
            float wave = smoothstep(0.46, 0.88, ripple2 + 0.45);
            color += vec3(0.07, 0.14, 0.17) * wave * (0.28 + deep_mix * 0.50);
            float band = sin((p.x * 0.65 - p.y * 0.45) * 4.0 + t * 3.2 + ripple * 3.0);
            color += vec3(0.035, 0.055, 0.070) * smoothstep(0.75, 1.0, band) * deep_mix;
            float glint = pow(max(0.0, 0.5 + 0.5 * sin(p.x * 2.7 + t * 1.1) * sin(p.y * 2.3 - t * 0.8)), 12.0);
            color += vec3(0.45, 0.62, 0.68) * glint * deep_mix * 0.25;

            // Animated undulating foam rim hugging the curved shoreline.
            float edge_noise = fbm(p * 3.1 + vec2(t * 0.42, t * 0.26));
            float wave_wobble = 0.12 + 0.035 * sin(t * 2.1 + p.x * 1.7 + p.y * 1.3);
            float foam_band = 1.0 - smoothstep(0.0, wave_wobble, depth_ripple);
            float foam = foam_band * smoothstep(0.18, 0.62, edge_noise + 0.22);
            float foam_rim = (1.0 - smoothstep(0.015, 0.085, abs(depth_ripple - 0.065))) * 0.34;
            float foam_mask = clamp(foam * 0.90 + foam_rim * smoothstep(0.20, 0.70, edge_noise + 0.20), 0.0, 1.0);
            color = mix(color, foam_color, foam_mask);

            float quiet = clamp(quiet_global * 0.55 + quiet_local, 0.0, 1.0);
            if (quiet > 0.001) {
                float luma = dot(color, vec3(0.299, 0.587, 0.114));
                float flicker = 0.82 + 0.18 * sin(TIME * 7.0 + p.x * 3.1 + p.y * 4.7);
                vec3 quiet_color = mix(vec3(luma), vec3(0.19, 0.20, 0.44), 0.58) * flicker;
                color = mix(color, quiet_color, quiet * 0.72);
            }
            if (u_tint_strength > 0.001) {
                color *= mix(vec3(1.0), u_tint_override, clamp(u_tint_strength, 0.0, 1.0));
            }

            vec2 inside = step(vec2(0.0), p) * step(p, playable_size);
            float fog = 0.0;
            if (inside.x * inside.y > 0.5) {
                fog = texture(fog_tex, clamp(p / fog_world_size, vec2(0.0), vec2(1.0))).r;
            }
            fog *= (1.0 - clamp(u_fog_override, 0.0, 1.0));
            color = mix(color, fog_color, clamp(fog, 0.0, 1.0));

            float alpha = mix(0.58, 0.94, deep_mix);
            alpha = max(alpha, foam_mask * 0.92);
            alpha = mix(alpha, 0.98, clamp(fog, 0.0, 1.0));
            ALBEDO = color;
            EMISSION = color * 0.28;
            ROUGHNESS = 0.13;
            SPECULAR = 0.78;
            METALLIC = 0.0;
            ALPHA = clamp(alpha, 0.0, 1.0);
        }
        """;

    public const string Prop = """
        shader_type spatial;
        render_mode cull_disabled;

        uniform sampler2D fog_tex : filter_linear, repeat_disable;
        uniform vec2 fog_world_size = vec2(48.0, 48.0);
        uniform vec3 fog_color = vec3(0.030, 0.045, 0.070);
        uniform vec2 playable_size = vec2(48.0, 48.0);
        uniform vec3 tint = vec3(1.0, 1.0, 1.0);
        uniform float roughness = 0.88;
        uniform float emission_strength = 0.0;
        uniform float u_quiet_intensity = 0.0;
        uniform vec3 u_tint_override = vec3(1.0, 1.0, 1.0);
        uniform float u_tint_strength = 0.0;
        uniform float u_fog_override = 0.0;
        uniform vec4 u_quiet_zone_centers[8];
        uniform vec4 u_quiet_zone_radii[8];

        varying vec3 v_world;
        varying vec3 v_color;

        float quiet_zone_field(vec2 p) {
            float field = 0.0;
            for (int i = 0; i < 8; i++) {
                float radius = u_quiet_zone_radii[i].x;
                if (radius <= 0.001) {
                    continue;
                }
                float dist = distance(p, u_quiet_zone_centers[i].xy);
                float inside = 1.0 - smoothstep(radius * 0.65, radius, dist);
                float fringe = smoothstep(radius * 0.80, radius, dist) * (1.0 - smoothstep(radius, radius * 1.10, dist));
                field = max(field, clamp(inside * 0.85 + fringe * 0.55, 0.0, 1.0));
            }
            return field;
        }

        void vertex() {
            v_color = COLOR.rgb;
            v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
        }

        void fragment() {
            vec2 p = v_world.xz;
            float quiet_global = clamp(u_quiet_intensity, 0.0, 1.0);
            float quiet_local = quiet_zone_field(p) * quiet_global;
            float quiet = clamp(quiet_global * 0.55 + quiet_local, 0.0, 1.0);
            vec2 inside = step(vec2(0.0), p) * step(p, playable_size);
            float fog = 0.0;
            if (inside.x * inside.y > 0.5) {
                fog = texture(fog_tex, clamp(p / fog_world_size, vec2(0.0), vec2(1.0))).r;
            }
            vec3 color = v_color * tint;
            if (quiet > 0.001) {
                float luma = dot(color, vec3(0.299, 0.587, 0.114));
                float flicker = 0.82 + 0.18 * sin(TIME * 7.0 + p.x * 3.1 + p.y * 4.7);
                vec3 quiet_color = mix(vec3(luma), vec3(0.19, 0.20, 0.44), 0.58) * flicker;
                color = mix(color, quiet_color, quiet * 0.72);
            }
            if (u_tint_strength > 0.001) {
                color *= mix(vec3(1.0), u_tint_override, clamp(u_tint_strength, 0.0, 1.0));
            }
            fog *= (1.0 - clamp(u_fog_override, 0.0, 1.0));
            color = mix(color, fog_color, clamp(fog, 0.0, 1.0));
            ALBEDO = color;
            ROUGHNESS = roughness;
            SPECULAR = 0.10;
            METALLIC = 0.0;
            EMISSION = color * emission_strength;
        }
        """;

    public const string FoamRing = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_disabled;

        uniform vec4 foam_color = vec4(0.88, 0.97, 0.94, 0.78);

        void fragment() {
            vec2 d = UV * 2.0 - 1.0;
            float r = length(d);
            float ring = smoothstep(0.55, 0.70, r) * (1.0 - smoothstep(0.80, 0.98, r));
            float wobble = 0.72 + 0.28 * sin(TIME * 1.8 + atan(d.y, d.x) * 5.0 + r * 8.0);
            float alpha = ring * wobble * foam_color.a;
            if (alpha < 0.01) {
                discard;
            }
            ALBEDO = foam_color.rgb;
            ALPHA = alpha;
        }
        """;

    public const string ContactShadow = """
        shader_type spatial;
        render_mode unshaded, blend_mix, depth_draw_never, cull_disabled;

        uniform vec4 shadow_color = vec4(0.0, 0.0, 0.0, 0.34);

        void fragment() {
            vec2 d = UV * 2.0 - 1.0;
            float r2 = dot(d, d);
            float alpha = (1.0 - smoothstep(0.04, 1.0, r2)) * shadow_color.a;
            ALBEDO = shadow_color.rgb;
            ALPHA = alpha;
        }
        """;

    private static readonly IReadOnlySet<string> ExplicitBiomeIds = new HashSet<string>(StringComparer.Ordinal)
    {
        "hearthline_meadow",
        "drowned_terrace",
        "highland_canal",
        "glass_flats",
        "ember_basin",
        "ninefold_sanctum",
        "origin_land",
        "heartgrove",
        "chorus_sanctum",
        "thin_margin"
    };

    public static BiomeLook LookFor(string? biomeOrScenarioId)
    {
        var biome = ResolveBiomeId(biomeOrScenarioId);
        return biome switch
        {
            "drowned_terrace" => new BiomeLook(
                biome,
                new Color("5f7767"), new Color("9c825f"), new Color("5aa9a2"), new Color("1d4666"),
                new Color("8f8f86"), new Color("a0937a"),
                new Color("57c4c0"), new Color("1b5a86"), new Color("e6fbff"),
                new Color("16304a"), new Color("9ab5ba"),
                new Color("FFF4DF"), new Color("9ec7dd"), new Color("E8FBFF"),
                1.15f, 0.40f, 0.52f),
            "highland_canal" => new BiomeLook(
                biome,
                new Color("4a6356"), new Color("86745a"), new Color("4d8377"), new Color("1c3d4d"),
                new Color("3d4754"), new Color("8d8a79"),
                new Color("57b7a4"), new Color("1a4058"), new Color("d7f2ee"),
                new Color("122033"), new Color("7d8ea1"),
                new Color("F4F7FF"), new Color("9ab7d6"), new Color("FFFFFF"),
                1.16f, 0.37f, 0.50f),
            "glass_flats" => new BiomeLook(
                biome,
                new Color("7a8388"), new Color("8b7f74"), new Color("6e9ea8"), new Color("172a50"),
                new Color("343a47"), new Color("9a9b9f"),
                new Color("8cd7e2"), new Color("142b57"), new Color("f0fdff"),
                new Color("0f1b2f"), new Color("9299b5"),
                new Color("EAF4FF"), new Color("a9bfe0"), new Color("DDF7FF"),
                1.08f, 0.42f, 0.55f),
            "ember_basin" => new BiomeLook(
                biome,
                new Color("443f36"), new Color("75604a"), new Color("456661"), new Color("1b2a30"),
                new Color("2f2c2e"), new Color("75624d"),
                new Color("6a9a94"), new Color("1c2d34"), new Color("e8ddd0"),
                new Color("1d1210"), new Color("a45c2e"),
                new Color("FFC47A"), new Color("7a6a7e"), new Color("FFB36B"),
                1.05f, 0.34f, 0.46f),
            "ninefold_sanctum" => new BiomeLook(
                biome,
                new Color("4c5c4f"), new Color("8f7c5e"), new Color("4f7c88"), new Color("142a4b"),
                new Color("69655c"), new Color("9a8d70"),
                new Color("6ec6da"), new Color("132c55"), new Color("f6efdc"),
                new Color("0d1424"), new Color("806e5a"),
                new Color("FFD995"), new Color("9d9ae0"), new Color("FFE9BC"),
                1.12f, 0.38f, 0.48f),
            "origin_land" => new BiomeLook(
                biome,
                new Color("6d8f4b"), new Color("b48a55"), new Color("d6bd7c"), new Color("4c7f86"),
                new Color("c9bfa7"), new Color("b98e57"),
                new Color("58c8c8"), new Color("1e5e94"), new Color("efffff"),
                new Color("2a5c9e"), new Color("f4d9a8"),
                new Color("FFF1C9"), new Color("8fb6df"), new Color("FFE9BF"),
                1.25f, 0.42f, 0.55f,
                DressingStyle: "origin_land",
                TerrainStyle: 1,
                AccentColor: new Color("e8c26a"),
                AccentStrength: 0.9f),
            "heartgrove" => new BiomeLook(
                biome,
                new Color("386f4c"), new Color("7a6142"), new Color("4c8f7f"), new Color("123f4a"),
                new Color("5c6e5b"), new Color("7e8a58"),
                new Color("55d6b0"), new Color("0f4d5c"), new Color("e6fff2"),
                new Color("172f3f"), new Color("8fd3b0"),
                new Color("FFE7A8"), new Color("7dcfa6"), new Color("D8FFD0"),
                1.05f, 0.45f, 0.55f,
                DressingStyle: "heartgrove",
                TerrainStyle: 2,
                AccentColor: new Color("7dffcf"),
                AccentStrength: 1.0f),
            "chorus_sanctum" => new BiomeLook(
                biome,
                new Color("8a744a"), new Color("b99752"), new Color("7f8f7d"), new Color("24263c"),
                new Color("5b5668"), new Color("c9a25a"),
                new Color("63c7b8"), new Color("231f4d"), new Color("fff3cf"),
                new Color("241a3d"), new Color("e8a65c"),
                new Color("FFD08A"), new Color("8a78c7"), new Color("FFE1A1"),
                1.10f, 0.42f, 0.52f,
                DressingStyle: "chorus_sanctum",
                TerrainStyle: 3,
                AccentColor: new Color("ffd57a"),
                AccentStrength: 1.0f),
            "thin_margin" => new BiomeLook(
                biome,
                new Color("b9b5aa"), new Color("9aa4b0"), new Color("9bb7c9"), new Color("253a57"),
                new Color("8a8794"), new Color("a7a3a0"),
                new Color("8ee2ec"), new Color("1a315f"), new Color("ffffff"),
                new Color("b9c7e8"), new Color("f0dfe8"),
                new Color("FDF2DC"), new Color("a9b9ff"), new Color("D8FFFF"),
                1.08f, 0.45f, 0.60f,
                DressingStyle: "thin_margin",
                TerrainStyle: 4,
                AccentColor: new Color("66e9ff"),
                AccentStrength: 1.0f),
            _ => new BiomeLook(
                "hearthline_meadow",
                new Color("486642"), new Color("8f6b45"), new Color("3f7d78"), new Color("1f4554"),
                new Color("5c6068"), new Color("8a7a58"),
                new Color("4fa7a8"), new Color("1b4b66"), new Color("dff5ee"),
                new Color("142235"), new Color("8a7460"),
                new Color("FFF1D6"), new Color("8BB2D9"), new Color("FFF4E0"),
                1.12f, 0.36f, 0.50f)
        };
    }

    public static string ResolveBiomeId(string? scenarioId)
    {
        var id = (scenarioId ?? string.Empty).ToLowerInvariant();
        if (ExplicitBiomeIds.Contains(id))
        {
            return id;
        }

        if (id.StartsWith("coop_", StringComparison.Ordinal))
        {
            if (id.StartsWith("coop_01", StringComparison.Ordinal) ||
                id.StartsWith("coop_03", StringComparison.Ordinal) ||
                id.StartsWith("coop_04a", StringComparison.Ordinal) ||
                id.StartsWith("coop_07b", StringComparison.Ordinal))
            {
                return "heartgrove";
            }

            if (id.StartsWith("coop_02", StringComparison.Ordinal) || id.StartsWith("coop_06", StringComparison.Ordinal))
            {
                return "thin_margin";
            }

            if (id.StartsWith("coop_04b", StringComparison.Ordinal) || id.StartsWith("coop_05", StringComparison.Ordinal))
            {
                return "chorus_sanctum";
            }

            if (id.StartsWith("coop_07a", StringComparison.Ordinal))
            {
                return "origin_land";
            }

            // coop_08 (Long Garden Heart).
            return "ninefold_sanctum";
        }

        if (id.Contains("drowned")) return "drowned_terrace";
        if (id.Contains("highland")) return "highland_canal";
        if (id.Contains("glass")) return "glass_flats";
        if (id.Contains("ember")) return "ember_basin";
        if (id.Contains("ninefold") || id.Contains("fourfold")) return "ninefold_sanctum";
        if (id.StartsWith("campaign_finale", StringComparison.Ordinal)) return "ninefold_sanctum";
        if (id.StartsWith("campaign_rorgh", StringComparison.Ordinal)) return "chorus_sanctum";
        if (id.StartsWith("campaign_unwritten", StringComparison.Ordinal)) return "thin_margin";
        if (id.StartsWith("campaign_choir", StringComparison.Ordinal)) return "heartgrove";
        if (id.StartsWith("campaign_earthans", StringComparison.Ordinal)) return "origin_land";
        if (id.StartsWith("origin", StringComparison.Ordinal) || id.Contains("hearthline")) return "origin_land";
        if (id.StartsWith("heartgrove", StringComparison.Ordinal) || id.Contains("choir")) return "heartgrove";
        if (id.StartsWith("chorus", StringComparison.Ordinal) || id.Contains("rorgh")) return "chorus_sanctum";
        if (id.StartsWith("thin", StringComparison.Ordinal) || id.Contains("unwritten")) return "thin_margin";

        return "origin_land";
    }
}

internal sealed record BiomeLook(
    string Id,
    Color Land,
    Color Bridge,
    Color ShallowBed,
    Color DeepBed,
    Color Cliff,
    Color Ramp,
    Color ShallowWater,
    Color DeepWater,
    Color Foam,
    Color SkyTop,
    Color SkyHorizon,
    Color SunColor,
    Color FillColor,
    Color RimColor,
    float SunEnergy,
    float FillEnergy,
    float AmbientEnergy,
    string DressingStyle = "classic",
    int TerrainStyle = 0,
    Color? AccentColor = null,
    float AccentStrength = 0f,
    Color? FogColor = null);
