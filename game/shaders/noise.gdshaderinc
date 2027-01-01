// Surface texture, shared by terrain and cave floor.

// Noise octaves tied to the complex plane, see Terrain.SetNoise.
const int OCTAVES = 9;
uniform vec2 noise_base[OCTAVES];
uniform float noise_size[OCTAVES];
uniform float noise_weight[OCTAVES];
// Finer ones, only for ground seen from close by, see Terrain.SetCloseNoise.
const int CLOSE_OCTAVES = 4;
const float CLOSE = 0.034;         // size of a pixel from which on none of them would be visible
uniform vec2 close_base[CLOSE_OCTAVES];
uniform float close_size[CLOSE_OCTAVES];
uniform float close_weight[CLOSE_OCTAVES];
uniform float octave_shift;        // size of the first octave, -1 to 0

// While zooming, an octave moves on to the next index each time the scale doubles. Whatever depends on the
// octave must therefore follow its size, not its index, or the pattern jumps at that moment.
// Size of an octave as a continuous number: index - 1 to index.
float octave_level(int i) {
    return float(i) + octave_shift;
}

float hash(vec2 p) {
    p = mod(p, 1024.0); // same period as noise_base
    vec3 q = fract(vec3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

float noise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x),
        mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

// Noise and its slope.
vec3 noise_slope(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f), du = 6.0 * f * (1.0 - f);
    float a = hash(i), b = hash(i + vec2(1, 0)), c = hash(i + vec2(0, 1)), d = hash(i + vec2(1, 1));
    float k = a - b - c + d;
    return vec3(a + (b - a) * u.x + (c - a) * u.y + k * u.x * u.y, du * (vec2(b - a, c - a) + k * u.yx));
}

// Surface relief: like grain, but also returns the slope in y and z. Every octave is as steep as the others, so the
// surface looks alike at every scale. "ridged" from 0, rounded lumps, to 1, sharp edges.
vec3 bumps(vec2 p, mat2 plane, float px, float ridged) {
    vec3 sum = vec3(0.0);
    for (int i = px < CLOSE ? -CLOSE_OCTAVES : 0; i < OCTAVES; i++) {
        int c = i + CLOSE_OCTAVES;
        float size = i < 0 ? close_size[c] : noise_size[i];
        float w = (i < 0 ? close_weight[c] : noise_weight[i]) * (1.0 - smoothstep(0.25, 0.9, px / size));
        if (w < 0.001) continue;
        vec3 s = noise_slope(p / size + plane * (i < 0 ? close_base[c] : noise_base[i]));
        s = vec3(s.x * 2.0 - 1.0, 2.0 * s.yz);
        vec3 edge = vec3(1.0 - 2.0 * abs(s.x), -2.0 * (s.x < 0.0 ? -1.0 : 1.0) * s.yz);
        sum += w * mix(s, edge, ridged);
    }
    return sum * 1.6;
}

// Sum of octaves, each fading out where it would be smaller than a pixel. "plane" maps the horizontal base
// offset to the projection in use.
float grain(vec2 p, mat2 plane, float px) {
    float sum = 0.0;
    for (int i = 0; i < OCTAVES; i++) {
        float w = noise_weight[i] * (1.0 - smoothstep(0.25, 0.9, px / noise_size[i]));
        if (w > 0.001) sum += w * (noise(p / noise_size[i] + plane * noise_base[i]) * 2.0 - 1.0);
    }
    for (int i = 0; i < CLOSE_OCTAVES && px < CLOSE; i++) {
        float w = close_weight[i] * (1.0 - smoothstep(0.25, 0.9, px / close_size[i]));
        if (w > 0.001) sum += w * (noise(p / close_size[i] + plane * close_base[i]) * 2.0 - 1.0);
    }
    return sum * 1.6;
}
