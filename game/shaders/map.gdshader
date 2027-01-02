shader_type canvas_item;

// Round map around the drone, read directly from the detail grids of the terrain. With "magnify" above
// 0 it is a lens: the distance grows with a power of the radius. See MapView.cs, which has the same formula.

const int GRIDS = 9;
uniform sampler2D grids[GRIDS] : filter_linear, repeat_enable; // shape textures, from fine to coarse
uniform vec4 places[GRIDS]; // position in the scene, texel there
uniform int count = 1;
uniform float half_cells = 256.0;
uniform float cell = 0.1;   // of the first grid; each following one has cells twice as large
uniform float reach = 2000.0;
uniform float magnify = 0.0;  // power of the radius above 1; 0 = the same scale everywhere
uniform float middle = 0.05;   // radius within which the scale is even
uniform float heading = 0.0;
uniform float diameter = 300.0; // in pixels
uniform float cave = 0.0;
uniform float tunnel = 10.0;
uniform bool solid = false;
uniform bool ridge = false;
uniform float water_level = 0.4;
uniform vec4 dangers[8]; // x, z, radius, strength
uniform vec3 danger_colors[8];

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
    // The finest grid that reaches the place, going over to the next one before its edge. Both grids that are mixed have to reach it, as
    // the textures start again beyond the edge and would show land from the other side.
    float level = float(count - 1);
    for (int i = 0; i < count - 1; i++) {
        vec2 a = abs(p - places[i].xy) / (cell * exp2(float(i)) * half_cells);
        float r = max(a.x, a.y);
        if (r >= 0.95) continue;
        level = float(i) + smoothstep(0.7, 0.95, r);
        break;
    }
    level = clamp(max(level, log2(size / cell)), 0.0, float(count - 1)); // no finer than a pixel
    return mix(grid(int(level), p), grid(int(level) + 1, p), fract(level));
}

// Colour of the land at p; "size" is how much a pixel covers
vec3 look(vec2 p, float size) {
    vec4 s = land(p, size);
    vec3 color;
    if (cave > 0.0) {
        // Tunnels stay at least a little wider than a pixel, or they would vanish towards the rim.
        float u = abs(s.r) / max(tunnel, size * 1.5), inside = land(p, max(size, 1.2)).a;
        if (solid) u += 1.5 * smoothstep(0.25, 0.65, inside); // as in Rules.Flattened
        float open = 1.0 - smoothstep(0.80, 0.95, u); // about where there is headroom
        vec3 rock = mix(vec3(0.17, 0.15, 0.13), vec3(0.42, 0.17, 0.09), smoothstep(0.3, 0.6, inside));
        vec3 floor_color = mix(vec3(0.25, 0.50, 0.60), vec3(0.75, 0.92, 0.96), 1.0 - u * u);
        color = mix(rock, floor_color, open);
    } else {
        float h = abs(s.r); // beaches narrower than a pixel would colour whole archipelagos
        float light = 0.75 + 0.45 * dot(s.gb, vec2(-0.7, -0.7));
        float t = clamp(log2(1.0 + h / 4.0) / 8.0, 0.0, 1.0);
        color = mix(mix(vec3(0.72, 0.66, 0.46), vec3(0.28, 0.45, 0.22), max(smoothstep(0.0, 0.15, t), smoothstep(0.3, 1.0, size))), vec3(0.62, 0.57, 0.52), smoothstep(0.25, 0.8, t)) * light;
        float sea = max(smoothstep(0.3, 0.6, s.a), 1.0 - smoothstep(water_level * 0.8, water_level * 1.2 + size * 0.1, h));
        color = mix(color, ridge ? vec3(0.85, 0.85, 0.82) : vec3(0.10, 0.27, 0.42), sea);
    }
    return color;
}

void fragment() {
    vec2 q = vec2(UV.x - 0.5, 0.5 - UV.y) * 2.0;
    float r = length(q);
    if (r > 1.0) discard;
    float even = middle * middle, scale = reach * pow((r * r + even) / (1.0 + even), 0.5 * magnify), d = scale * r;
    vec2 way = r > 0.0 ? q / r : vec2(0.0);
    vec2 p = d * (way.x * vec2(cos(heading), -sin(heading)) + way.y * vec2(-sin(heading), -cos(heading)));
    // A pixel covers more land along the radius than across it, so several places are averaged.
    float across = scale * 2.0 / diameter, radial = across * (1.0 + magnify * r * r / (r * r + even));
    const int count_along = 3;
    vec3 color = vec3(0.0);
    for (int i = 0; i < count_along; i++) {
        float aside = (float(i) + 0.5) / float(count_along) - 0.5;
        color += look(p + (r > 0.0 ? p / max(d, 1e-6) : vec2(0.0)) * aside * radial, max(across, radial / float(count_along)) * 1.2) / float(count_along);
    }
    for (int i = 0; i < 8; i++) {
        if (dangers[i].w <= 0.0) continue;
        float away = distance(p, dangers[i].xy), edge = away - dangers[i].z;
        color = mix(color, vec3(0.16, 0.12, 0.22), 0.72 * dangers[i].w * (1.0 - smoothstep(-radial, radial, edge)));
        color = mix(color, danger_colors[i], 0.9 * dangers[i].w * (1.0 - smoothstep(radial, 2.5 * radial, abs(edge))));
    }
    color *= 1.0 - 0.35 * smoothstep(0.8, 1.0, r);
    COLOR = vec4(color, 0.88 * (1.0 - smoothstep(1.0 - 3.0 / diameter, 1.0, r)));
}
