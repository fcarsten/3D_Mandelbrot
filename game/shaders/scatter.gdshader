shader_type spatial;
render_mode cull_disabled;

// Plants and stones, placed by the graphics card alone: every instance belongs to a cell of a lattice in the plane, and
// reads the ground there from the grids of the terrain. See Scatter.cs.

const int GRIDS = 9;
uniform sampler2D grids[GRIDS] : filter_linear, repeat_enable; // shape textures, from fine to coarse
uniform sampler2D tints[GRIDS] : filter_linear, repeat_enable;
uniform vec4 places[GRIDS];  // position in the scene, texel there
uniform float blends[GRIDS]; // see fade in terrain.gdshader
uniform int count = 1;
uniform float half_cells = 256.0;
uniform float cell = 0.1;    // of the first grid; each following one has cells twice as large

uniform float water_level = 0.4;
uniform bool ridge = false;
uniform float flatten = 0.0;
uniform float plateau = 0.0;
uniform float snow = 0.2;
uniform float color_period = 24.0;

uniform int side = 64;       // instances form a square of this size
uniform ivec2 lattice;       // cell of the viewer, modulo 1024
uniform vec2 inside_cell;    // position of the viewer in it, 0 to 1
uniform float spacing = 5.0; // size of a cell in units
uniform int seed = 0;
uniform float presence = 1.0; // 0 to 1: share of the instances that have grown

uniform int kind = 0;        // 0 trees, 1 stones, 2 grass
uniform float size = 1.0;
uniform vec3 low_color : source_color;
uniform vec3 high_color : source_color;
uniform vec3 rock_color : source_color;
uniform vec3 shore_color : source_color;
uniform vec3 peak_color : source_color;
uniform float glow = 0.0;
uniform float rainbow = 0.0;

#include "res://shaders/clouds.gdshaderinc"

varying vec3 tone;
varying float snowy;

uint mixed(uint h) {
    h = (h ^ (h >> 15u)) * 2246822519u;
    h = (h ^ (h >> 13u)) * 3266489917u;
    return h ^ (h >> 16u);
}

vec4 random(ivec2 at, int more) {
    uint h = mixed(uint(at.x & 1023) * 374761393u + uint(at.y & 1023) * 668265263u + uint(seed * 97 + more) * 2246822519u);
    uvec4 r = uvec4(h, mixed(h + 1u), mixed(h + 2u), mixed(h + 3u));
    return vec4(r & uvec4(0xffffffu)) / 16777216.0;
}

float patches(vec2 p) { // smooth, over several cells
    ivec2 i = ivec2(floor(p));
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(random(i, 50).x, random(i + ivec2(1, 0), 50).x, f.x), mix(random(i + ivec2(0, 1), 50).x, random(i + ivec2(1, 1), 50).x, f.x), f.y);
}

// Raw height in units, normal x/z, iteration count
vec4 grid(int level, vec2 p) {
    float c = cell * exp2(float(level));
    vec4 s = vec4(0.0);
    for (int i = 0; i < GRIDS; i++) {
        if (i != level) continue;
        vec2 uv = ((p - places[i].xy) / c + places[i].zw + 0.5) / vec2(textureSize(grids[i], 0));
        s = vec4(textureLod(grids[i], uv, 0.0).rgb, textureLod(tints[i], uv, 0.0).r);
    }
    return s * vec4(c, 1.0, 1.0, 1.0);
}

// The same choice and blending of grids as the terrain
vec4 land(vec2 p) {
    for (int i = 0; i < count; i++) {
        vec2 a = abs(p - places[i].xy) / (cell * exp2(float(i)) * half_cells);
        float r = max(a.x, a.y);
        if (r >= 0.98 && i < count - 1) continue;
        float k = i == count - 1 ? 0.0 : max(smoothstep(0.75, 0.98, r), 1.0 - blends[i]);
        vec4 s = grid(i, p);
        return k > 0.0 ? mix(s, grid(i + 1, p), k) : s;
    }
    return vec4(0.0);
}

