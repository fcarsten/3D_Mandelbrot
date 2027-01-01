shader_type spatial;
render_mode cull_disabled, depth_prepass_alpha;
// Wing of thin, slightly transparent solar cells. UV: metres along the wing and across it.

uniform vec3 inner : source_color = vec3(0.05, 0.33, 0.52);
uniform vec3 outer : source_color = vec3(0.07, 0.56, 0.50);
uniform vec3 wire : source_color = vec3(0.55, 0.74, 0.68);

float random(vec2 p) {
	return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
}

void fragment() {
	vec2 at = UV * vec2(24.0, 34.0);
	vec2 size = fwidth(at), edge = abs(fract(at) - 0.5);
	vec2 line = smoothstep(0.5 - 0.03 - size, vec2(0.5 - 0.03) + size * 0.5, edge);
	float wires = max(line.x, line.y) * (1.0 - 0.6 * smoothstep(0.3, 1.0, max(size.x, size.y)));
	float cell = mix(0.75, 1.2, random(floor(at)));
	ALBEDO = mix(mix(inner, outer, clamp(UV.x * 1.5, 0.0, 1.0)) * cell, wire, wires);
	ALPHA = mix(0.90, 0.72, wires);
	ROUGHNESS = mix(0.24, 0.5, wires);
	SPECULAR = 0.4;
	BACKLIGHT = ALBEDO * 0.5; // sunlight shines through
}
