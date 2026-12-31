shader_type spatial;

// Height data, see shape.glsl. The coarse pair belongs to the next larger grid.
uniform sampler2D shape_fine : filter_linear, repeat_enable;
uniform sampler2D tint_fine : filter_linear, repeat_enable;
uniform sampler2D shape_coarse : filter_linear, repeat_enable;
uniform sampler2D tint_coarse : filter_linear, repeat_enable;
uniform float cell_size;
uniform int half_cells;
uniform bool outermost;
uniform vec2 level_position;   // grid centre in render units
uniform vec2 base_fine;        // texel of the grid centre, here and in the coarser grid
uniform vec2 base_coarse;
uniform float fade = 1.0;      // 0 looks like the coarser grid
uniform vec4 hole;             // area drawn by the next finer grid: min x, min z, max x, max z

#include "res://shaders/noise.gdshaderinc"
#include "res://shaders/clouds.gdshaderinc"

uniform float water_level = 0.4;   // render units
uniform bool ridge = false;
uniform float flatten = 0.0;       // see Terrain.Flatten
uniform float plateau = 0.0;       // above 0: replaces flatten, see Rules.Flattened
uniform float cave = 0.0;          // with CAVE: height of the tunnels, see Rules.Cave
uniform float tunnel = 10.0;       // raw height at which the ceiling reaches the floor
uniform bool solid = false;  // rock inside the set, see Rules.Solid
uniform float color_period = 24.0;

// Look
uniform vec3 low_color : source_color;
uniform vec3 high_color : source_color;
uniform vec3 rock_color : source_color;
uniform vec3 shore_color : source_color;
uniform vec3 shallow_color : source_color;
uniform vec3 deep_color : source_color;
uniform vec3 peak_color : source_color;
uniform float snow = 0.35;         // share of the land that is snowy
uniform float rainbow = 0.0;
uniform float glow = 0.0;
uniform float texture_strength = 1.0;
uniform bool show_materials = false; // for the test of that name

uniform vec3 sun_direction = vec3(0.0, 1.0, 0.0); // towards the sun
uniform vec3 sun_color : source_color;

varying vec3 world;
varying vec2 slope;    // normal x/z
varying float height;
varying float level_ground; // upward part of the normal before flattening, so that materials stay in place
varying float inside;
varying float nu;
varying float shore_distance; // roughly, in units
varying float risen;   // with a plateau: share of its height that the land has reached
const float PLATEAU_RELIEF = 0.35, PLATEAU_PERIOD = 3.0; // as in Rules.Flattened

vec4 at(sampler2D tex, vec2 texel) {
    return textureLod(tex, (texel + 0.5) / vec2(textureSize(tex, 0)), 0.0);
}

#ifdef CAVE
// Share of the set's inside, from the two grids with cells around Rules.RockCell, the same for all levels.
uniform sampler2D rock_a : filter_linear, repeat_enable;
uniform sampler2D rock_b : filter_linear, repeat_enable; // the coarser one
uniform vec4 rock_place_a;  // position of the grid, texture coordinates there
uniform vec4 rock_place_b;
uniform float rock_cell = 1.0; // of the finer one
uniform float rock_cell_b = 2.0;
uniform float rock_mix = 0.0;


float rock(vec2 p) {
    vec2 a = (p - rock_place_a.xy) / rock_cell, b = (p - rock_place_b.xy) / rock_cell_b;
    vec2 e = abs(b) / float(half_cells);
    if (max(e.x, e.y) > 0.95) return 0.0; // far beyond the view
    e = abs(a) / float(half_cells);
    float share = mix(at(rock_a, a + rock_place_a.zw).a, at(rock_b, b + rock_place_b.zw).a,
        max(rock_mix, smoothstep(0.75, 0.95, max(e.x, e.y))));
    return 1.5 * smoothstep(0.25, 0.65, share); // as in Rules.Flattened
}
#endif

