shader_type spatial;

// Buildings and other things made by people that stand on the land, in the same mist and light of clouds as the land.
// COLOR: rgb = colour, a = share of light of its own, as of windows.

uniform float lamps = 0.0;   // 0 by day, 1 at night
uniform bool ridge = false;
uniform float water_level = 0.4;
uniform vec3 sun_direction = vec3(0.0, 1.0, 0.0);
uniform vec3 sun_color : source_color;
#include "res://shaders/noise.gdshaderinc"
#include "res://shaders/clouds.gdshaderinc"
#include "res://shaders/mist.gdshaderinc"

varying vec4 veil;
varying float sunny;

void vertex() {
    vec3 at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    veil = air(CAMERA_POSITION_WORLD, at);
    sunny = sunlit(at.xz);
}

void fragment() {
    ALBEDO = COLOR.rgb * mix(1.0, 0.35, COLOR.a) * sunny;
    EMISSION = COLOR.rgb * COLOR.a * mix(0.25, 1.7, lamps);
    ROUGHNESS = mix(0.8, 0.25, COLOR.a);
    SPECULAR = 0.3;
    FOG = veil;
}
