shader_type spatial;

// Flat floor of the tunnels, or with a lid, flat ceiling. Its texture is tied to the complex plane like that of the terrain.
#include "res://shaders/noise.gdshaderinc"

uniform vec3 rock_color : source_color;
uniform vec3 deep_color : source_color;

uniform float lid = 0.0;

varying vec3 world;

void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    float px = max(length(dFdx(world.xz)), length(dFdy(world.xz)));
    float g = grain(world.xz, mat2(1.0), px);
    float wet = smoothstep(-0.1, 0.35, -g) * (lid > 0.0 ? 0.0 : 1.0); // no puddles on a ceiling
    ALBEDO = mix(rock_color * (0.8 + 0.6 * g), deep_color, 0.6 * wet);
    ROUGHNESS = mix(0.85, 0.25, wet);
    SPECULAR = 0.4;
}
