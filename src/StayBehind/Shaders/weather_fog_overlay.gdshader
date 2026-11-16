shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_test_disabled, depth_draw_never;

uniform sampler2D depth_texture : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec4 fog_color : source_color = vec4(0.73, 0.77, 0.79, 1.0);
uniform float max_fog_alpha : hint_range(0.0, 1.0) = 0.0;

uniform int player_count = 0;
uniform vec3 player_positions[4];
uniform float clear_inner_radius = 2.2;
uniform float clear_outer_radius = 5.8;
uniform float cleared_min_alpha : hint_range(0.0, 1.0) = 0.22;

void vertex() {
	POSITION = vec4(VERTEX.xy, 0.5, 1.0);
}

void fragment() {
	if (max_fog_alpha <= 0.001) {
		discard;
	}

	float depth = texture(depth_texture, SCREEN_UV).r;
	float clearing_factor = 1.0;
	float effective_alpha = max_fog_alpha;

	if (depth <= 0.00001) {
		effective_alpha *= 0.55;
	} else {
		vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, depth);
		vec4 view_pos = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
		view_pos.xyz /= view_pos.w;
		vec3 world_pos = (INV_VIEW_MATRIX * vec4(view_pos.xyz, 1.0)).xyz;
		vec3 cam_dir = normalize(-INV_VIEW_MATRIX[2].xyz);

		float mist_wave = 0.86 + 0.14 * sin(world_pos.x * 0.22 + TIME * 0.18) * cos(world_pos.z * 0.20 - TIME * 0.13);
		float height_fade = clamp(1.0 - max(world_pos.y - 1.8, 0.0) * 0.10, 0.55, 1.0);
		effective_alpha *= mist_wave * height_fade;

		float inner_r = max(clear_inner_radius, 0.05);
		float outer_r = max(clear_outer_radius, inner_r + 0.1);

		for (int i = 0; i < 4; i++) {
			if (i >= player_count) {
				break;
			}
			vec3 soldier_focus = player_positions[i] + vec3(0.0, 0.85, 0.0);
			vec3 rel = world_pos - soldier_focus;
			float along = dot(rel, cam_dir);
			float ray_dist = length(rel - cam_dir * along);
			float cone_clear = 1.0 - smoothstep(inner_r, outer_r, ray_dist);
			float depth_mask = 1.0 - smoothstep(inner_r * 0.65, outer_r * 1.1, along);
			float sphere_clear = 1.0 - smoothstep(inner_r, outer_r, length(rel));
			float clear_amount = max(cone_clear * depth_mask, sphere_clear);
			float local_clear = mix(1.0, cleared_min_alpha, clear_amount);
			clearing_factor = min(clearing_factor, local_clear);
		}
	}

	ALBEDO = fog_color.rgb;
	ALPHA = clamp(effective_alpha * clearing_factor, 0.0, 1.0);
}
