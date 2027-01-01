// Built-in terrain's ground, stone and wood.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

const bool TWO_SIDED = false;
#include "res://content/shaders/terrain.gdshaderinc"
