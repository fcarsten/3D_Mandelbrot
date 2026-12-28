shader_type spatial;

// Height data, see shape.glsl. The coarse pair belongs to the next larger grid.
uniform sampler2D shape_fine : filter_linear, repeat_enable;
uniform sampler2D tint_fine : filter_linear, repeat_enable;
uniform sampler2D shape_coarse : filter_linear, repeat_enable;
uniform sampler2D tint_coarse : filter_linear, repeat_enable;
uniform float cell_size;
uniform int half_cells;
uniform bool outermost;
uniform vec2 level_position;   // grid centre in render units
uniform vec2 base_fine;        // texel of the grid centre, here and in the coarser grid
uniform vec2 base_coarse;
uniform float fade = 1.0;      // 0 looks like the coarser grid
uniform vec4 hole;             // area drawn by the next finer grid: min x, min z, max x, max z

// Noise octaves tied to the complex plane, see Terrain.SetNoise.
const int OCTAVES = 7;
uniform vec2 noise_base[OCTAVES];
uniform float noise_size[OCTAVES];
uniform float noise_weight[OCTAVES];

uniform float water_level = 0.4;   // render units
uniform bool ridge = false;
uniform float flatten = 0.0;       // see Terrain.Flatten
uniform float color_period = 24.0;

// Look
uniform vec3 low_color : source_color;
uniform vec3 high_color : source_color;
uniform vec3 rock_color : source_color;
uniform vec3 shore_color : source_color;
uniform vec3 shallow_color : source_color;
uniform vec3 deep_color : source_color;
uniform vec3 peak_color : source_color;
uniform float snow = 0.35;         // share of the land that is snowy
uniform float rainbow = 0.0;
uniform float glow = 0.0;
uniform float texture_strength = 1.0;

varying vec3 world;
varying vec2 slope;    // normal x/z
varying float height;
varying float level_ground; // upward part of the normal before flattening, so that materials stay in place
varying float inside;
varying float nu;

vec4 at(sampler2D tex, vec2 texel) {
    return textureLod(tex, (texel + 0.5) / vec2(textureSize(tex, 0)), 0.0);
}

void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    vec2 g = round((world.xz - level_position) / cell_size); // cells from the grid centre
    vec4 s = at(shape_fine, g + base_fine);
    float n = at(tint_fine, g + base_fine).r;
    s.r *= cell_size;
    if (!outermost) {
        // Blend into the coarser grid towards the edge, so that the edges match exactly.
        vec2 a = abs(g) / float(half_cells);
        float k = max(smoothstep(0.75, 0.98, max(a.x, a.y)), 1.0 - fade);
        vec2 q = g * 0.5 + base_coarse;
        vec4 c = at(shape_coarse, q);
        c.r *= cell_size * 2.0;
        s = mix(s, c, k);
        n = mix(n, at(tint_coarse, q).r, k);
    }
    // Tall hills are drawn lower, so that they grow less while zooming in.
    float steep = 1.0;
    height = s.r;
    if (flatten > 0.0) {
        float q = 1.0 + abs(s.r) * flatten / 12.0;
        height = sign(s.r) * log(q) * 12.0 / flatten;
        steep = 1.0 / q;
    }
    level_ground = sqrt(max(1.0 - dot(s.gb, s.gb), 0.02));
    vec3 n3 = normalize(vec3(s.g * steep, level_ground, s.b * steep));
    slope = n3.xz;
    inside = s.a;
    nu = n;
    world.y = ridge ? height : max(height, water_level);
    VERTEX.y = world.y;
}

