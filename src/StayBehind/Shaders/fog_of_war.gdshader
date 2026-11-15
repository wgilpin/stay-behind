shader_type spatial;
render_mode blend_mix, unshaded, cull_back, depth_draw_never;

uniform sampler2D fog_texture : filter_linear, repeat_disable;
uniform vec2 map_min = vec2(-30.0, -30.0);
uniform vec2 map_size = vec2(60.0, 60.0);
uniform vec4 shroud_color : source_color = vec4(0.025, 0.038, 0.055, 1.0);
uniform float unexplored_darkness : hint_range(0.0, 1.0) = 0.80;
uniform float explored_darkness : hint_range(0.0, 1.0) = 0.44;
instance uniform float occlusion_opacity : hint_range(0.0, 1.0) = 1.0;

varying vec2 v_world_xz;

void vertex() {
	v_world_xz = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

void fragment() {
	vec2 uv = clamp((v_world_xz - map_min) / max(map_size, vec2(0.001)), vec2(0.0), vec2(1.0));
	vec2 fog_sample = texture(fog_texture, uv).rg;
	float live_visible = clamp(fog_sample.r, 0.0, 1.0);
	float explored = clamp(fog_sample.g, 0.0, 1.0);

	float unseen_darkness = mix(unexplored_darkness, explored_darkness, explored);
	float darkness = mix(unseen_darkness, 0.0, live_visible);

	ALBEDO = shroud_color.rgb;
	ALPHA = clamp(darkness * shroud_color.a * occlusion_opacity, 0.0, 1.0);
}
