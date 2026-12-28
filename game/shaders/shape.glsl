#[compute]
#version 450

// Turns fractal samples into height and normals. GPU twin of src/Mandel.Core/TerrainShape.cs,
// plus smoothing of detail that is finer than the grid.

layout(local_size_x = 8, local_size_y = 8) in;

layout(set = 0, binding = 0, rgba32f) uniform restrict readonly image2D field;
// r = height in cells, g/b = normal x/z, a = share of set interior
layout(set = 0, binding = 1, rgba32f) uniform restrict writeonly image2D shape;
// r = smooth iteration count, g = distance estimate in cells
layout(set = 0, binding = 2, rgba32f) uniform restrict writeonly image2D tint;

layout(push_constant, std430) uniform Params {
    float steepness;  // negative for ridge orientation
    float terraces;
    float period;
    float limit;      // PlaneDistanceLimit in cells
    ivec2 origin;     // first texel of this job
    ivec2 pad;
} p;

const float TAU = 6.28318530718;

// The texture wraps around, see Terrain.cs.
vec4 fetch(ivec2 t) {
    ivec2 size = imageSize(field);
    return imageLoad(field, (t + size) % size);
}

float height(vec4 s) {
    if (s.r <= 0.0) return 0.0;
    float fade = p.terraces * smoothstep(1.5, 5.0, s.r);
    float d = s.r / (1.0 + s.r / p.limit);
    return p.steepness * d * (1.0 + fade * sin(TAU * s.g / p.period));
}

// x = height, y = interior share
vec2 smoothed(ivec2 t) {
    vec4 s = fetch(t);
    if (s.r > 6.0) return vec2(height(s), 0.0);
    vec2 sum = vec2(0.0);
    float total = 0.0;
    for (int y = -2; y <= 2; y++) {
        for (int x = -2; x <= 2; x++) {
            vec4 q = fetch(t + ivec2(x, y));
            float w = float((3 - abs(x)) * (3 - abs(y)));
            sum += w * vec2(height(q), q.r <= 0.0 ? 1.0 : 0.0);
            total += w;
        }
    }
    sum /= total;
    float keep = smoothstep(2.0, 6.0, s.r);
    return vec2(mix(sum.x, height(s), keep), sum.y * (1.0 - keep));
}

void main() {
    ivec2 t = p.origin + ivec2(gl_GlobalInvocationID.xy);
    vec4 s = fetch(t);
    vec2 c = smoothed(t);
    float dx = smoothed(t + ivec2(1, 0)).x - smoothed(t - ivec2(1, 0)).x;
    float dz = smoothed(t + ivec2(0, 1)).x - smoothed(t - ivec2(0, 1)).x;
    vec3 n = normalize(vec3(-dx, 2.0, -dz));
    imageStore(shape, t, vec4(c.x, n.x, n.z, c.y));
    imageStore(tint, t, vec4(s.g, s.r, 0.0, 1.0));
}
