// Shadows of clouds on the land: noise octaves tied to the plane, like those in noise.gdshaderinc but larger. They fade
// in and out with their size, see Terrain.SetNoise.

const int CLOUD_OCTAVES = 5;
uniform vec2 cloud_base[CLOUD_OCTAVES];
uniform float cloud_size[CLOUD_OCTAVES];
uniform float cloud_weight[CLOUD_OCTAVES];
uniform float cloud_shadow = 0.0; // 0 to 1

float cloud_hash(vec2 p) {
    p = mod(p, 1024.0);
    vec3 q = fract(vec3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

float cloud_noise(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(cloud_hash(i), cloud_hash(i + vec2(1, 0)), f.x),
        mix(cloud_hash(i + vec2(0, 1)), cloud_hash(i + vec2(1, 1)), f.x), f.y);
}

// 1 in the sun, less in the shadow
float sunlit(vec2 p) {
    if (cloud_shadow <= 0.0) return 1.0;
    float sum = 0.0;
    for (int i = 0; i < CLOUD_OCTAVES; i++) {
        if (cloud_weight[i] > 0.001) sum += cloud_weight[i] * (cloud_noise(p / cloud_size[i] + cloud_base[i] + TIME * vec2(0.02, 0.008)) * 2.0 - 1.0);
    }
    return 1.0 - 0.6 * cloud_shadow * smoothstep(0.05, 0.35, sum);
}
