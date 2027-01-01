// Built-in terrain's leaves and grass: drawn from both sides, with wrapped diffuse and light through from behind, which keep a canopy
// from going black on its shadowed side.
shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_schlick_ggx;

const bool TWO_SIDED = true;
#include "res://content/shaders/terrain.gdshaderinc"
