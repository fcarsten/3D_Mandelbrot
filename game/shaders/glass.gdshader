shader_type spatial;
// Window of six-sided panes, as in the eye of an insect. UV: one unit from pane to pane. Frames come from the mesh.

uniform vec3 low : source_color = vec3(0.16, 0.42, 0.36);
uniform vec3 high : source_color = vec3(0.45, 0.46, 0.16);

const vec2 CELL = vec2(1.0, 1.7320508);

vec2 pane(vec2 p) {
	vec2 a = round(p / CELL) * CELL, b = (floor(p / CELL) + 0.5) * CELL;
	return distance(p, a) < distance(p, b) ? a : b;
}

void fragment() {
	// Each pane is tilted a little differently, so that they catch the light one after the other.
	vec2 p = pane(UV);
	vec3 tilt = fract(sin(vec3(dot(p, vec2(12.99, 78.23)), dot(p, vec2(39.35, 11.14)), dot(p, vec2(73.16, 52.24)))) * 43758.55) - 0.5;
	NORMAL = normalize(NORMAL + 0.16 * tilt);
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	ALBEDO = mix(low, high, clamp(0.5 + 0.35 * UV.y, 0.0, 1.0));
	ALPHA = mix(0.13, 0.75, rim);
	ROUGHNESS = 0.04;
	SPECULAR = 0.9;
}
