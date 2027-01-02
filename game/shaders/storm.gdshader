shader_type spatial;
render_mode unshaded, skip_vertex_transform, cull_disabled, shadows_disabled, depth_draw_never;

// A puff of a storm cloud, always facing the viewer. INSTANCE_CUSTOM: level (1 to 5) + seed, height within the cloud (0 to 1), strength, lightning.

uniform bool ridge = false;
uniform float water_level = 0.4;
uniform vec3 sun_direction = vec3(0.0, 1.0, 0.0);
uniform vec3 sun_color : source_color;
uniform sampler2D depth : hint_depth_texture, filter_nearest;
#include "res://shaders/noise.gdshaderinc"
#include "res://shaders/clouds.gdshaderinc"
#include "res://shaders/mist.gdshaderinc"

varying flat vec4 puff;
varying flat float dark; // 0 for a shower to 1
varying vec4 veil;
varying float fade;
varying float size;

void vertex() {
    puff = INSTANCE_CUSTOM;
    dark = (floor(puff.x) - 1.0) / 4.0;
    puff.x = fract(puff.x);
    vec3 middle = MODEL_MATRIX[3].xyz;
    size = length(MODEL_MATRIX[0].xyz);
    vec3 at = (VIEW_MATRIX * vec4(middle, 1.0)).xyz;
    // Puffs around the viewer would cover the whole screen.
    fade = puff.z * smoothstep(0.35, 1.1, length(at) / size);
    VERTEX = fade > 0.0 ? at + vec3(VERTEX.xy * size, 0.0) : vec3(0.0);
    veil = air(CAMERA_POSITION_WORLD, middle);
}

void fragment() {
    vec2 p = UV * 2.0 - 1.0;
    float r = length(p);
    if (r >= 1.0) discard;
    vec2 q = UV * 4.0 + puff.x * vec2(317.0, 191.0) + TIME * vec2(0.05, 0.03);
    float n = noise(q) * 0.55 + noise(q * 2.3 + 7.0) * 0.3 + noise(q * 5.1 + 3.0) * 0.15;
    float cover = smoothstep(0.05, 0.4, 1.0 - r + (n - 0.5) * 1.3) * smoothstep(1.0, 0.75, r);
    vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(depth, SCREEN_UV).r, 1.0);
    float soft = clamp((VERTEX.z - behind.z / behind.w) / (0.3 * size), 0.0, 1.0); // no edges where it touches the land
    ALPHA = cover * soft * fade * mix(0.7, 0.95, min(1.0, 2.0 * dark));
    float up = clamp(puff.y + 0.25 * (0.5 - UV.y) + 0.9 * (n - 0.5), 0.0, 1.0);
    vec3 light = haze_color * 0.75 + sun_color * 0.12;
    ALBEDO = light * mix(mix(0.5, 0.05, sqrt(dark)), mix(1.0, 0.62, dark), up * up) * mix(vec3(0.97, 0.99, 1.02), vec3(0.9, 0.9, 1.1), dark) + vec3(0.75, 0.8, 1.0) * puff.w * (0.3 + n);
    FOG = vec4(veil.rgb, veil.a * 0.6); // stays visible from afar
}
