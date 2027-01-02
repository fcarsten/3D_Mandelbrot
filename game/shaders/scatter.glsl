#[compute]
#version 450

// Places plants and stones: every instance belongs to a cell of a lattice in the plane, and reads the ground there from the
// grids of the terrain. Those that have grown and may be in view are written to the buffer of a MultiMesh, and their number to
// its draw command. See Scatter.cs; scatter.gdshader draws them.

layout(local_size_x = 8, local_size_y = 8) in;

const int GRIDS = 9;
const float TAU = 6.28318530718;

struct Instance {
    vec4 rows[3]; // transform
    vec4 custom;  // see scatter.gdshader
};

layout(set = 0, binding = 0, std430) restrict writeonly buffer Instances { Instance instances[]; };
layout(set = 0, binding = 1, std430) restrict buffer Command { uint command[]; }; // [1] = number of instances
layout(set = 0, binding = 2) uniform sampler2D grids[GRIDS]; // shape textures, from fine to coarse
layout(set = 0, binding = 3) uniform sampler2D tints[GRIDS];
layout(set = 0, binding = 4, std140) uniform Params {
    vec4 places[GRIDS];  // position in the scene, texel there
    vec4 blends[GRIDS];  // x: see fade in terrain.gdshader
    vec4 planes[6];      // of the view, pointing outwards
    vec2 inside_cell;    // position of the viewer in its cell of the lattice, 0 to 1
    ivec2 lattice;       // that cell, modulo 1024
    int count;
    float half_cells;
    float cell;          // of the first grid; each following one has cells twice as large
    int side;            // the cells form a square of this size
    float spacing;       // size of a cell in units
    int seed;
    float presence;      // 0 to 1: share of the instances that have grown
    int kind;            // 0 conifers, 1 stones, 2 grass, 3 broadleaf trees, 4 bushes, 5 flowers
    float size;
    float margin;        // distance outside the view up to which shadows matter
    float water_level;
    float ridge;
    float flatten;
    float plateau;
    float snow;
    float color_period;
    vec4 eye;            // position of the camera; w: size that needs detail at a distance of 1 is 1 / w
    int shape;           // 0 = the only one, 1 = detailed, for close by, 2 = simple, for the distance
    int all_far;         // for tests, see Scatter.Far
    vec4 clearings[4];   // position of areas, radius without trees, bushes and stones, radius without any plants
};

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

// Smooth noise over patches of 2^bits cells. A power of two, as the pattern has to go on where the cells start again at 0.
float patches(ivec2 id, int bits) {
    vec2 p = vec2(id) / float(1 << bits), f = fract(p);
    ivec2 i = id >> bits;
    int last = (1024 >> bits) - 1;
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(random(i & last, 50).x, random((i + ivec2(1, 0)) & last, 50).x, f.x),
        mix(random((i + ivec2(0, 1)) & last, 50).x, random((i + ivec2(1, 1)) & last, 50).x, f.x), f.y);
}

// Raw height in units, normal x/z, iteration count
vec4 grid(int level, vec2 p) {
    float c = cell * exp2(float(level));
    vec2 uv = ((p - places[level].xy) / c + places[level].zw + 0.5) / vec2(textureSize(grids[level], 0));
    return vec4(textureLod(grids[level], uv, 0.0).rgb, textureLod(tints[level], uv, 0.0).r) * vec4(c, 1.0, 1.0, 1.0);
}

// Upward part of the normal that decides about rock or grass
float upward(int level, vec2 p) {
    vec2 uv = ((p - places[level].xy) / (cell * exp2(float(level))) + places[level].zw + 0.5) / vec2(textureSize(tints[level], 0));
    return textureLod(tints[level], uv, 0.0).b;
}

// The same choice and blending of grids as the terrain
vec4 land(vec2 p) {
    for (int i = 0; i < count; i++) {
        vec2 a = abs(p - places[i].xy) / (cell * exp2(float(i)) * half_cells);
        float r = max(a.x, a.y);
        if (r >= 0.98 && i < count - 1) continue;
        float k = i == count - 1 ? 0.0 : max(smoothstep(0.75, 0.98, r), 1.0 - blends[i].x);
        vec4 s = grid(i, p);
        return k > 0.0 ? mix(s, grid(i + 1, p), k) : s;
    }
    return vec4(0.0);
}

// Height as in terrain.gdshader
float shaped(vec4 s) {
    if (plateau > 0.0) {
        float f = s.r / (plateau + abs(s.r));
        return plateau * f * (1.0 + 0.35 * abs(f) * sin(TAU * s.a / 3.0));
    }
    return flatten > 0.0 ? sign(s.r) * log(1.0 + abs(s.r) * flatten / 12.0) * 12.0 / flatten : s.r;
}

