shader_type spatial;
render_mode cull_disabled, skip_vertex_transform;

// Draws plants and stones that scatter.glsl has placed. INSTANCE_CUSTOM: x = iteration count within the colour period, y = random,
// z = snow, w = how far the detailed shape of trees and bushes still has the look from far away, which is in CUSTOM0: position and
// brightness; for grass z and w = normal x/z of the ground; for flowers z = kind of blossom. COLOR: see Scatter.cs.

uniform int kind = 0;        // 0 conifers, 1 stones, 2 grass, 3 broadleaf trees, 4 bushes, 5 flowers
uniform vec3 low_color : source_color;
uniform vec3 high_color : source_color;
uniform vec3 rock_color : source_color;
uniform vec3 shore_color : source_color;
uniform vec3 peak_color : source_color;
uniform float glow = 0.0;
uniform float rainbow = 0.0;

uniform bool ridge = false;
uniform float water_level = 0.4;
uniform vec3 sun_direction = vec3(0.0, 1.0, 0.0);
uniform vec3 sun_color : source_color;
#include "res://shaders/noise.gdshaderinc"
#include "res://shaders/clouds.gdshaderinc"
#include "res://shaders/mist.gdshaderinc"

uniform float texture_strength = 1.0; // 0 for looks without colours of their own for blossoms and autumn

varying vec3 tone;
varying vec4 veil; // mist and haze, worked out for the corners only
varying vec3 snowy; // amount, how much stays here, grain
varying vec3 inside; // position in the mesh, different for each stone

float grain(vec3 p) { // smooth noise, 0 to 1
    vec3 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    vec4 n = i.x + i.y * 57.0 + vec4(0.0, 57.0, 1.0, 58.0);
    vec4 a = fract(sin(mod(n + i.z * 113.0, 6283.0)) * 4375.85), b = fract(sin(mod(n + i.z * 113.0 + 113.0, 6283.0)) * 4375.85);
    vec4 c = mix(a, b, f.z);
    vec2 d = mix(c.xy, c.zw, f.x);
    return mix(d.x, d.y, f.y);
}

void vertex() {
    if (kind == 0 || kind == 3 || kind == 4) {
        VERTEX = mix(VERTEX, CUSTOM0.xyz, INSTANCE_CUSTOM.w);
        COLOR.r = mix(COLOR.r, CUSTOM0.w, INSTANCE_CUSTOM.w);
    }
    vec3 base = MODEL_MATRIX[3].xyz;
    float big = length(MODEL_MATRIX[0].xyz), more = fract(INSTANCE_CUSTOM.y * 61.0);
    vec3 at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    bool low = kind == 2 || kind == 5;
    if (kind != 1) { // wind, in gusts that travel over the land
        float gust = sin(TIME * 1.3 + base.x * 0.09 + base.z * 0.05) + 0.4 * sin(TIME * 3.1 + more * 19.0);
        at.xz += vec2(0.8, 0.5) * gust * COLOR.g * big * (low ? 0.16 : 0.02);
        if (!low && COLOR.b < 0.1) at.y += sin(TIME * 4.3 + dot(VERTEX, vec3(23.0, 17.0, 29.0)) + more * 40.0) * COLOR.g * 0.012 * big; // leaves
    }
    inside = VERTEX + floor(more * 32.0) * 7.0;
    vec2 g = INSTANCE_CUSTOM.zw;
    vec3 up = kind == 2 ? normalize(vec3(g.x, sqrt(max(1.0 - dot(g, g), 0.02)), g.y)) : normalize(MODEL_NORMAL_MATRIX * NORMAL);
    snowy = low ? vec3(0.0) : vec3(INSTANCE_CUSTOM.z, COLOR.a, sin(VERTEX.x * 31.0 + more * 9.0) * sin(VERTEX.y * 37.0) * sin(VERTEX.z * 29.0));
    VERTEX = (VIEW_MATRIX * vec4(at, 1.0)).xyz;
    NORMAL = (VIEW_MATRIX * vec4(up, 0.0)).xyz;

    float own = texture_strength * (1.0 - rainbow);
    if (kind == 1) tone = mix(rock_color, shore_color, 0.25 * more) * (0.75 + 0.5 * INSTANCE_CUSTOM.y);
    else {
        float band = 0.5 + 0.5 * sin(TAU * INSTANCE_CUSTOM.x);
        vec3 leaf = mix(low_color, high_color, clamp(band + 0.6 * (INSTANCE_CUSTOM.y - 0.5), 0.0, 1.0));
        if (kind == 0) leaf *= mix(vec3(1.0), vec3(0.62, 0.86, 0.78), own);
        if (kind == 3 || kind == 4) { // autumn comes in rings around the set
            float autumn = smoothstep(0.62, 0.95, 0.5 + 0.5 * sin(TAU * INSTANCE_CUSTOM.x + 2.4) + 0.35 * (more - 0.5));
            leaf = mix(leaf * mix(vec3(1.0), vec3(0.85, 1.12, 0.8), own), mix(vec3(0.50, 0.17, 0.02), vec3(0.52, 0.33, 0.03), INSTANCE_CUSTOM.y), autumn * own * (kind == 3 ? 0.9 : 0.5));
        }
        leaf = mix(leaf, 0.5 + 0.45 * cos(TAU * (INSTANCE_CUSTOM.x + vec3(0.0, 0.33, 0.67))), rainbow);
        tone = leaf * (0.8 + 0.4 * more);
        if (COLOR.b > 0.75) tone = rock_color * 0.5;
        else if (COLOR.b > 0.25) {
            float which = fract(INSTANCE_CUSTOM.z * 5.0 + 0.12 * more) * 4.0;
            vec3 petal = which < 1.0 ? vec3(0.85, 0.82, 0.75) : which < 2.0 ? vec3(0.85, 0.55, 0.03) : which < 3.0 ? vec3(0.30, 0.13, 0.65) : vec3(0.75, 0.08, 0.10);
            tone = mix(leaf * 1.6, petal, own);
        }
        tone *= COLOR.r;
    }
    tone *= sunlit(base.xz);
    veil = air(CAMERA_POSITION_WORLD, at);
}

