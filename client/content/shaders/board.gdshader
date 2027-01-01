// The gaming mat (spec 2026-10-19-tabletop-look-design.md → Boards): the board's print, laid by board_print.gdshaderinc.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://content/shaders/board_print.gdshaderinc"

uniform sampler2D print : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D print_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float tile_inches = 12.0;
uniform float normal_depth = 1.0;

varying vec2 inches;

void vertex() {
	inches = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

void fragment() {
	vec2 a_uv, b_uv;
	board_uvs(inches, tile_inches, a_uv, b_uv);
	vec4 a = texture(print, a_uv);
	vec4 b = texture(print, b_uv);
	vec2 w = board_weights(inches, a.a, b.a);
	float height = a.a * w.x + b.a * w.y;

	vec3 na = texture(print_normal, a_uv).xyz * 2.0 - 1.0;
	vec3 nb = texture(print_normal, b_uv).xyz * 2.0 - 1.0;
	nb.xy = -nb.xy;
	vec3 n = normalize(vec3((na.xy * w.x + nb.xy * w.y) * normal_depth, na.z * w.x + nb.z * w.y));

	ALBEDO = (a.rgb * w.x + b.rgb * w.y) * board_drift(inches);
	NORMAL_MAP = n * 0.5 + 0.5;
	ROUGHNESS = mix(0.8, 0.95, height);
	SPECULAR = 0.35;
}