#ifdef CAVE
// Raw height in cells, normal x/z, iteration count, with a cubic curve between the grid points, as straight
// interpolation has kinks at each of them. Four samples between the points give the same as sixteen at the points.
vec4 smooth_at(sampler2D shape, sampler2D tint, vec2 texel) {
    vec2 i = floor(texel), f = texel - i, e = 1.0 - f;
    vec2 w0 = e * e * e / 6.0, w1 = (4.0 - 6.0 * f * f + 3.0 * f * f * f) / 6.0, w3 = f * f * f / 6.0;
    vec2 low = w0 + w1, high = 1.0 - low;
    vec2 a = i - 1.0 + w1 / low, b = i + 1.0 + w3 / high;
    vec4 sum = vec4(0.0);
    for (int k = 0; k < 4; k++) {
        bool right = (k & 1) == 1, down = (k & 2) == 2;
        vec2 t = vec2(right ? b.x : a.x, down ? b.y : a.y);
        sum += (right ? high.x : low.x) * (down ? high.y : low.y) * vec4(at(shape, t).rgb, at(tint, t).r);
    }
    return sum;
}

// Raw height in units, slope of it, iteration count, blended between the grids like the vertices.
vec4 raw(vec2 p) {
    vec2 g = (p - level_position) / cell_size, a = abs(g) / float(half_cells);
    vec4 s = smooth_at(shape_fine, tint_fine, g + base_fine);
    vec4 r = vec4(s.r * cell_size, -s.gb / sqrt(max(1.0 - dot(s.gb, s.gb), 0.02)), s.a);
    float k = outermost ? 0.0 : max(smoothstep(0.75, 0.98, max(a.x, a.y)), 1.0 - fade);
    if (k > 0.0) {
        s = smooth_at(shape_coarse, tint_coarse, g * 0.5 + base_coarse);
        r = mix(r, vec4(s.r * cell_size * 2.0, -s.gb / sqrt(max(1.0 - dot(s.gb, s.gb), 0.02)), s.a), k);
    }
    return r;
}

// On steep walls, a grid cell spans several metres of height, and straight triangles are too coarse for the lines
// there. But the height of a point tells how far it is from the middle of the wall, so its exact place can be found.
// Returns the raw values there.
vec4 on_wall(vec3 point, vec4 r) {
    vec2 p = point.xz;
    for (int i = 0; i < 3; i++) {
        float u = sqrt(max(1.0 - point.y / cave, 0.0));
        float missing = u * tunnel * (r.x < 0.0 ? -1.0 : 1.0) - r.x;
        vec2 step = r.yz * missing / max(dot(r.yz, r.yz), 0.05);
        p += step * min(1.0, cell_size / max(length(step), 1e-6));
        r = raw(p);
    }
    return r;
}
#endif

