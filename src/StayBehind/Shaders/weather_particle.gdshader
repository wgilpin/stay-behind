shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_draw_never;

uniform vec4 albedo_color : source_color = vec4(1.0);
uniform sampler2D albedo_texture : source_color, filter_linear, repeat_disable;
uniform bool has_albedo_texture = false;
uniform bool billboard_enabled = true;

uniform int player_count = 0;
uniform vec3 player_positions[4];
uniform float clear_inner_radius = 2.2;
uniform float clear_outer_radius = 5.8;
uniform float cleared_min_alpha : hint_range(0.0, 1.0) = 0.22;

varying vec3 v_world_pos;
varying vec3 v_cam_forward;

void vertex() {
	v_cam_forward = normalize(-INV_VIEW_MATRIX[2].xyz);
	if (billboard_enabled) {
		mat4 mat_world = mat4(
			vec4(normalize(INV_VIEW_MATRIX[0].xyz) * length(MODEL_MATRIX[0].xyz), 0.0),
			vec4(normalize(INV_VIEW_MATRIX[1].xyz) * length(MODEL_MATRIX[1].xyz), 0.0),
			vec4(normalize(INV_VIEW_MATRIX[2].xyz) * length(MODEL_MATRIX[2].xyz), 0.0),
			MODEL_MATRIX[3]
		);
		MODELVIEW_MATRIX = VIEW_MATRIX * mat_world;
		v_world_pos = (mat_world * vec4(VERTEX, 1.0)).xyz;
	} else {
		v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	}
}

void fragment() {
	vec4 tex = has_albedo_texture ? texture(albedo_texture, UV) : vec4(1.0);
	vec4 base = COLOR * albedo_color * tex;

	float clearing_factor = 1.0;
	float inner_r = max(clear_inner_radius, 0.05);
	float outer_r = max(clear_outer_radius, inner_r + 0.1);
	vec3 cam_dir = normalize(v_cam_forward);

	for (int i = 0; i < 4; i++) {
		if (i >= player_count) {
			break;
		}
		vec3 soldier_focus = player_positions[i] + vec3(0.0, 0.85, 0.0);
		vec3 rel = v_world_pos - soldier_focus;
		float along = dot(rel, cam_dir);
		float ray_dist = length(rel - cam_dir * along);
		float cone_clear = 1.0 - smoothstep(inner_r, outer_r, ray_dist);
		float depth_mask = 1.0 - smoothstep(inner_r * 0.65, outer_r * 1.1, along);
		float sphere_clear = 1.0 - smoothstep(inner_r, outer_r, length(rel));
		float clear_amount = max(cone_clear * depth_mask, sphere_clear);
		float local_clear = mix(1.0, cleared_min_alpha, clear_amount);
		clearing_factor = min(clearing_factor, local_clear);
	}

	ALBEDO = base.rgb;
	ALPHA = clamp(base.a * clearing_factor, 0.0, 1.0);
}
