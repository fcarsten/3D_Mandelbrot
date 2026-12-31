shader_type spatial;
render_mode cull_disabled, skip_vertex_transform;

// Draws plants and stones that scatter.glsl has placed. INSTANCE_CUSTOM: x = iteration count within the colour period, y = random,
// z = snow, or for grass z and w = normal x/z of the ground.

#include "res://shaders/clouds.gdshaderinc"

uniform int kind = 0;        // 0 trees, 1 stones, 2 grass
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

void vertex() {
    vec3 base = MODEL_MATRIX[3].xyz;
    float big = length(MODEL_MATRIX[0].xyz), more = fract(INSTANCE_CUSTOM.y * 61.0);
    vec3 at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    if (kind != 1) { // wind, in gusts that travel over the land
        float gust = sin(TIME * 1.3 + base.x * 0.09 + base.z * 0.05) + 0.4 * sin(TIME * 3.1 + more * 19.0);
        at.xz += vec2(0.8, 0.5) * gust * COLOR.g * big * (kind == 2 ? 0.16 : 0.03);
    }
    vec2 g = INSTANCE_CUSTOM.zw;
    vec3 up = kind == 2 ? normalize(vec3(g.x, sqrt(max(1.0 - dot(g, g), 0.02)), g.y)) : normalize(MODEL_NORMAL_MATRIX * NORMAL);
    snowy = kind == 2 ? 0.0 : INSTANCE_CUSTOM.z;
    VERTEX = (VIEW_MATRIX * vec4(at, 1.0)).xyz;
    NORMAL = (VIEW_MATRIX * vec4(up, 0.0)).xyz;

    if (kind == 1) tone = mix(rock_color, shore_color, 0.25 * more) * (0.75 + 0.5 * INSTANCE_CUSTOM.y);
    else {
        float band = 0.5 + 0.5 * sin(TAU * INSTANCE_CUSTOM.x);
        vec3 leaf = mix(low_color, high_color, clamp(band + 0.6 * (INSTANCE_CUSTOM.y - 0.5), 0.0, 1.0));
        leaf = mix(leaf, 0.5 + 0.45 * cos(TAU * (INSTANCE_CUSTOM.x + vec3(0.0, 0.33, 0.67))), rainbow);
        tone = kind == 0 ? mix(leaf * vec3(0.62, 0.80, 0.62) * (0.8 + 0.5 * more), rock_color * 0.45, COLOR.b) : leaf * (0.8 + 0.5 * more);
        tone *= COLOR.r;
    }
    tone *= sunlit(base.xz);
}

void fragment() {
    vec3 up = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
    ALBEDO = mix(tone, peak_color, kind == 2 ? 0.0 : snowy * smoothstep(0.1, 0.6, up.y) * 0.6);
    ROUGHNESS = 0.9;
    SPECULAR = 0.2;
    if (kind == 2) BACKLIGHT = tone * 0.5;
    EMISSION = glow * tone * 0.6;
}