void vertex() {
    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    vec2 g = round((world.xz - level_position) / cell_size); // cells from the grid centre
    vec4 s = at(shape_fine, g + base_fine);
    float n = at(tint_fine, g + base_fine).r;
    float blend = 0.0;     // share of the coarser grid
    s.r *= cell_size;
    if (!outermost) {
        // Blend into the coarser grid towards the edge, so that the edges match exactly.
        vec2 a = abs(g) / float(half_cells);
        float k = max(smoothstep(0.75, 0.98, max(a.x, a.y)), 1.0 - fade);
        vec2 q = g * 0.5 + base_coarse;
        vec4 c = at(shape_coarse, q);
        c.r *= cell_size * 2.0;
        s = mix(s, c, k);
        n = mix(n, at(tint_coarse, q).r, k);
        blend = k;
    }
    // Tall hills are drawn lower, so that they grow less while zooming in.
    float steep = 1.0;
    height = s.r;
    vec2 relief = vec2(0.0); // slope from the iteration count
#ifdef CAVE
    float u = abs(s.r) / tunnel;
    vec2 widen = vec2(0.0); // slope of u from the share of the inside
    if (solid) {
        const float e = 0.3;
        u += rock(world.xz);
        widen = vec2(rock(world.xz + vec2(e, 0)) - rock(world.xz - vec2(e, 0)), rock(world.xz + vec2(0, e)) - rock(world.xz - vec2(0, e))) / (2.0 * e);
    }
    relief = -2.0 * cave * u * widen;
    height = max(cave * (1.0 - u * u), -3.0); // deeper inside the rock nothing is visible
    steep = -2.0 * cave * u / tunnel * (s.r < 0.0 ? -1.0 : 1.0);
#else
    if (plateau > 0.0) {
        float q = s.r / (plateau + abs(s.r));
        risen = abs(q);
        float turn = TAU * n / PLATEAU_PERIOD;
        height = plateau * q * (1.0 + PLATEAU_RELIEF * abs(q) * sin(turn));
        float k = 1.0 - abs(q);
        steep = k * k * (1.0 + 2.0 * PLATEAU_RELIEF * abs(q) * sin(turn));
        vec2 t = g + base_fine;
        vec2 rise = vec2(at(tint_fine, t + vec2(1, 0)).r - at(tint_fine, t - vec2(1, 0)).r,
            at(tint_fine, t + vec2(0, 1)).r - at(tint_fine, t - vec2(0, 1)).r);
        if (blend > 0.0) {
            vec2 c = g * 0.5 + base_coarse;
            rise = mix(rise, 0.5 * vec2(at(tint_coarse, c + vec2(1, 0)).r - at(tint_coarse, c - vec2(1, 0)).r,
                at(tint_coarse, c + vec2(0, 1)).r - at(tint_coarse, c - vec2(0, 1)).r), blend);
        }
        relief = plateau * PLATEAU_RELIEF * q * abs(q) * cos(turn) * TAU / PLATEAU_PERIOD * rise / (2.0 * cell_size);
    } else if (flatten > 0.0) {
        float q = 1.0 + abs(s.r) * flatten / 12.0;
        height = sign(s.r) * log(q) * 12.0 / flatten;
        steep = 1.0 / q;
    }
#endif
    level_ground = sqrt(max(1.0 - dot(s.gb, s.gb), 0.02));
    vec3 n3 = normalize(vec3(s.g * steep - relief.x * level_ground, level_ground, s.b * steep - relief.y * level_ground));
    slope = n3.xz;
    inside = s.a;
    nu = n;
    shore_distance = abs(s.r);
#ifdef CAVE
    world.y = height;
#else
    world.y = ridge ? height : max(height, water_level);
    // Waves, calm at the shore. They are lower than the least height of a drone, which does not notice them.
    float deep = ridge ? 0.0 : smoothstep(0.02, 0.35, water_level - height + inside);
    if (deep > 0.0) {
        vec3 wave = vec3(0.0);
        for (int i = 4; i < OCTAVES; i++) {
            float w = noise_weight[i] * smoothstep(3.0, 4.0, octave_level(i)) * (1.0 - smoothstep(0.15, 0.35, cell_size / noise_size[i]));
            if (w < 0.001) continue;
            vec2 q = world.xz / noise_size[i] + noise_base[i];
            float t = TIME * 0.45; // the same for all octaves, see octave_level
            vec3 a = noise_slope(q + vec2(t, 0.4 * t)), b = noise_slope(q * 1.0 + vec2(-0.6 * t, 0.7 * t) + 40.0);
            wave += w * vec3((a.x + b.x - 1.0) * noise_size[i], a.yz + b.yz);
        }
        const float tall = 0.16;
        world.y += deep * clamp(tall * wave.x, -0.3, 0.3);
        slope = -deep * tall * wave.yz;
    } else if (!ridge && height < water_level) slope = vec2(0.0);
#endif
    VERTEX.y = world.y;
}

#ifdef MIST
// A layer of mist over the sea. Its density falls off with height; the amount between the camera and a
// point follows from the integral along the line of sight.
uniform float mist_amount = 0.0;   // 0 to 1
uniform float mist_height = 5.0;   // approximate top above the water, at full amount
uniform vec3 mist_color : source_color;
uniform vec3 haze_color : source_color;
uniform float haze_density = 0.0;

vec4 mist(vec3 eye, vec3 point) {
    vec3 ray = point - eye;
    float dist = length(ray);
    float falloff = mist_height / 3.0;
    float base = ridge ? 0.0 : water_level;
    float top = base + mist_height;

    // Billows: look up noise where the line of sight enters the layer.
    float enter = eye.y > top && point.y < top ? (eye.y - top) / (eye.y - point.y) : (eye.y > top ? 1.0 : 0.0);
    vec2 p = (eye + ray * enter).xz;
    float px = dist * enter * 0.0015;
    float billow = 0.0;
    for (int i = 5; i < OCTAVES; i++) {
        float w = noise_weight[i] * 1.6 * (1.0 - smoothstep(0.25, 0.9, px / noise_size[i]));
        w *= smoothstep(4.0, 5.0, octave_level(i)); // the smallest octave fades in and out
        vec2 drift = vec2(0.12, 0.07) * TIME; // the same for all octaves, see octave_level
        if (w > 0.001) billow += w * (noise(p / noise_size[i] + noise_base[i] + drift) * 2.0 - 1.0);
    }

    float a = max(eye.y - base, 0.0) / falloff;
    float b = max(point.y - base - billow * mist_height * 0.35, 0.0) / falloff;
    float slope_ab = a - b;
    float mean = abs(slope_ab) > 0.001 ? (exp(-b) - exp(-a)) / slope_ab : exp(-a);
    // Distance is compressed, so that thin mist does not turn into a wall at the horizon.
    float path = dist / (1.0 + dist / 150.0);
    float strength = pow(mist_amount, 3.0) * exp(3.0) / falloff;
    float opacity = 1.0 - exp(-strength * mean * path);
    // Tops catch the light, hollows are darker and bluer.
    float lit = clamp(0.5 + 0.9 * billow, 0.0, 1.0);
    return vec4(mist_color * mix(vec3(0.62, 0.70, 0.80), vec3(1.0), lit), opacity);
}
#endif

