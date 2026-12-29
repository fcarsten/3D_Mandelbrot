#[versions]

f32 = "#define KERNEL_F32";
f64 = "#define KERNEL_F64";
perturb = "#define KERNEL_PERTURB";

#[compute]
#version 450

// GPU twin of src/Mandel.Core/Fractal.cs. Keep both in step.
#VERSION_DEFINES

layout(local_size_x = 8, local_size_y = 8) in;

// r = distance estimate in cells (0 = did not escape), g = smooth iteration count, b = iterations
layout(set = 0, binding = 0, rgba32f) uniform restrict writeonly image2D result;

#ifdef KERNEL_PERTURB
layout(set = 0, binding = 1, std430) restrict readonly buffer Orbit { vec2 orbit[]; };
#endif

layout(push_constant, std430) uniform Params {
#ifdef KERNEL_F64
    dvec2 first;   // position of the first sample
#else
    vec2 first;     // position of the first sample; for perturb relative to the reference point
    vec2 absolute;  // perturb only: approximate absolute position of the reference point
#endif
    ivec2 origin;  // first texel of this job
    float cell;
    int max_iterations;
    int orbit_length;
    int pad1;
    int pad2;
    int pad3;
} p;

const float BAILOUT = 1e6;
// Squared derivative beyond which the point is less than about 1e-10 cells from the boundary. Going on
// would overflow 32-bit floats and end in NaN.
const float HOPELESS = 1e34;
// Inside the set the derivative stays bounded, at its edge it explodes. This tells the two apart when the iterations run out.
const float EDGE = 1e4;

vec2 mul(vec2 a, vec2 b) { return vec2(a.x * b.x - a.y * b.y, a.x * b.y + a.y * b.x); }

void main() {
    ivec2 texel = p.origin + ivec2(gl_GlobalInvocationID.xy);
    vec2 offset = vec2(gl_GlobalInvocationID.xy) * p.cell;
    vec2 z = vec2(0.0);
    vec2 dz = vec2(0.0);  // derivative times cell size
    int n = 0;
    bool escaped = false;

#ifdef KERNEL_PERTURB
    // Skip the main cardioid and period-2 disc. The margin covers 32-bit rounding.
    vec2 a = p.absolute + p.first + offset;
    float q = (a.x - 0.25) * (a.x - 0.25) + a.y * a.y;
    if (q * (q + a.x - 0.25) < 0.25 * a.y * a.y - 1e-5
        || (a.x + 1.0) * (a.x + 1.0) + a.y * a.y < 0.0625 - 1e-5) {
        imageStore(result, texel, vec4(0.0, float(p.max_iterations), 0.0, 1.0));
        return;
    }
#endif

#if defined(KERNEL_PERTURB)
    vec2 dc = p.first + offset;
    vec2 d = vec2(0.0);
    int m = 0;
    while (n < p.max_iterations) {
        dz = 2.0 * mul(z, dz) + vec2(p.cell, 0.0);
        if (dot(dz, dz) > HOPELESS) break;
        d = mul(2.0 * orbit[m] + d, d) + dc;
        m++;
        n++;
        z = orbit[m] + d;
        float r2 = dot(z, z);
        if (r2 > BAILOUT * BAILOUT) { escaped = true; break; }
        if (r2 < dot(d, d) || m == p.orbit_length - 1) { d = z; m = 0; }
    }
#elif defined(KERNEL_F64)
    dvec2 c = p.first + dvec2(offset);
    dvec2 zd = dvec2(0.0);
    while (n < p.max_iterations) {
        dz = 2.0 * mul(z, dz) + vec2(p.cell, 0.0);
        if (dot(dz, dz) > HOPELESS) break;
        zd = dvec2(zd.x * zd.x - zd.y * zd.y, 2.0 * zd.x * zd.y) + c;
        z = vec2(zd);
        n++;
        if (dot(z, z) > BAILOUT * BAILOUT) { escaped = true; break; }
    }
#else
    vec2 c = p.first + offset;
    while (n < p.max_iterations) {
        dz = 2.0 * mul(z, dz) + vec2(p.cell, 0.0);
        if (dot(dz, dz) > HOPELESS) break;
        z = mul(z, z) + c;
        n++;
        if (dot(z, z) > BAILOUT * BAILOUT) { escaped = true; break; }
    }
#endif

    // Points at the edge count as land at height zero, not as interior. Whether they escape in time depends on rounding.
    vec4 o = vec4(n < p.max_iterations || dot(dz, dz) > EDGE ? 1e-9 : 0.0, float(n), float(n), 1.0);
    if (escaped) {
        float a = length(z);
        float la = log(a);
        o.r = 2.0 * a * la / length(dz);
        o.g = float(n) - log2(la / log(BAILOUT));
    }
    imageStore(result, texel, o);
}
