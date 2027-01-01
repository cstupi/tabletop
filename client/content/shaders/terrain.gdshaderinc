// A built-in terrain surface on its board (spec 2026-10-19-tabletop-look-design.md → Terrain): the vertex paint drawn toward the board's
// tone for what the surface is (soil, grass, leaves, rock), flat ground taking the board's own print, what lies on the board (snow, sand,
// ash) on the faces that look up, and the family's grain in world-space triplanar over all. Strengths of 0 leave the paint as it is.

#include "res://content/shaders/board_print.gdshaderinc"

uniform sampler2D grain : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grain_normal : hint_roughness_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float grain_scale = 1.0;
uniform float grain_depth = 1.0;
uniform float lift = 1.0;
uniform float matte = 0.9;
uniform vec3 through = vec3(0.0);

uniform float paint_mean = 0.2;
uniform vec3 tone : source_color = vec3(0.5);
uniform float tone_strength = 0.0;
uniform sampler2D board : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float board_strength = 0.0;
uniform vec3 cover : source_color = vec3(1.0);
uniform float cover_strength = 0.0;

varying vec3 inches;
varying vec3 facing;
varying vec3 weights;

void vertex() {
	facing = normalize(MODEL_NORMAL_MATRIX * NORMAL);
	inches = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	weights = pow(abs(facing), vec3(4.0));
	weights /= dot(weights, vec3(1.0));
	vec3 n = abs(facing);
	mat3 back = inverse(MODEL_NORMAL_MATRIX);
	TANGENT = back * normalize(vec3(n.y + n.z, 0.0, -n.x));
	BINORMAL = back * normalize(vec3(0.0, n.x + n.z, -n.y));
}

vec4 triplanar(sampler2D s) {
	vec3 p = inches * grain_scale * vec3(1.0, -1.0, 1.0);
	return texture(s, p.xy) * weights.z + texture(s, p.xz) * weights.y + texture(s, p.zy * vec2(-1.0, 1.0)) * weights.x;
}

vec3 on_board(vec3 paint) {
	// Leaves and blades are seen from both sides.
	float up = TWO_SIDED ? abs(facing.y) : facing.y;
	float shade = clamp(dot(paint, vec3(0.2126, 0.7152, 0.0722)) / paint_mean, 0.3, 1.7);
	vec3 toned = tone * shade;
	if (board_strength > 0.0) {
		vec2 a_uv, b_uv;
		board_uvs(inches.xz, 12.0, a_uv, b_uv);
		vec4 a = texture(board, a_uv), b = texture(board, b_uv);
		vec2 w = board_weights(inches.xz, a.a, b.a);
		vec3 print = (a.rgb * w.x + b.rgb * w.y) * board_drift(inches.xz);
		// Dug and shadowed earth, and a slope, stay soil.
		float lies = smoothstep(0.6, 0.92, up) * smoothstep(0.45, 0.8, shade);
		toned = mix(toned, print * mix(1.0, shade, 0.5), lies * board_strength);
	}
	paint = mix(paint, toned, tone_strength);
	float drift = value_noise(inches.xz * 2.3) * 0.6 + value_noise(inches.xz * 7.0 + 3.0) * 0.4;
	// On leaves, which lie at every angle, it settles only on the flattest.
	float flat_enough = TWO_SIDED ? smoothstep(0.65, 1.0, up + (drift - 0.5) * 0.5) : smoothstep(0.45, 0.85, up + (drift - 0.5) * 0.5);
	return mix(paint, cover, cover_strength * flat_enough);
}

void fragment() {
	ALBEDO = on_board(COLOR.rgb) * triplanar(grain).rgb * lift;
	NORMAL_MAP = triplanar(grain_normal).rgb;
	NORMAL_MAP_DEPTH = grain_depth;
	ROUGHNESS = matte;
	BACKLIGHT = through;
}
