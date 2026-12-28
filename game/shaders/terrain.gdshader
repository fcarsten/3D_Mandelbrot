shader_type spatial;

uniform sampler2D field : filter_nearest, repeat_disable;
uniform float cell_size = 0.2;      // render units per texel
uniform float steepness = 0.6;
uniform float modulation = 0.35;
uniform float period = 4.0;
varying vec2 dn;

float height(ivec2 t) {
    vec2 s = texelFetch(field, clamp(t, ivec2(0), textureSize(field, 0) - 1), 0).rg;
    // Fade the iteration-count modulation where it is finer than the grid.
    float a = modulation * smoothstep(1.0, 4.0, s.r);
    return steepness * s.r * (1.0 + a * sin(TAU * s.g / period)) * cell_size;
}

void vertex() {
    ivec2 t = ivec2(floor(UV * vec2(textureSize(field, 0))));
    VERTEX.y = height(t);
    float dx = height(t + ivec2(1, 0)) - height(t - ivec2(1, 0));
    float dy = height(t + ivec2(0, 1)) - height(t - ivec2(0, 1));
    NORMAL = normalize(vec3(-dx, 2.0 * cell_size, -dy));
    dn = texelFetch(field, clamp(t, ivec2(0), textureSize(field, 0) - 1), 0).rg;
}

void fragment() {
    vec3 grass = vec3(0.16, 0.27, 0.09);
    vec3 rock = vec3(0.36, 0.29, 0.22);
    vec3 sand = vec3(0.72, 0.62, 0.42);
    float band = 0.5 + 0.5 * sin(TAU * dn.g / 24.0);
    vec3 col = mix(grass, rock, band);
    col = mix(sand, col, smoothstep(1.0, 8.0, dn.r));
    bool water = dn.r <= 0.02;
    ALBEDO = water ? vec3(0.02, 0.10, 0.18) : col;
    ROUGHNESS = water ? 0.1 : 0.9;
}