void main() {
    ivec2 at = ivec2(gl_GlobalInvocationID.xy) - side / 2;
    ivec2 id = lattice + at;
    vec4 r = random(id, 0), q = random(id, 1);
    vec2 p = (vec2(at) + r.xy - inside_cell) * spacing;
    float grown = smoothstep(q.x * 0.6, q.x * 0.6 + 0.4, presence);
    grown *= 1.0 - smoothstep(0.7, 1.0, length(p) / (float(side / 2 - 1) * spacing));
    if (grown <= 0.01) return;
    for (int i = 0; i < 4; i++) if (distance(p, clearings[i].xy) < (kind != 2 && kind != 5 ? clearings[i].z : clearings[i].w)) return;
    vec4 s = land(p);
    float height = shaped(s);

    // Whether something grows is decided by one grid that covers all the lattice. The grids of the land get finer on approach, and
    // plants would vanish or appear before the eyes of the viewer.
    int fixed_grid = 0;
    while (fixed_grid < count - 1 && cell * exp2(float(fixed_grid)) * half_cells * 0.75 < float(side / 2) * spacing) fixed_grid++;
    vec4 t = grid(fixed_grid, p);
    float level = upward(fixed_grid, p);
    float rise = ridge > 0.5 ? -shaped(t) : shaped(t) - water_level;
    float cold = 0.5 + 0.5 * sin(TAU * t.a / (color_period * 0.7) + 1.0);
    float snowy = plateau > 0.0 ? 0.0 : smoothstep(1.0 - snow, 1.12 - snow, cold) * step(0.001, snow) * smoothstep(1.0, 4.0, rise);
    float woods = patches(id, kind == 2 ? 5 : kind == 5 ? 4 : 3);
    float north = smoothstep(0.35, 0.6, cold); // where conifers replace broadleaf trees
    float chance;
    if (kind == 0) chance = smoothstep(0.36, 0.56, woods) * smoothstep(0.72, 0.84, level) * smoothstep(1.2, 2.5, rise) * 0.85 * north;
    else if (kind == 1) chance = (0.12 + 0.5 * smoothstep(0.6, 0.8, woods)) * smoothstep(-0.15, 0.1, rise) * smoothstep(0.35, 0.6, level);
    else if (kind == 3) chance = smoothstep(0.36, 0.56, woods) * smoothstep(0.76, 0.86, level) * smoothstep(1.0, 2.0, rise) * 0.8 * (1.0 - north);
    else if (kind == 4) chance = smoothstep(0.42, 0.66, woods) * smoothstep(0.62, 0.76, level) * smoothstep(0.7, 1.4, rise) * 0.55 * (1.0 - 0.7 * snowy);
    else if (kind == 5) chance = smoothstep(0.5, 0.7, woods) * smoothstep(0.8, 0.9, level) * smoothstep(0.9, 1.6, rise) * 0.8 * (1.0 - snowy);
    else chance = (0.35 + 0.65 * smoothstep(0.3, 0.6, woods)) * smoothstep(0.70, 0.82, level) * smoothstep(0.9, 1.6, rise) * (1.0 - snowy);
    if (ridge > 0.5 && kind != 1) chance *= step(0.5, rise);
    if (r.z >= chance) return;
    // Where the finer land turns out to be under water, plants shrink, as gradually as that land is blended in.
    if (kind != 1) grown *= smoothstep(0.0, 0.5, ridge > 0.5 ? -height : height - water_level);
    if (grown <= 0.01) return;

    float big = size * grown * (kind == 1 ? 0.25 + 1.6 * q.y * q.y * q.y : 0.65 + 0.7 * q.y);
    float turn = r.w * TAU;
    mat3 spin = mat3(vec3(cos(turn), 0.0, sin(turn)), vec3(0.0, 1.0, 0.0), vec3(-sin(turn), 0.0, cos(turn)));
    vec3 stretch = kind == 1 ? vec3(0.8 + 0.5 * q.z, 0.55 + 0.5 * q.w, 1.0) : vec3(1.0, 0.85 + 0.4 * q.z, 1.0);
    vec3 base = vec3(p.x, height - (kind == 1 ? 0.18 : 0.04) * big, p.y);
    for (int i = 0; i < 6; i++) {
        if (dot(planes[i].xyz, base) - planes[i].w > margin + 1.5 * big) return;
    }

    // Plants change at different distances, so that no line of change is seen.
    float nearness = big * eye.w / (distance(eye.xyz, base) * (0.85 + 0.3 * q.w));
    if (all_far > 0) nearness = all_far == 1 ? 0.5 : 1.0001;
    if (shape != 0 && (nearness > 1.0) != (shape == 1)) return;
    float far = shape == 1 ? 1.0 - smoothstep(1.0, 2.0, nearness) : 0.0; // the detailed shape starts out with the look of the simple one

    Instance o;
    mat3 m = spin * mat3(vec3(stretch.x, 0.0, 0.0), vec3(0.0, stretch.y, 0.0), vec3(0.0, 0.0, stretch.z)) * big;
    for (int i = 0; i < 3; i++) o.rows[i] = vec4(m[0][i], m[1][i], m[2][i], base[i]);
    o.custom = vec4(fract(s.a / color_period), q.z, kind == 2 ? s.gb : kind == 5 ? vec2(random((id >> 4) & 63, 60).x, 0.0) : vec2(snowy, far));
    instances[atomicAdd(command[1], 1u)] = o;
}
