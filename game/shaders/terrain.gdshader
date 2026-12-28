shader_type spatial;

// Height data, see shape.glsl. The coarse pair belongs to the next larger grid.
uniform sampler2D shape_fine : filter_linear, repeat_disable;
uniform sampler2D tint_fine : filter_linear, repeat_disable;
uniform sampler2D shape_coarse : filter_linear, repeat_disable;
uniform sampler2D tint_coarse : filter_linear, repeat_disable;
uniform float cell_size;
uniform int half_cells;
uniform bool outermost;

uniform float water_level = 0.4;   // render units
uniform bool ridge = false;
uniform float color_period = 24.0;

// Look
uniform vec3 low_color : source_color;
uniform vec3 high_color : source_color;
uniform vec3 rock_color : source_color;
uniform vec3 shore_color : source_color;
uniform vec3 shallow_color : source_color;
uniform vec3 deep_color : source_color;
uniform vec3 peak_color : source_color;
uniform float peak_height = 28.0;
uniform float rainbow = 0.0;
uniform float glow = 0.0;
uniform float texture_strength = 1.0;

varying vec3 world;
varying vec2 slope;    // normal x/z
varying float height;
varying float inside;
varying float nu;

vec4 at(sampler2D tex, vec2 xz, float cell) {
    vec2 size = vec2(textureSize(tex, 0));
    return textureLod(tex, (xz / cell + size * 0.5 + 0.5) / size, 0.0);
}

void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    vec4 s = at(shape_fine, world.xz, cell_size);
    float n = at(tint_fine, world.xz, cell_size).r;
    s.r *= cell_size;
    if (!outermost) {
        // Blend into the coarser grid towards the edge, so that the edges match exactly.
        vec2 a = abs(world.xz) / (cell_size * float(half_cells));
        float k = smoothstep(0.75, 0.98, max(a.x, a.y));
        vec4 c = at(shape_coarse, world.xz, cell_size * 2.0);
        c.r *= cell_size * 2.0;
        s = mix(s, c, k);
        n = mix(n, at(tint_coarse, world.xz, cell_size * 2.0).r, k);
    }
    height = s.r;
    slope = s.gb;
    inside = s.a;
    nu = n;
    world.y = ridge ? height : max(height, water_level);
    VERTEX.y = world.y;
}

float hash(vec2 p) {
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

// Noise in -1..1 that fades out where it would be smaller than a pixel.
float detail(vec2 p, float footprint) {
    return (noise(p) * 2.0 - 1.0) * (1.0 - smoothstep(0.25, 0.9, footprint));
}

float grain(vec2 p, float px) {
    return 0.4 * detail(p * 0.35, px * 0.35) + 0.35 * detail(p * 1.3 + 7.0, px * 1.3)
        + 0.25 * detail(p * 5.0 + 3.0, px * 5.0);
}

float contour_line(float value, float spacing, float width) {
    float d = abs(fract(value / spacing + 0.5) - 0.5) * spacing / width;
    return 1.0 - smoothstep(0.5, 1.6, d);
}

void fragment() {
    float px = max(length(dFdx(world.xz)), length(dFdy(world.xz)));
    vec3 n = vec3(slope.x, sqrt(max(1.0 - dot(slope, slope), 0.02)), slope.y);
    bool water = ridge ? inside > 0.5 : height < water_level;

    if (water) {
        float depth = ridge ? 1.5 : water_level - height + inside * 1.5;
        ALBEDO = mix(shallow_color, deep_color, 1.0 - exp(-2.5 * depth));
        float foam = ridge ? 0.0 : (1.0 - smoothstep(0.0, 0.05, depth)) * (1.0 - smoothstep(0.02, 0.2, px));
        ALBEDO = mix(ALBEDO, vec3(0.9), foam * 0.6);
        float t = TIME * 0.6;
        vec2 wave = vec2(detail(world.xz * 1.7 + t, px * 1.7) + detail(world.xz * 4.1 - t * 1.3, px * 4.1),
            detail(world.xz * 1.9 - t + 40.0, px * 1.9) + detail(world.xz * 3.7 + t * 1.1 + 9.0, px * 3.7));
        n = normalize(vec3(wave.x * 0.035, 1.0, wave.y * 0.035));
        ROUGHNESS = 0.12;
        SPECULAR = 0.6;
        METALLIC = 0.0;
        EMISSION = deep_color * glow * 0.15;
    } else {
        // On steep faces use a vertical projection, otherwise the pattern smears.
        float upright = smoothstep(0.80, 0.60, n.y);
        float px3 = max(length(dFdx(world)), length(dFdy(world)));
        float side = mix(grain(world.zy, px3), grain(world.xy, px3), smoothstep(-0.2, 0.2, abs(slope.y) - abs(slope.x)));
        float g = mix(grain(world.xz, px), side, upright) * texture_strength;
        float rise = ridge ? -height : height - water_level;
        float near_set = 1.0 - smoothstep(0.15, 0.9, abs(rise) + g * 0.25);
        float band = 0.5 + 0.5 * sin(TAU * nu / color_period + g * 0.8);
        vec3 col = mix(low_color, high_color, band);
        col = mix(col, 0.5 + 0.45 * cos(TAU * (nu / color_period + vec3(0.0, 0.33, 0.67))), rainbow);
        col = mix(col, peak_color, smoothstep(0.0, 6.0, rise - peak_height + g * 6.0) * smoothstep(0.6, 0.85, n.y));
        col = mix(col, rock_color, (1.0 - smoothstep(0.62, 0.78, n.y + g * 0.08)) * (1.0 - rainbow));
        col = mix(col, shore_color, near_set);
        ALBEDO = col * (1.0 + 0.28 * g);
        ROUGHNESS = 0.92;
        SPECULAR = 0.25;
        n = normalize(n + vec3(detail(world.xz * 2.3, px * 2.3), 0.0, detail(world.zx * 2.3 + 5.0, px * 2.3))
            * 0.10 * texture_strength);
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
