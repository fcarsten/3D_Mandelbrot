shader_type spatial;
// Light varnished wood. UV is in metres: x around, y along the part.

uniform vec3 color : source_color = vec3(0.72, 0.52, 0.31);

void fragment() {
	float wave = UV.x * 260.0 + 1.3 * sin(UV.y * 31.0) + 0.7 * sin(UV.y * 83.0 + UV.x * 40.0);
	float soft = 1.0 - smoothstep(0.5, 2.5, fwidth(wave)); // no flicker from afar
	float grain = 0.5 + 0.5 * sin(wave) * soft;
	ALBEDO = color * mix(0.74, 1.08, grain);
	ROUGHNESS = mix(0.50, 0.38, grain);
	CLEARCOAT = 0.25;
	CLEARCOAT_ROUGHNESS = 0.25;
}
