shader_type sky;
render_mode use_half_res_pass;

// Sky with haze towards the horizon, a glow around the sun, and clouds as a volume, drawn at half the resolution. They stay at the
// same height above the viewer, so that nobody flies into them.

#include "res://shaders/clouds.gdshaderinc"

uniform vec3 top_color : source_color;
uniform vec3 horizon_color : source_color;
uniform vec3 sun_color : source_color;
uniform float brightness = 1.0;
uniform int cloud_steps = 32;       // along the line of sight
uniform float cloud_height = 300.0; // of the lower side, above the viewer; as in GameHost
const float THICK = 190.0;

vec3 clear_sky(vec3 dir, vec3 sun) {
    float up = max(dir.y, 0.0), toward = max(dot(dir, sun), 0.0);
    vec3 color = mix(horizon_color, top_color, 1.0 - exp(-4.5 * up));
    return color + sun_color * 0.5 * pow(toward, 90.0) * (1.0 - 0.5 * up);
}

// Haze between the viewer and the clouds, glowing where the sun reaches it
vec3 shafts(vec3 dir, vec3 sun) {
    float toward = max(dot(dir, sun), 0.0);
    if (toward < 0.2) return vec3(0.0);
    float lit = sunny_way(vec3(0.0), dir, min(cloud_lid / max(dir.y, 0.01), 1200.0));
    return sun_color * 0.36 * pow(toward, 5.0) * lit * lit * (1.0 - 0.5 * max(dir.y, 0.0));
}

// Without the fine outline; h: 0 at the lower side, 1 at the top
float body(float cover, float h) {
    return h < 0.0 || h > 1.0 ? 0.0 : (cover - 0.95 * h * sqrt(h)) * smoothstep(0.0, 0.10, h);
}

// Billows with sharp creases between them, 0 to 1. Those that would be smaller than a pixel are left out.
float outline(vec3 p, float distance_to) {
    float sum = 0.0;
    for (int i = 0; i < CLOUD_OCTAVES; i++) {
        float w = cloud_detail[i];
        if (w < 0.001) continue;
        float seen = 1.0 - smoothstep(0.15, 0.4, distance_to * 0.003 / cloud_size[i]);
        float v = 0.35;
        if (seen > 0.0) {
            vec2 q = p.xz / cloud_size[i] + cloud_base[i] + TIME * vec2(0.012, 0.005);
            v = mix(v, 1.0 - abs(2.0 * cloud_value(vec3(q.x, p.y / cloud_size[i] - TIME * 0.01, q.y)) - 1.0) * 1.3, seen);
        }
        sum += w * v;
    }
    return sum;
}

// Colour, and in a the share of the sky behind that remains
vec4 clouds(vec3 dir, vec3 sun, vec2 pixel, int steps) {
    float from = cloud_height / dir.y, to = min((cloud_height + THICK) / dir.y, from + 1500.0);
    float stride = (to - from) / float(steps);
    float jitter = fract(52.9829189 * fract(dot(pixel, vec2(0.06711056, 0.00583715))));
    float cosine = dot(dir, sun);
    // Light is mostly thrown forward, which gives bright rims in front of the sun.
    float phase = 0.55 + 0.45 * cosine * cosine + 1.6 * pow(max(cosine, 0.0), 14.0);
    vec3 shade = mix(horizon_color, top_color, 0.35);
    vec3 color = vec3(0.0);
    float through = 1.0, t = from + jitter * stride, finer = stride * 0.2;
    int empty = 1000; // fine steps since the last cloud; many of them mean clear air, which is crossed in long steps
    for (int i = 0; i < steps * 6 && t < to && through > 0.02; i++) {
        vec3 p = dir * t;
        float h = (p.y - cloud_height) / THICK;
        float d = body(cloud_cover(p.xz), h);
        if (empty > 8) {
            if (d > 0.0) {
                t -= stride * 0.8;
                empty = 0;
            } else t += stride;
            continue;
        }
        t += finer;
        empty++;
        if (d <= 0.0) continue;
        empty = 0;
        d -= outline(p, t) * mix(0.42, 0.55, h);
        if (d <= 0.0) continue;
        d = min(d * 5.0, 1.0) * 0.06;
        float above = 0.0; // cloud between here and the sun
        for (int j = 0; j < 3; j++) {
            float way = j == 0 ? 10.0 : j == 1 ? 35.0 : 90.0;
            vec3 q = p + sun * way;
            float e = (q.y - cloud_height) / THICK, thick = body(cloud_cover(q.xz), e);
            // The nearest one with the outline, so that billows shade each other
            thick -= j == 0 && thick > 0.0 ? outline(q, t) * mix(0.42, 0.55, e) : 0.2;
            above += max(thick, 0.0) * (j == 0 ? 3.2 : j == 1 ? 1.9 : 3.0);
        }
        float light = 0.95 * exp(-1.3 * above) * phase + 0.35 * exp(-0.3 * above);
        vec3 lit = sun_color * light + shade * (0.36 + 0.30 * h);
        float stay = exp(-d * finer);
        color += through * (1.0 - stay) * lit;
        through *= stay;
    }
    return vec4(color, through);
}

void sky() {
    vec3 sun = LIGHT0_ENABLED ? LIGHT0_DIRECTION : vec3(0.0, 1.0, 0.0);
    bool any = cloud_amount > 0.0 && EYEDIR.y > 0.02;
    if (AT_HALF_RES_PASS) {
        vec4 c = any ? clouds(EYEDIR, sun, FRAGCOORD.xy, AT_CUBEMAP_PASS ? 8 : cloud_steps) : vec4(0.0, 0.0, 0.0, 1.0);
        COLOR = c.rgb * smoothstep(0.02, 0.17, EYEDIR.y) + shafts(EYEDIR, sun);
        ALPHA = c.a;
    } else {
        vec3 color = clear_sky(EYEDIR, sun);
        vec3 disc = AT_CUBEMAP_PASS ? vec3(0.0) : sun_color * smoothstep(0.99985, 0.99993, dot(EYEDIR, sun)) * 12.0;
        vec4 c = HALF_RES_COLOR;
        float open = mix(1.0, c.a, smoothstep(0.02, 0.17, EYEDIR.y)); // haze hides distant clouds
        color = color * open + c.rgb;
        disc *= open * open;
        COLOR = (color + disc) * brightness;
    }
}
