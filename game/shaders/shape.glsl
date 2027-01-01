#[compute]
#version 450

// Turns fractal samples into height and normals. GPU twin of src/Mandel.Core/TerrainShape.cs,
// plus smoothing of detail that is finer than the grid.

layout(local_size_x = 8, local_size_y = 8) in;

layout(set = 0, binding = 0, rgba32f) uniform restrict readonly image2D field;
// r = height in cells, g/b = normal x/z, a = share of set interior
layout(set = 0, binding = 1, rgba32f) uniform restrict writeonly image2D shape;
// r = smooth iteration count, g = distance estimate in cells, b = upward part of the normal of the large shapes only
layout(set = 0, binding = 2, rgba32f) uniform restrict writeonly image2D tint;

layout(push_constant, std430) uniform Params {
    float steepness;  // negative for ridge orientation
    float terraces;
    float period;
    float limit;      // PlaneDistanceLimit in cells
    ivec2 origin;     // first texel of this job
    ivec2 spot;       // lattice position of that texel, see Spot in Crags.cs
    int level;
    float crags;
    ivec2 pad;
} p;

const float TAU = 6.28318530718;

// The texture wraps around, see Terrain.cs.
vec4 fetch(ivec2 t) {
    ivec2 size = imageSize(field);
    return imageLoad(field, (t + size) % size);
}

// Twin of Crags.cs
float hash(ivec2 q, uint seed) {
    uint h = uint(q.x & 1023) * 374761393u + uint(q.y & 1023) * 668265263u + seed * 2246822519u;
    h = (h ^ (h >> 13)) * 1274126177u;
    h ^= h >> 16;
    return float(h & 0xffffffu) / 16777216.0;
}

float noise(ivec2 at, int j) {
    ivec2 i = at >> j;
    uint seed = uint(p.level + j);
    vec2 f = vec2(at - (i << j)) / float(1 << j);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash(i, seed), b = hash(i + ivec2(1, 0), seed), c = hash(i + ivec2(0, 1), seed), d = hash(i + ivec2(1, 1), seed);
    return a + (b - a) * f.x + (c - a) * f.y + (a - b - c + d) * f.x * f.y;
}

// y = only the ledges that are large for their place. Finer grids add smaller ones, as steep as these. What the ground is made of
// depends on y, or it would change on approach.
vec2 crags(ivec2 at, float d) {
    const int finest = 2;
    if (!(d > 6.0)) return vec2(0.0);
    vec2 sum = vec2(0.0), gain = vec2(1.0);
    float size = log2(d);
    for (int j = min(int(floor(size - 0.7)), 12); j >= finest && float(j) >= size - 6.0; j--) {
        float t = size - float(j);
        vec2 weight = smoothstep(0.7, 2.0, t) * vec2((1.0 - smoothstep(4.5, 6.0, t)) * (j == finest ? 0.5 : 1.0), 1.0 - smoothstep(2.5, 3.5, t));
        float v = smoothstep(0.36, 0.64, noise(at, j)) - 0.5;
        sum += weight * gain * v * float(1 << j);
        gain *= 1.0 + weight * 0.9 * v;
    }
    return sum * 0.45;
}

// y = the large shapes only. "at" is the texel, which may lie outside the texture before wrapping around.
vec2 height(vec4 s, ivec2 at) {
    if (s.r <= 0.0) return vec2(0.0);
    float fade = p.terraces * smoothstep(1.5, 5.0, s.r);
    float d = s.r / (1.0 + s.r / p.limit);
    vec2 h = vec2(d) * (1.0 + fade * sin(TAU * s.g / p.period));
    if (p.crags > 0.0) h += p.crags * crags(p.spot + at - p.origin, d);
    return p.steepness * h;
}

// x = height, y = interior share, z = height of the large shapes
vec3 smoothed(ivec2 t) {
    vec4 s = fetch(t);
    vec2 h = height(s, t);
    if (s.r > 6.0) return vec3(h.x, 0.0, h.y);
    vec3 sum = vec3(0.0);
    float total = 0.0;
    for (int y = -2; y <= 2; y++) {
        for (int x = -2; x <= 2; x++) {
            vec4 q = fetch(t + ivec2(x, y));
            float w = float((3 - abs(x)) * (3 - abs(y)));
            vec2 g = height(q, t + ivec2(x, y));
            sum += w * vec3(g.x, q.r <= 0.0 ? 1.0 : 0.0, g.y);
            total += w;
        }
    }
    sum /= total;
    float keep = smoothstep(2.0, 6.0, s.r);
    return vec3(mix(sum.x, h.x, keep), sum.y * (1.0 - keep), mix(sum.z, h.y, keep));
}

void main() {
    ivec2 t = p.origin + ivec2(gl_GlobalInvocationID.xy);
    vec4 s = fetch(t);
    vec3 c = smoothed(t);
    vec3 dx = smoothed(t + ivec2(1, 0)) - smoothed(t - ivec2(1, 0));
    vec3 dz = smoothed(t + ivec2(0, 1)) - smoothed(t - ivec2(0, 1));
    vec3 n = normalize(vec3(-dx.x, 2.0, -dz.x));
    imageStore(shape, t, vec4(c.x, n.x, n.z, c.y));
    imageStore(tint, t, vec4(s.g, s.r, normalize(vec3(-dx.z, 2.0, -dz.z)).y, 1.0));
}
