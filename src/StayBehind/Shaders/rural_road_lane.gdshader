shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_back, diffuse_burley, specular_schlick_ggx;

// Layer A: Weathered asphalt / worn tarmac (Poly Haven 2K PBR)
uniform sampler2D asphalt_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D asphalt_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D asphalt_roughness : hint_roughness_r, filter_linear_mipmap_anisotropic, repeat_enable;

// Layer B: Damp mud / forest soil shoulders (Poly Haven 2K PBR)
uniform sampler2D mud_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D mud_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D mud_roughness : hint_roughness_r, filter_linear_mipmap_anisotropic, repeat_enable;

// Seamless multi-scale noise masks for jagged shoulders and macro wear
uniform sampler2D verge_noise_macro : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D verge_noise_detail : filter_linear_mipmap_anisotropic, repeat_enable;

// World-space texture tiling
uniform float asphalt_uv_scale = 0.42;
uniform float asphalt_macro_uv_scale = 0.14;
uniform float mud_uv_scale = 0.48;

// Normalized half-width of tarmac in UV.x space (0.0 = centre, 0.5 = outer skirt)
uniform float tarmac_edge_uv = 0.39;
uniform float verge_noise_macro_scale = 3.0;
uniform float verge_noise_detail_scale = 0.6;
uniform float endpoint_fade_meters = 1.8;

// Weathering and surface response
uniform float rut_roughness = 0.45;
uniform float tarmac_base_roughness = 0.78;
uniform float crown_grit_roughness_boost = 0.12;
uniform float mud_roughness_min = 0.38;
uniform float mud_roughness_max = 0.52;
uniform float normal_depth = 1.1;

varying vec3 v_world_pos;

const float ROT_COS = 0.79863551;
const float ROT_SIN = 0.60181502;

vec2 rotate_uv(vec2 uv) {
	return vec2(
		uv.x * ROT_COS - uv.y * ROT_SIN,
		uv.x * ROT_SIN + uv.y * ROT_COS
	);
}

vec3 sample_dual_normal(sampler2D tex, vec2 uv_det, vec2 uv_mac, float mac_mix) {
	vec3 n_det = texture(tex, uv_det).rgb * 2.0 - 1.0;
	vec3 n_mac = texture(tex, uv_mac).rgb * 2.0 - 1.0;
	vec2 mac_xy = vec2(
		n_mac.x * ROT_COS + n_mac.y * ROT_SIN,
		-n_mac.x * ROT_SIN + n_mac.y * ROT_COS
	);
	return normalize(mix(n_det, vec3(mac_xy, n_mac.z), mac_mix));
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 world_xz = v_world_pos.xz;
	vec2 uv_asph_det = world_xz * asphalt_uv_scale;
	vec2 uv_asph_mac = rotate_uv(world_xz) * asphalt_macro_uv_scale + vec2(11.7, 23.3);
	vec2 uv_mud = world_xz * mud_uv_scale;

	// Sample weathered asphalt with dual-scale anti-tiling
	vec3 asph_raw = mix(
		texture(asphalt_albedo, uv_asph_det).rgb,
		texture(asphalt_albedo, uv_asph_mac).rgb,
		0.36
	);
	float asph_r_raw = mix(
		texture(asphalt_roughness, uv_asph_det).r,
		texture(asphalt_roughness, uv_asph_mac).r,
		0.36
	);
	vec3 asph_nrm = sample_dual_normal(asphalt_normal, uv_asph_det, uv_asph_mac, 0.36);

	// Sample damp mud/soil shoulder PBR set
	vec3 mud_col = texture(mud_albedo, uv_mud).rgb * vec3(0.88, 0.86, 0.82);
	float mud_r_raw = texture(mud_roughness, uv_mud).r;
	vec3 mud_nrm = texture(mud_normal, uv_mud).rgb * 2.0 - 1.0;

	// Multi-octave world-space verge & wear noise (~3.0m macro + ~0.6m detail)
	float n_mac = texture(verge_noise_macro, world_xz / verge_noise_macro_scale).r;
	float n_det = texture(verge_noise_detail, world_xz / verge_noise_detail_scale).r;
	float n_verge = (n_mac * 0.68 + n_det * 0.32) - 0.5;
	float n_lane_var = texture(verge_noise_macro, world_xz / 14.0).r;

	// Lift and cool/weather asphalt into dark slate-grey stone aggregate under moonlight
	vec3 weathered_slate = vec3(0.30, 0.33, 0.37);
	vec3 tarmac_col = mix(asph_raw, weathered_slate, 0.26) * vec3(1.18, 1.22, 1.28);
	tarmac_col *= (0.88 + n_lane_var * 0.24);

	// Twin tyre-track wear bands around UV.x = 0.34 and 0.66 + grittier centre crown at 0.50
	float rut_left = exp(-pow((UV.x - 0.34) / 0.065, 2.0));
	float rut_right = exp(-pow((UV.x - 0.66) / 0.065, 2.0));
	float rut_mask = clamp(rut_left + rut_right, 0.0, 1.0);
	float crown_mask = exp(-pow((UV.x - 0.50) / 0.085, 2.0));

	tarmac_col *= mix(1.0, 0.86, rut_mask);
	tarmac_col *= mix(1.0, 1.06, crown_mask);

	float tarmac_r = clamp(tarmac_base_roughness + (asph_r_raw - 0.5) * 0.20, 0.58, 0.92);
	tarmac_r = mix(tarmac_r, rut_roughness, rut_mask * 0.72);
	tarmac_r = clamp(tarmac_r + crown_mask * crown_grit_roughness_boost, 0.35, 0.95);

	// Jagged lateral shoulder transition: cracked tarmac -> damp mud -> alpha 0.0
	float dist_from_center = abs(UV.x - 0.5);
	float d_lat = dist_from_center + n_verge * 0.095;
	float mud_lat = smoothstep(tarmac_edge_uv - 0.045, tarmac_edge_uv + 0.025, d_lat);
	float alpha_lat = 1.0 - smoothstep(tarmac_edge_uv + 0.015, 0.485, d_lat);

	// Open endpoint feathering over ~1.8m using UV2.x (metres from nearest open end)
	float end_dist = UV2.x + n_verge * 0.55;
	float mud_end = 1.0 - smoothstep(endpoint_fade_meters * 0.36, endpoint_fade_meters, end_dist);
	float alpha_end = smoothstep(0.12, endpoint_fade_meters * 0.64, end_dist);

	float mud_weight = clamp(max(mud_lat, mud_end), 0.0, 1.0);
	float final_alpha = clamp(alpha_lat * alpha_end, 0.0, 1.0);

	float mud_r = mix(mud_roughness_min, mud_roughness_max, mud_r_raw);
	vec3 final_nrm = normalize(mix(asph_nrm, mud_nrm, mud_weight));

	ALBEDO = mix(tarmac_col, mud_col, mud_weight);
	ROUGHNESS = mix(tarmac_r, mud_r, mud_weight);
	SPECULAR = mix(mix(0.45, 0.62, rut_mask), 0.52, mud_weight);
	NORMAL_MAP = final_nrm * 0.5 + 0.5;
	NORMAL_MAP_DEPTH = normal_depth;
	ALPHA = final_alpha;
}
