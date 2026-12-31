// Mist over the sea and haze in the distance, for everything that stands in it. Needs noise.gdshaderinc, clouds.gdshaderinc and
// the uniforms ridge, water_level, sun_direction and sun_color.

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

// Colour, and share of what lies behind that it hides
vec4 air(vec3 eye, vec3 point) {
    vec4 m = mist(eye, point);
    float haze = 1.0 - exp(-distance(eye, point) * haze_density);
    float total = 1.0 - (1.0 - m.a) * (1.0 - haze);
    // Haze and mist glow in the direction of the sun.
    vec3 sight = point - eye;
    float toward = pow(max(dot(normalize(sight), sun_direction), 0.0), 5.0);
    if (toward > 0.01) {
        float lit = sunny_way(eye, normalize(sight), min(length(sight), 1200.0));
        toward *= 1.5 * lit * lit;
    }
    m.rgb *= 0.86;
    m.rgb += sun_color * 0.25 * toward;
    vec3 far = haze_color + sun_color * 0.22 * toward;
    return vec4((m.rgb * m.a * (1.0 - haze) + far * haze) / max(total, 1e-4), total);
}