void fragment() {
    // Faces seen from behind have been given the opposite normal, which leaves do not need.
    if (kind != 1 && !FRONT_FACING) NORMAL = -NORMAL;
    float white = 0.0, shade = 1.0;
    if (kind == 1) { // cracks and grains
        float seen = 1.0 - smoothstep(0.02, 0.12, fwidth(inside.x) + fwidth(inside.y) + fwidth(inside.z));
        if (seen > 0.0) {
            float rough = grain(inside * 6.0) * 0.6 + grain(inside * 17.0) * 0.28 + grain(inside * 41.0) * 0.12;
            float crack = smoothstep(0.0, 0.06, abs(grain(inside * 3.5 + 20.0) - 0.5));
            shade = mix(1.0, (0.55 + 0.9 * rough) * mix(0.6, 1.0, crack), seen);
            float h = (rough * 0.10 + crack * 0.015) * seen;
            vec3 px = dFdx(VERTEX), py = dFdy(VERTEX), across = cross(py, NORMAL), along = cross(NORMAL, px);
            float area = dot(px, across);
            NORMAL = normalize(abs(area) * NORMAL - sign(area) * (dFdx(h) * across + dFdy(h) * along));
        }
    } else if (UV != vec2(0.0)) {
        // Close by, faces are cut into small leaves or needles; far away they stay whole, which saves flicker.
        float seen = 1.0 - smoothstep(kind == 0 ? 0.12 : 0.4, kind == 0 ? 0.4 : 1.0, fwidth(UV.x) + fwidth(UV.y));
        if (seen > 0.0) {
            if (kind == 0) {
                float needle = abs(fract((UV.x - UV.y * 0.25) * 13.0) - 0.5) * 2.0;
                if (UV.y > 0.12 && needle < 0.55 * seen * smoothstep(0.1, 0.7, UV.y)) discard;
                shade = mix(1.0, 0.75 + 0.45 * needle, seen);
            } else {
                float r = length(UV), leaf = abs(cos(atan(UV.y, UV.x) * 3.5));
                if (r > mix(1.5, 0.25 + 0.85 * sqrt(leaf), seen)) discard;
                shade = mix(1.0, (0.65 + 0.45 * min(r, 1.0)) * (0.85 + 0.25 * leaf), seen);
            }
        }
    }
    if (snowy.x > 0.0) { // on what faces up
        vec3 face = normalize(cross(dFdx(VERTEX), dFdy(VERTEX)));
        if (dot(face, VIEW) < 0.0) face = -face;
        float up = (INV_VIEW_MATRIX * vec4(face, 0.0)).y;
        float stays = kind == 1 ? smoothstep(0.3, 0.7, up) : snowy.y * smoothstep(-0.05, 0.3, up);
        white = smoothstep(0.35, 0.6, snowy.x * stays + 0.2 * snowy.z);
    }
    ALBEDO = mix(tone * shade, peak_color * 0.9, white);
    FOG = veil;
    ROUGHNESS = 0.9;
    SPECULAR = 0.2;
    if (kind != 1) BACKLIGHT = tone * (1.0 - white) * (kind == 2 || kind == 5 ? 0.5 : 0.35);
    EMISSION = glow * tone * 0.6;
}
