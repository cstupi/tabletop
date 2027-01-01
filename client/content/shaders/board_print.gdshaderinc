// A board's print as the mat lies in the world (spec 2026-10-19-tabletop-look-design.md → Boards). One print, sampled twice — at its
// repeat, and turned half a circle and shifted half a repeat, which keeps a print's grid of slabs or ripples aligned — and blended by a
// slow value noise through the print's own height, so the repeat does not show; a gentle brightness and warmth drift on top. World x and
// z are inches. board.gdshader draws the mat with it, terrain.gdshaderinc the ground of the pieces standing on the mat.

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

float value_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

// Where the two samples are taken, and by their heights how much of each shows.
void board_uvs(vec2 inches, float tile_inches, out vec2 a_uv, out vec2 b_uv) {
	a_uv = inches / tile_inches;
	b_uv = vec2(0.5, 0.75) - a_uv;
}

vec2 board_weights(vec2 inches, float a_height, float b_height) {
	float m = value_noise(inches / 17.0) * 0.65 + value_noise(inches / 6.5 + 11.0) * 0.35;
	float ha = a_height + (1.0 - m) * 1.2, hb = b_height + m * 1.2;
	float top = max(ha, hb) - 0.18;
	vec2 w = max(vec2(ha, hb) - top, 0.0);
	return w / (w.x + w.y);
}

vec3 board_drift(vec2 inches) {
	float warmth = value_noise(inches / 47.0 + 23.0) - 0.5;
	return mix(0.9, 1.08, value_noise(inches / 31.0 + 5.0)) * vec3(1.0 + warmth * 0.08, 1.0, 1.0 - warmth * 0.08);
}