void vertex() {
    ivec2 at = ivec2(INSTANCE_ID % side, INSTANCE_ID / side) - side / 2;
    ivec2 id = lattice + at;
    vec4 r = random(id, 0), q = random(id, 1);
    vec2 p = (vec2(at) + r.xy - inside_cell) * spacing;
    float grown = smoothstep(q.x * 0.6, q.x * 0.6 + 0.4, presence);
    float range = float(side / 2 - 1) * spacing;
    grown *= 1.0 - smoothstep(0.7, 1.0, length(p) / range);
    vec4 s = grown > 0.0 ? land(p) : vec4(0.0);

    // Height as in terrain.gdshader
    float height = s.r;
    if (plateau > 0.0) {
        float f = s.r / (plateau + abs(s.r));
        height = plateau * f * (1.0 + 0.35 * abs(f) * sin(TAU * s.a / 3.0));
    } else if (flatten > 0.0) {
        height = sign(s.r) * log(1.0 + abs(s.r) * flatten / 12.0) * 12.0 / flatten;
    }
    float level = sqrt(max(1.0 - dot(s.gb, s.gb), 0.0)); // upward part of the normal
    float rise = ridge ? -height : height - water_level;
    float cold = 0.5 + 0.5 * sin(TAU * s.a / (color_period * 0.7) + 1.0);
    snowy = plateau > 0.0 ? 0.0 : smoothstep(1.0 - snow, 1.12 - snow, cold) * step(0.001, snow) * smoothstep(1.0, 4.0, rise);
    float woods = patches(vec2(id) / (kind == 2 ? 24.0 : 7.0));
    float band = 0.5 + 0.5 * sin(TAU * s.a / color_period);
    float chance;
    if (kind == 0) chance = smoothstep(0.36, 0.56, woods) * smoothstep(0.72, 0.84, level) * smoothstep(1.2, 2.5, rise) * 0.85;
    else if (kind == 1) chance = (0.12 + 0.5 * smoothstep(0.6, 0.8, woods)) * smoothstep(-0.15, 0.1, rise) * smoothstep(0.35, 0.6, level);
    else chance = (0.35 + 0.65 * smoothstep(0.3, 0.6, woods)) * smoothstep(0.70, 0.82, level) * smoothstep(0.9, 1.6, rise) * (1.0 - snowy);
    if (ridge && kind != 1) chance *= step(0.5, rise);
    if (r.z >= chance) grown = 0.0;

    float big = size * grown * (kind == 1 ? 0.25 + 1.6 * q.y * q.y * q.y : 0.65 + 0.7 * q.y);
    float turn = r.w * TAU;
    mat3 spin = mat3(vec3(cos(turn), 0.0, sin(turn)), vec3(0.0, 1.0, 0.0), vec3(-sin(turn), 0.0, cos(turn)));
    vec3 stretch = kind == 1 ? vec3(0.8 + 0.5 * q.z, 0.55 + 0.5 * q.w, 1.0) : vec3(1.0, 0.85 + 0.4 * q.z, 1.0);
    vec3 local = spin * (VERTEX * stretch) * big;
    // Wind, in gusts that travel over the land
    if (kind != 1) {
        float gust = sin(TIME * 1.3 + p.x * 0.09 + p.y * 0.05) + 0.4 * sin(TIME * 3.1 + turn * 3.0);
        local.xz += vec2(0.8, 0.5) * gust * COLOR.g * big * (kind == 2 ? 0.16 : 0.03);
    }
    vec3 up = normalize(vec3(s.g, max(level, 0.15), s.b));
    VERTEX = vec3(p.x, height - (kind == 1 ? 0.18 * big : 0.04 * big), p.y) + local;
    NORMAL = kind == 2 ? up : normalize(spin * (NORMAL / stretch));
    if (grown <= 0.0) VERTEX = vec3(p.x, height - 5.0, p.y); // all corners in one point: nothing to draw

    if (kind == 1) tone = mix(rock_color, shore_color, 0.25 * q.x) * (0.75 + 0.5 * q.z);
    else {
        vec3 leaf = mix(low_color, high_color, clamp(band + 0.6 * (q.z - 0.5), 0.0, 1.0));
        leaf = mix(leaf, 0.5 + 0.45 * cos(TAU * (s.a / color_period + vec3(0.0, 0.33, 0.67))), rainbow);
        tone = kind == 0 ? mix(leaf * vec3(0.62, 0.80, 0.62) * (0.8 + 0.5 * q.x), rock_color * 0.45, COLOR.b) : leaf * (0.8 + 0.5 * q.x);
        tone *= COLOR.r;
    }
    tone *= sunlit(p);
}

void fragment() {
    vec3 up = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
    ALBEDO = mix(tone, peak_color, kind == 2 ? 0.0 : snowy * smoothstep(0.1, 0.6, up.y) * 0.6);
    ROUGHNESS = 0.9;
    SPECULAR = 0.2;
    if (kind == 2) BACKLIGHT = tone * 0.5;
    EMISSION = glow * tone * 0.6;
}
