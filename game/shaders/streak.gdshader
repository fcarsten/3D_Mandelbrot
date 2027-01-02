shader_type spatial;
render_mode unshaded, skip_vertex_transform, cull_disabled, shadows_disabled, depth_draw_never;

// A streak of wind or rain: a line along the y axis of its instance that always turns its broad side to the viewer. COLOR.a = strength.

uniform vec3 haze_color : source_color;
uniform float least_width = 0.0017; // as a share of the distance, so that streaks are visible from afar

void vertex() {
    vec3 middle = (VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0)).xyz;
    vec3 along = (VIEW_MATRIX * vec4(MODEL_MATRIX[1].xyz, 0.0)).xyz;
    vec3 at = middle + along * VERTEX.y;
    vec3 side = normalize(cross(along, at) + vec3(1e-5, 0.0, 0.0));
    float width = max(length(MODEL_MATRIX[0].xyz), length(at) * least_width);
    VERTEX = at + side * VERTEX.x * 2.0 * width;
    COLOR.a *= mix(0.35, 1.0, smoothstep(2.0, 25.0, length(at)));
}

void fragment() {
    ALBEDO = mix(haze_color, vec3(1.0), 0.6) * 1.35 * COLOR.rgb;
    ALPHA = COLOR.a * smoothstep(0.0, 0.4, UV.y) * smoothstep(1.0, 0.6, UV.y) * (1.0 - abs(UV.x * 2.0 - 1.0));
}