// Tilts a normal by the slope of a relief on the surface.
vec3 tilt(vec3 n, vec3 slope3) {
    return normalize(n - (slope3 - n * dot(slope3, n)));
}

// Layers in the rock along lines of equal iteration count, which stay in place while zooming. Their width in units
// stays about the same, as finer ones fade in.
float layers(float count, float distance_to_shore, float wobble) {
    float level = log2(max(distance_to_shore, 0.25)) + 0.3, k = floor(level);
    float q = count * exp2(k);
    float a = noise(vec2(q + wobble * 0.5, 7.0)), b = noise(vec2(q * 2.0 + wobble * 0.5, 7.0));
    return (mix(a, b, level - k) * 2.0 - 1.0) * (1.0 - smoothstep(1e5, 5e5, q)); // too fine for a float
}

// Size of a pixel on a surface. Seen at a shallow angle, it is long and narrow; a size in between keeps texture there
// without flicker.
float footprint(vec3 dx, vec3 dy) {
    float a = length(dx), b = length(dy), most = max(a, b);
    return max(sqrt(a * b), 0.4 * most);
}

float contour_line(float value, float spacing, float width) {
    float d = abs(fract(value / spacing + 0.5) - 0.5) * spacing / width;
    return 1.0 - smoothstep(0.5, 1.6, d);
}

// Depth of the water as drawn
float bed_depth(float real, float share_inside) {
    // Triangles seen edge-on, as at the horizon, can give values far outside their range at the edges of a pixel.
    return 2.2 * clamp(real, 0.0, 1.0) + 4.0 * clamp(share_inside, 0.0, 1.0); // the set itself is deep
}

// Net of light that waves throw onto the ground: -0.2 to about 0.7. Its octaves fade in and out by their size.
float caustics(vec2 p, float px) {
    float sum = 0.0;
    for (int i = 1; i < 6; i++) {
        float l = octave_level(i);
        float w = smoothstep(1.5, 2.5, l) * (1.0 - smoothstep(3.5, 4.5, l)) * (1.0 - smoothstep(0.1, 0.4, px / noise_size[i]));
        if (w < 0.001) continue;
        vec2 q = p / noise_size[i] + noise_base[i];
        float t = TIME * 0.5;
        float net = 1.0 - abs(noise(q + vec2(t, 0.3 * t)) + noise(q + vec2(-0.4 * t, 0.8 * t) + 40.0) - 1.0) * 2.2;
        net = max(net, 0.0);
        sum += w * (net * net * net * 1.6 - 0.4);
    }
    return sum * 0.55;
}