float hash(vec2 p) {
    p = mod(p, 1024.0); // same period as noise_base
    vec3 q = fract(vec3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

float noise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x),
        mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

// Sum of octaves, each fading out where it would be smaller than a pixel. "plane" maps the horizontal base
// offset to the projection in use.
float grain(vec2 p, mat2 plane, float px) {
    float sum = 0.0;
    for (int i = 0; i < OCTAVES; i++) {
        float w = noise_weight[i] * (1.0 - smoothstep(0.25, 0.9, px / noise_size[i]));
        if (w > 0.001) sum += w * (noise(p / noise_size[i] + plane * noise_base[i]) * 2.0 - 1.0);
    }
    return sum * 1.6;
}

float contour_line(float value, float spacing, float width) {
    float d = abs(fract(value / spacing + 0.5) - 0.5) * spacing / width;
    return 1.0 - smoothstep(0.5, 1.6, d);
}

void fragment() {
    if (all(greaterThan(world.xz, hole.xy)) && all(lessThan(world.xz, hole.zw))) discard;
    float px = max(length(dFdx(world.xz)), length(dFdy(world.xz)));
    vec3 n = vec3(slope.x, sqrt(max(1.0 - dot(slope, slope), 0.02)), slope.y);
    bool water = ridge ? inside > 0.5 : height < water_level;

    if (water) {
        float depth = ridge ? 1.5 : water_level - height + inside * 1.5;
        ALBEDO = mix(shallow_color, deep_color, 1.0 - exp(-2.5 * depth));
        float foam = ridge ? 0.0 : (1.0 - smoothstep(0.0, 0.05, depth)) * (1.0 - smoothstep(0.02, 0.2, px));
        ALBEDO = mix(ALBEDO, vec3(0.9), foam * 0.6);
        vec2 wave = vec2(0.0);
        for (int i = 0; i < 4; i++) {
            float w = noise_weight[i] * (1.0 - smoothstep(0.25, 0.9, px / noise_size[i]));
            if (w < 0.001) continue;
            vec2 q = world.xz / noise_size[i] + noise_base[i];
            float t = TIME * (0.9 - 0.15 * float(i));
            wave += w * 5.0 * (vec2(noise(q + vec2(t, 0.4 * t)), noise(q + vec2(-0.5 * t, t) + 40.0)) * 2.0 - 1.0);
        }
        n = normalize(vec3(wave.x * 0.035, 1.0, wave.y * 0.035));
        ROUGHNESS = 0.12;
        SPECULAR = 0.6;
        METALLIC = 0.0;
        EMISSION = deep_color * glow * 0.15;
    } else {
        // On steep faces use a vertical projection, otherwise the pattern smears.
        float upright = smoothstep(0.80, 0.60, n.y);
        float g = grain(world.xz, mat2(1.0), px);
        if (upright > 0.0) {
            float px3 = max(length(dFdx(world)), length(dFdy(world)));
            float side = mix(grain(world.zy, mat2(vec2(0.0), vec2(1.0, 0.0)), px3), grain(world.xy, mat2(vec2(1.0, 0.0), vec2(0.0)), px3),
                smoothstep(-0.2, 0.2, abs(slope.y) - abs(slope.x)));
            g = mix(g, side, upright);
        }
        g *= texture_strength;
        float rise = ridge ? -height : height - water_level;
        float near_set = 1.0 - smoothstep(0.15, 0.9, abs(rise) + g * 0.25);
        float band = 0.5 + 0.5 * sin(TAU * nu / color_period + g * 0.8);
        vec3 col = mix(low_color, high_color, band);
        col = mix(col, 0.5 + 0.45 * cos(TAU * (nu / color_period + vec3(0.0, 0.33, 0.67))), rainbow);
        // Snow follows the iteration count, so it stays in place on a hill while zooming.
        float cold = 0.5 + 0.5 * sin(TAU * nu / (color_period * 0.7) + 1.0) + g * 0.12;
        float snowy = smoothstep(1.0 - snow, 1.12 - snow, cold) * step(0.001, snow) * smoothstep(1.0, 4.0, rise);
        col = mix(col, peak_color, snowy * smoothstep(0.6, 0.85, level_ground));
        col = mix(col, rock_color, (1.0 - smoothstep(0.62, 0.78, level_ground + g * 0.08)) * (1.0 - rainbow));
        col = mix(col, shore_color, near_set);
        ALBEDO = col * (1.0 + 0.28 * g);
        ROUGHNESS = 0.92;
        SPECULAR = 0.25;
        // Glowing contour lines of the iteration count,
        // spaced so that they stay about 10 to 20 pixels apart at any distance and zoom.
        float w = max(fwidth(nu), 1e-5);
        float octave = max(log2(w * 10.0), -6.0);
        float spacing = exp2(ceil(octave));
        float minor = contour_line(nu, spacing, w) * smoothstep(0.0, 0.6, ceil(octave) - octave);
        float contour = max(contour_line(nu, spacing * 2.0, w), 0.8 * minor) * (1.0 - smoothstep(1.0, 4.0, w));
        vec3 neon = 0.5 + 0.5 * cos(TAU * (nu / color_period + vec3(0.0, 0.33, 0.67)));
        EMISSION = glow * (neon * contour * 2.0 + shore_color * near_set * 0.5);
    }
    NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
}
