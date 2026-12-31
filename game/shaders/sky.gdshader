shader_type sky;

// Sky with haze towards the horizon, a glow around the sun, and drifting clouds lit from the side of the sun.

uniform vec3 top_color : source_color;
uniform vec3 horizon_color : source_color;
uniform vec3 sun_color : source_color;
uniform float clouds = 0.5;    // share of the sky
uniform float brightness = 1.0;

float hash(vec2 p) {
    vec3 q = fract(vec3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

float noise(vec2 p) {
    vec2 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

float cover(vec2 p, int octaves) {
    float sum = 0.0, w = 0.5;
    p += TIME * vec2(0.006, 0.002);
    for (int i = 0; i < octaves; i++) {
        sum += w * noise(p);
        p = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * p * 2.03 + 17.0 + TIME * 0.004;
        w *= 0.5;
    }
    return smoothstep(1.0 - clouds, 1.35 - clouds, sum / (1.0 - 2.0 * w) + 0.18 * (1.0 - clouds));
}

void sky() {
    vec3 sun = LIGHT0_ENABLED ? LIGHT0_DIRECTION : vec3(0.0, 1.0, 0.0);
    float up = max(EYEDIR.y, 0.0), toward = max(dot(EYEDIR, sun), 0.0);
    vec3 color = mix(horizon_color, top_color, 1.0 - exp(-4.5 * up));
    color += sun_color * (0.22 * pow(toward, 6.0) + 0.5 * pow(toward, 90.0)) * (1.0 - 0.5 * up);
    if (clouds > 0.0 && EYEDIR.y > 0.015) {
        vec2 p = EYEDIR.xz / (EYEDIR.y + 0.12) * 1.3;
        int octaves = AT_CUBEMAP_PASS ? 3 : 6;
        float density = cover(p, octaves);
        if (density > 0.0) {
            // Thicker towards the sun means less light.
            float shade = cover(p + sun.xz * 0.16, octaves - 1) * 0.65 + cover(p + sun.xz * 0.4, 3) * 0.35;
            vec3 lit = mix(sun_color * 1.25, mix(horizon_color, top_color, 0.45) * 0.72, clamp(shade * 0.75 + density * 0.2, 0.0, 1.0));
            lit += sun_color * pow(toward, 12.0) * (1.0 - density) * 1.2; // bright rims in front of the sun
            color = mix(color, lit, density * 0.95 * smoothstep(0.015, 0.16, EYEDIR.y));
        }
    }
    if (!AT_CUBEMAP_PASS) color += sun_color * smoothstep(0.99985, 0.99993, dot(EYEDIR, sun)) * 12.0;
    COLOR = color * brightness;
}
