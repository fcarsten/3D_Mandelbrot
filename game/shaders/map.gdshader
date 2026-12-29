shader_type canvas_item;

// Round map around the drone, read directly from the detail grids of the terrain. A lens: the distance grows with
// sinh of the radius, so that the scale is nearly even in the middle and ever smaller towards the rim. See MapView.cs.

const int GRIDS = 9;
uniform sampler2D grids[GRIDS] : filter_linear, repeat_enable; // shape textures, from fine to coarse
uniform vec4 places[GRIDS]; // position in the scene, texel there
uniform int count = 1;
uniform float half_cells = 256.0;
uniform float cell = 0.1;   // of the first grid; each following one has cells twice as large
uniform float reach = 2000.0;
uniform float magnify = 5.0;
uniform float heading = 0.0;
uniform float diameter = 300.0; // in pixels
uniform float cave = 0.0;
uniform float tunnel = 10.0;
uniform float lid = 0.0;
uniform bool look_inside = false;
uniform bool ridge = false;
uniform float water_level = 0.4;

// Raw height in units, normal x/z, share of the inside.
vec4 grid(int level, vec2 p) {
    level = clamp(level, 0, count - 1);
    float c = cell * exp2(float(level));
    vec4 s = vec4(0.0);
    for (int i = 0; i < GRIDS; i++) {
        if (i == level) s = textureLod(grids[i], ((p - places[i].xy) / c + places[i].zw + 0.5) / vec2(textureSize(grids[i], 0)), 0.0);
    }
    return s * vec4(c, 1.0, 1.0, 1.0);
}

vec4 land(vec2 p, float size) {
    vec2 a = abs(p);
    // Fine enough for the pixel, and large enough to reach the place
    float level = log2(max(size, max(a.x, a.y) / (half_cells * 0.85)) / cell);
    level = clamp(level, 0.0, float(count - 1));
    return mix(grid(int(level), p), grid(int(level) + 1, p), fract(level));
}

void fragment() {
    vec2 q = vec2(UV.x - 0.5, 0.5 - UV.y) * 2.0;
    float r = length(q);
    if (r > 1.0) discard;
    float k = max(magnify, 0.01), d = reach * sinh(k * r) / sinh(k);
    vec2 way = r > 0.0 ? q / r : vec2(0.0);
    vec2 p = d * (way.x * vec2(cos(heading), -sin(heading)) + way.y * vec2(-sin(heading), -cos(heading)));
    float radial = reach * k * cosh(k * r) / sinh(k), across = r > 0.001 ? d / r : radial;
    float size = sqrt(radial * across) * 2.0 / diameter; // of a pixel, in units
    vec4 s = land(p, size);
    vec3 color;
    if (cave > 0.0 || lid > 0.0) {
        // Tunnels and walls stay at least a little wider than a pixel, or they would vanish towards the rim.
        float u = abs(s.r) / max(tunnel, size * 1.5), inside = land(p, max(size, 1.2)).a;
        if (look_inside) u += 1.5 * smoothstep(0.25, 0.65, inside); // as in Rules.Flattened
        float open = 1.0 - smoothstep(0.80, 0.95, u); // about where there is headroom
        if (lid > 0.0) open = smoothstep(0.62, 0.72, u);
        vec3 rock = mix(vec3(0.17, 0.15, 0.13), vec3(0.42, 0.17, 0.09), smoothstep(0.3, 0.6, inside));
        vec3 floor_color = mix(vec3(0.25, 0.50, 0.60), vec3(0.75, 0.92, 0.96), lid > 0.0 ? 1.0 - open * 0.5 / (0.5 + max(u, 0.0)) : 1.0 - u * u);
        color = mix(rock, floor_color, open);
    } else {
        float h = abs(s.r);
        float light = 0.75 + 0.45 * dot(s.gb, vec2(-0.7, -0.7));
        float t = clamp(log2(1.0 + h / 4.0) / 8.0, 0.0, 1.0);
        color = mix(mix(vec3(0.72, 0.66, 0.46), vec3(0.28, 0.45, 0.22), smoothstep(0.0, 0.15, t)), vec3(0.62, 0.57, 0.52), smoothstep(0.25, 0.8, t)) * light;
        float sea = max(smoothstep(0.3, 0.6, s.a), 1.0 - smoothstep(water_level * 0.8, water_level * 1.2 + size * 0.1, h));
        color = mix(color, ridge ? vec3(0.85, 0.85, 0.82) : vec3(0.10, 0.27, 0.42), sea);
    }
    color *= 1.0 - 0.35 * smoothstep(0.8, 1.0, r);
    COLOR = vec4(color, 0.88 * (1.0 - smoothstep(1.0 - 3.0 / diameter, 1.0, r)));
}