void fragment() {
    if (all(greaterThan(world.xz, hole.xy)) && all(lessThan(world.xz, hole.zw))) discard;
    float px = max(length(dFdx(world.xz)), length(dFdy(world.xz)));
#ifndef CAVE
    px = footprint(vec3(dFdx(world.xz), 0.0), vec3(dFdy(world.xz), 0.0));
#endif
    vec2 lean = slope * min(1.0, 0.99 / max(length(slope), 1e-6)); // see bed_depth
    vec3 n = vec3(lean.x, sqrt(max(1.0 - dot(lean, lean), 0.02)), lean.y);
#ifdef CAVE
    float count = nu;
    vec3 flank = cross(dFdx(world), dFdy(world)); // of the triangle, which may be steep between two level corners
    float wall = smoothstep(0.6, 1.2, length(flank.xz) / max(abs(flank.y), 1e-9));
    if (solid && wall > 0.0) wall *= 1.0 - smoothstep(0.0, 0.05, rock(world.xz)); // cliffs have another cause
    if (wall > 0.0) {
        vec4 r = on_wall(world, raw(world.xz));
        float u = min(abs(r.x) / tunnel, 1.0);
        float fall = -2.0 * cave * u;
        vec2 rise = r.yz * fall / tunnel * (r.x < 0.0 ? -1.0 : 1.0);
        count = mix(nu, r.w, wall);
        n = normalize(mix(n, normalize(vec3(-rise.x, 1.0, -rise.y)), wall));
    }
    n = -n; // seen from below
    float upright = smoothstep(0.80, 0.60, abs(n.y));
    float g = grain(world.xz, mat2(1.0), px);
    if (upright > 0.0) {
        float px3 = max(length(dFdx(world)), length(dFdy(world)));
        g = mix(g, mix(grain(world.zy, mat2(vec2(0.0), vec2(1.0, 0.0)), px3), grain(world.xy, mat2(vec2(1.0, 0.0), vec2(0.0)), px3),
            smoothstep(-0.2, 0.2, abs(n.z) - abs(n.x))), upright);
    }
    float w = max(fwidth(count), 1e-5);
    // Neither inside the set, where there is no count, nor where it changes too much from one grid point to the next.
    float clear = (1.0 - smoothstep(0.0, 0.5, inside)) * (1.0 - smoothstep(0.4, 1.0, w / px * cell_size));
    ALBEDO = mix(rock_color, shore_color, 0.35 + 0.3 * clear * sin(TAU * count / color_period)) * (1.0 + 0.45 * g * texture_strength);
    ROUGHNESS = 0.8;
    SPECULAR = 0.3;
    // Veins that glow faintly along lines of equal iteration count, so that distant walls can be made out.
    float vein = contour_line(count, 1.0, max(w, 0.03)) * (1.0 - smoothstep(0.15, 0.6, w)) * clear;
    EMISSION = (0.5 + 0.5 * cos(TAU * (count / color_period + vec3(0.0, 0.33, 0.67)))) * vein * (0.35 + glow);
#else
    bool water = ridge ? inside > 0.5 : height < water_level;

    if (water) {
        vec2 wave = vec2(0.0);
        for (int i = 0; i < 6; i++) {
            float w = noise_weight[i] * (1.0 - smoothstep(0.25, 0.9, px / noise_size[i]));
            w *= 1.0 - smoothstep(4.0, 5.0, octave_level(i)); // the largest octave fades in and out
            if (w < 0.001) continue;
            vec2 q = world.xz / noise_size[i] + noise_base[i];
            float t = TIME * 0.7; // the same for all octaves, see octave_level
            wave += w * 5.0 * (vec2(noise(q + vec2(t, 0.4 * t)), noise(q + vec2(-0.5 * t, t) + 40.0)) * 2.0 - 1.0);
        }
        n = normalize(vec3(lean.x + wave.x * 0.05, 1.0, lean.y + wave.y * 0.05));
        // Real depth is at most the water level, except inside the set. It is drawn deeper than it is.
        float depth = ridge ? 1.5 : bed_depth(water_level - height, inside);
        vec3 body = mix(shallow_color, deep_color, 1.0 - exp(-0.9 * depth));
        vec3 passed = vec3(0.0); // share of the light that comes from the ground
        ALBEDO = body;
        float clear = exp(-1.3 * depth) * float(!ridge);
        if (clear > 0.02) {
            // Look through the surface, bent by the waves, to where the line of sight meets the ground.
            vec3 look = normalize(world - CAMERA_POSITION_WORLD);
            vec3 down = refract(look, normalize(vec3(n.x * 1.5, n.y, n.z * 1.5)), 0.75);
            vec2 aside = down.xz / max(-down.y, 0.3) * (1.0 - smoothstep(0.03, 0.2, px));
            vec2 g = (world.xz - level_position) / cell_size;
            vec2 bed = world.xz + aside * depth;
            float under = depth;
            for (int i = 0; i < 2 && px < 0.2; i++) {
                // Difference between two samples, so that the blending with the coarser grid does not matter.
                vec4 here = at(shape_fine, g + base_fine), there = at(shape_fine, clamp(g + (bed - world.xz) / cell_size, vec2(-float(half_cells)), vec2(float(half_cells))) + base_fine);
                under = bed_depth(water_level - height + (here.r - there.r) * cell_size, inside + there.a - here.a);
                bed = world.xz + aside * min(under, depth + 0.6);
            }
            float g_bed = grain(bed, mat2(1.0), px) * texture_strength;
            vec3 sand = shore_color * (0.78 + 0.30 * g_bed);
            sand = mix(sand, rock_color * (0.7 + 0.5 * g_bed), smoothstep(0.15, 0.5, g_bed + 0.35 * under) * 0.6);
            sand *= 1.0 + caustics(bed, px) * smoothstep(0.03, 0.4, under) * exp(-0.7 * under) * texture_strength;
            // Water swallows the colours that it does not have itself.
            vec3 own = shallow_color / max(max(shallow_color.r, max(shallow_color.g, shallow_color.b)), 1e-3);
            float path = under * (1.0 + 1.0 / max(-down.y, 0.3)) * 0.5;
            passed = exp(-path * (0.9 + 2.6 * (1.0 - own)));
            ALBEDO = mix(body, sand, passed);
        }
        // Foam comes and goes along the shore, broken up by noise. Low surf runs in from further out.
        float lace = grain(world.xz + vec2(0.1, 0.06) * sin(TIME * 0.5), mat2(1.0), px);
        float reach = 0.10 + 0.07 * sin(TIME * 0.8 + 3.0 * lace);
        float foam = ridge ? 0.0 : smoothstep(reach + 0.08, reach - 0.05, depth + 0.20 * lace);
        float swell = fract(depth * 1.6 + TIME * 0.11 + 0.25 * lace);
        float surf = smoothstep(0.80, 0.97, swell) * (1.0 - smoothstep(0.97, 1.0, swell)) * smoothstep(0.05, 0.25, depth) * (1.0 - smoothstep(0.35, 0.85, depth));
        foam = max(foam, ridge ? 0.0 : surf * smoothstep(-0.1, 0.35, lace)) * (1.0 - smoothstep(0.03, 0.4, px));
        ALBEDO = mix(ALBEDO, vec3(0.9), foam * 0.75);
        ROUGHNESS = mix(mix(0.05, 0.2, smoothstep(0.02, 1.0, px)), 0.8, foam);
        SPECULAR = 0.5;
        METALLIC = 0.0;
        EMISSION = deep_color * glow * 0.15;
    } else {
        // On steep faces use a vertical projection, otherwise the pattern smears.
        float upright = smoothstep(0.80, 0.60, n.y);
        float steep_rock = 1.0 - smoothstep(0.55, 0.85, level_ground);
        vec3 b = bumps(world.xz, mat2(1.0), px, steep_rock);
        vec3 bend = vec3(b.y, 0.0, b.z);
        float g = b.x;
        if (upright > 0.0) {
            float px3 = footprint(dFdx(world), dFdy(world));
            float facing = smoothstep(-0.2, 0.2, abs(slope.y) - abs(slope.x));
            vec3 x = bumps(world.zy, mat2(vec2(0.0), vec2(1.0, 0.0)), px3, steep_rock), z = bumps(world.xy, mat2(vec2(1.0, 0.0), vec2(0.0)), px3, steep_rock);
            g = mix(g, mix(x.x, z.x, facing), upright);
            bend = mix(bend, mix(vec3(0.0, x.z, x.y), vec3(z.y, z.z, 0.0), facing), upright);
        }
        g *= texture_strength;
        float rise = ridge ? -height : height - water_level;
        float near_set = 1.0 - smoothstep(0.15, 0.9, abs(rise) + g * 0.25);
        float band = 0.5 + 0.5 * sin(TAU * nu / color_period + g * 0.8);
        // Snow follows the iteration count, so it stays in place on a hill while zooming.
        float cold = 0.5 + 0.5 * sin(TAU * nu / (color_period * 0.7) + 1.0) + g * 0.35;
        float snowy = smoothstep(1.0 - snow, 1.12 - snow, cold) * step(0.001, snow) * smoothstep(1.0, 4.0, rise);
        snowy *= smoothstep(0.6, 0.85, level_ground);
        float rocky = 1.0 - smoothstep(0.62, 0.78, level_ground + g * 0.08);
        if (plateau > 0.0) {
            // A hill must look the same at every scale, although it shrinks when zooming out: rock at its foot,
            // which belongs to the shore, and one material above. A snow line at some height would cross the hill
            // while zooming; one at an iteration count would draw stripes around it. So snow covers whole regions.
            rocky = 1.0 - smoothstep(0.15, 0.3, risen + g * 0.08);
            float cold_region = 0.5 + 0.5 * sin(TAU * nu / (color_period * 4.0) + 1.0) + g * 0.02;
            snowy = smoothstep(1.0 - snow, 1.02 - snow, cold_region) * step(0.001, snow);
        }
        float strata = layers(nu, shore_distance, g) * texture_strength;
        vec3 stone = rock_color * (1.0 + 0.35 * strata) * mix(vec3(1.0), vec3(1.08, 1.0, 0.90), 0.5 + 0.5 * strata);
        vec3 col = mix(low_color, high_color, clamp(band + 0.45 * g, 0.0, 1.0));
        col = mix(col, 0.5 + 0.45 * cos(TAU * (nu / color_period + vec3(0.0, 0.33, 0.67))), rainbow);
        col = mix(col, peak_color, snowy);
        col = mix(col, stone, rocky * (1.0 - rainbow));
        col = mix(col, shore_color, near_set);
        float wet = ridge ? 0.0 : 1.0 - smoothstep(0.02, 0.14 + 0.03 * sin(TIME * 0.8), rise + 0.05 * g);
        col *= 1.0 - 0.22 * wet; // sand that a wave has just left
        // Hollows in the surface are darker, get less light from the sky, and tilt the light of the sun.
        float smoothed = max(snowy * (1.0 - rocky) * 0.75, near_set * 0.7);
        ALBEDO = col * (1.0 + mix(0.45, 0.12, smoothed) * g);
        AO = clamp(1.0 + 0.9 * g * (1.0 - smoothed), 0.35, 1.0);
        AO_LIGHT_AFFECT = 0.25;
        n = tilt(n, bend * texture_strength * mix(0.5, 0.8, rocky) * (1.0 - smoothed));
        ROUGHNESS = mix(mix(0.95, 0.8, rocky), 0.55, snowy * (1.0 - rocky));
        SPECULAR = 0.3;
        // Glowing contour lines of the iteration count,
        // spaced so that they stay about 10 to 20 pixels apart at any distance and zoom.
        float w = max(fwidth(nu), 1e-5);
        float octave = max(log2(w * 10.0), -6.0);
        float spacing = exp2(ceil(octave));
        float minor = contour_line(nu, spacing, w) * smoothstep(0.0, 0.6, ceil(octave) - octave);
        float contour = max(contour_line(nu, spacing * 2.0, w), 0.8 * minor) * (1.0 - smoothstep(1.0, 4.0, w));
        vec3 neon = 0.5 + 0.5 * cos(TAU * (nu / color_period + vec3(0.0, 0.33, 0.67)));
        EMISSION = glow * (neon * contour * 2.0 + shore_color * near_set * 0.5);
        if (show_materials) { // red rock, green grass, blue snow, black sand
            EMISSION = vec3(rocky, (1.0 - snowy) * (1.0 - rocky), snowy * (1.0 - rocky)) * (1.0 - near_set);
        }
    }
    ALBEDO *= sunlit(world.xz);
    if (show_materials) {
        if (water) EMISSION = vec3(1.0, 0.0, 1.0);
        ALBEDO = vec3(0.0);
        SPECULAR = 0.0;
    }
#endif
    NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
#ifdef MIST
    // Writing FOG replaces the engine's haze, so it is added here again, in front of the mist.
    vec4 m = mist(CAMERA_POSITION_WORLD, world);
    float haze = 1.0 - exp(-distance(CAMERA_POSITION_WORLD, world) * haze_density);
    float total = 1.0 - (1.0 - m.a) * (1.0 - haze);
    // Haze and mist glow in the direction of the sun.
    float toward = pow(max(dot(normalize(world - CAMERA_POSITION_WORLD), sun_direction), 0.0), 5.0);
    m.rgb *= 0.86;
    m.rgb += sun_color * 0.25 * toward;
    vec3 air = haze_color + sun_color * 0.22 * toward;
    FOG = vec4((m.rgb * m.a * (1.0 - haze) + air * haze) / max(total, 1e-4), total);
#endif
}
