shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never;

// The dome around a settlement: hardly visible in the middle, bright at its outline and where it meets the land. Rings sink along it.

instance uniform vec4 tint : source_color = vec4(1.0);
uniform sampler2D depth : hint_depth_texture, filter_nearest;
varying vec3 at;

void vertex() {
    at = VERTEX;
}

void fragment() {
    float rim = pow(1.0 - abs(dot(normalize(NORMAL), VIEW)), 2.5);
    vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, texture(depth, SCREEN_UV).r, 1.0);
    float gap = VERTEX.z - behind.z / behind.w, away = length(VERTEX);
    float foot = 1.0 - smoothstep(0.0, 0.5 + 0.012 * away, gap);
    float up = at.y * 7.0 + TIME * 0.35, line = abs(fract(up) - 0.5) * 2.0;
    float soft = max(fwidth(up) * 2.0, 0.05);
    float ring = smoothstep(1.0 - 2.0 * soft, 1.0, line) * clamp(0.3 / soft, 0.0, 1.0) * step(0.0, at.y);
    float shown = 0.07 + 0.6 * rim + 0.7 * foot + 0.4 * ring;
    ALBEDO = tint.rgb * (1.0 + 0.6 * foot);
    ALPHA = clamp(shown * tint.a, 0.0, 0.9) * smoothstep(1.0, 6.0, away);
}
