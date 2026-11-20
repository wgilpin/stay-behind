shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

// Layer A: Primary woodland grass / mossy turf
uniform sampler2D grass_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_roughness : hint_roughness_r, filter_linear_mipmap_anisotropic, repeat_enable;

// Layer B: Secondary damp forest soil / leaf litter (also used for muddy road verges)
uniform sampler2D soil_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D soil_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D soil_roughness : hint_roughness_r, filter_linear_mipmap_anisotropic, repeat_enable;

// Layer C: Weathered asphalt / worn rural tarmac (splatted directly onto terrain)
uniform sampler2D asphalt_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D asphalt_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D asphalt_roughness : hint_roughness_r, filter_linear_mipmap_anisotropic, repeat_enable;

// Pre-baked static 2048x2048 RGBA8 splatmap (R=soil, G=tarmac, B=verge/rut-crown, A=macro variation)
uniform bool use_splatmap = false;
uniform sampler2D splatmap_tex : filter_linear, repeat_disable;
uniform vec2 splat_bounds_min = vec2(-80.0, -80.0);
uniform vec2 splat_bounds_inv_size = vec2(0.00625, 0.00625);

// Fallback noise masks for standalone scenes without a pre-baked splatmap
uniform sampler2D macro_mask_noise : filter_linear_mipmap, repeat_enable;
uniform sampler2D medium_mask_noise : filter_linear_mipmap, repeat_enable;
uniform sampler2D variation_noise : filter_linear_mipmap, repeat_enable;

// Planar world-XZ tiling & rotated anti-tiling scales
uniform float detail_uv_scale = 0.45;
uniform float rotated_uv_scale = 0.27;
uniform float macro_patch_size = 18.0;
uniform float medium_patch_size = 4.0;
uniform float variation_patch_size = 25.0;
uniform float soil_blend_low = 0.40;
uniform float soil_blend_high = 0.64;

// Material response tuning
uniform float albedo_variation_strength = 0.15;
uniform float grass_roughness_target = 0.85;
uniform float soil_roughness_min = 0.35;
uniform float soil_roughness_max = 0.45;
uniform float normal_depth = 1.08;
uniform float asphalt_normal_depth = 1.65;

varying vec3 v_world_pos;

// 37-degree rotation matrix for planar anti-tiling sample
const float ROT_COS = 0.79863551;
const float ROT_SIN = 0.60181502;

vec2 rotate_uv(vec2 p) {
	return vec2(
		p.x * ROT_COS - p.y * ROT_SIN,
		p.x * ROT_SIN + p.y * ROT_COS
	);
}

vec3 sample_antitile_normal(sampler2D tex, vec2 uv_a, vec2 uv_b, float blend_w) {
	vec3 n_a = texture(tex, uv_a).rgb * 2.0 - 1.0;
	vec3 n_b = texture(tex, uv_b).rgb * 2.0 - 1.0;
	vec2 b_xy = vec2(
		n_b.x * ROT_COS + n_b.y * ROT_SIN,
		-n_b.x * ROT_SIN + n_b.y * ROT_COS
	);
	return mix(n_a, vec3(b_xy, n_b.z), blend_w);
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 world_xz = v_world_pos.xz;
	vec2 uv = world_xz * detail_uv_scale;
	vec2 uv_rot = rotate_uv(world_xz) * rotated_uv_scale + vec2(17.3, 9.7);

	float soil_weight = 0.0;
	float tarmac_weight = 0.0;
	float verge_weight = 0.0;
	float rut_mask = 0.0;
	float crown_mask = 0.0;
	float macro_var = 0.5;

	if (use_splatmap) {
		vec2 splat_uv = clamp((world_xz - splat_bounds_min) * splat_bounds_inv_size, vec2(0.0), vec2(1.0));
		vec4 splat = texture(splatmap_tex, splat_uv);
		soil_weight = splat.r;
		tarmac_weight = splat.g;
		macro_var = splat.a;

		if (tarmac_weight < 0.5) {
			verge_weight = splat.b;
		} else {
			verge_weight = 1.0 - tarmac_weight;
			float core_fade = smoothstep(0.5, 0.85, tarmac_weight);
			rut_mask = max(0.0, (splat.b - 0.5) * 2.0) * core_fade;
			crown_mask = max(0.0, (0.5 - splat.b) * 2.0) * core_fade;
		}
	} else {
		float mask_macro = texture(macro_mask_noise, world_xz / macro_patch_size).r;
		float mask_medium = texture(medium_mask_noise, world_xz / medium_patch_size).r;
		float combined = clamp(mask_macro * 0.70 + mask_medium * 0.30, 0.0, 1.0);
		soil_weight = smoothstep(soil_blend_low, soil_blend_high, combined);
		macro_var = texture(variation_noise, world_xz / variation_patch_size).r;
	}

	float rot_mix = mix(0.22, 0.54, smoothstep(0.15, 0.85, macro_var));
	float brightness_mult = 1.0 + (macro_var * 2.0 - 1.0) * albedo_variation_strength;
	// Cool nocturnal tonal variation (avoids warm brown-mud shift under silver-blue moonlight)
	vec3 warmth_tint = mix(vec3(0.88, 0.98, 1.06), vec3(0.96, 1.02, 0.96), macro_var);

	vec3 final_albedo = vec3(0.11, 0.19, 0.14);
	float final_rough = grass_roughness_target;
	float final_spec = 0.35;
	vec3 final_nrm_ts = vec3(0.0, 0.0, 1.0);
	vec3 moss_crown_col = vec3(0.10, 0.18, 0.13);

	bool need_grass = (tarmac_weight < 0.995 && soil_weight < 0.995 && verge_weight < 0.995) || (crown_mask > 0.05);
	bool need_soil = (tarmac_weight < 0.995) && ((soil_weight > 0.005) || (verge_weight > 0.005));

	if (need_grass) {
		vec3 grass_raw = mix(texture(grass_albedo, uv).rgb, texture(grass_albedo, uv_rot).rgb, rot_mix);
		// Grade warm dead-leaf brown scan toward lush dark UK nocturnal pasture green / cool emerald-slate
		vec3 grass_col = grass_raw * vec3(0.70, 1.06, 1.12);
		float grass_r_raw = texture(grass_roughness, uv).r;
		vec3 grass_nrm = sample_antitile_normal(grass_normal, uv, uv_rot, rot_mix);
		moss_crown_col = grass_col * vec3(0.76, 0.92, 0.84) * brightness_mult;

		if (tarmac_weight < 0.995 && soil_weight < 0.995 && verge_weight < 0.995) {
			final_albedo = grass_col * brightness_mult * warmth_tint;
			final_rough = clamp(grass_roughness_target + (grass_r_raw - 0.5) * 0.16, 0.72, 0.95);
			final_spec = 0.35;
			final_nrm_ts = grass_nrm;
		}
	}

	if (need_soil) {
		vec3 soil_raw = mix(texture(soil_albedo, uv).rgb, texture(soil_albedo, uv_rot).rgb, rot_mix);
		// Shift warm orange-tan forest floor toward cool dark peat/umber
		vec3 soil_col = soil_raw * vec3(0.60, 0.67, 0.74);
		float soil_r_raw = texture(soil_roughness, uv).r;
		vec3 soil_nrm = sample_antitile_normal(soil_normal, uv, uv_rot, rot_mix);
		float soil_r = mix(soil_roughness_min, soil_roughness_max, soil_r_raw);

		if (soil_weight > 0.005) {
			vec3 lit_soil = soil_col * brightness_mult * warmth_tint;
			final_albedo = need_grass ? mix(final_albedo, lit_soil, soil_weight) : lit_soil;
			final_rough = need_grass ? mix(final_rough, soil_r, soil_weight) : soil_r;
			final_spec = need_grass ? mix(final_spec, 0.58, soil_weight) : 0.58;
			final_nrm_ts = need_grass ? mix(final_nrm_ts, soil_nrm, soil_weight) : soil_nrm;
		}

		if (verge_weight > 0.005) {
			vec3 mud_shoulder_col = soil_col * vec3(0.80, 0.84, 0.88) * brightness_mult;
			final_albedo = mix(final_albedo, mud_shoulder_col, verge_weight);
			final_rough = mix(final_rough, soil_r, verge_weight);
			final_spec = mix(final_spec, 0.52, verge_weight);
			final_nrm_ts = mix(final_nrm_ts, soil_nrm, verge_weight);
		}
	}

	// Gritty UK rural tarmac strictly gated to coherent road strips (~85% of screen skips all 3 reads)
	if (tarmac_weight > 0.005) {
		vec2 uv_asph_grit = world_xz * (detail_uv_scale * 1.45);
		vec3 asph_raw = texture(asphalt_albedo, uv_asph_grit).rgb;
		float asph_r_raw = texture(asphalt_roughness, uv_asph_grit).r;
		vec3 asph_nrm = texture(asphalt_normal, uv_asph_grit).rgb * 2.0 - 1.0;

		// High-frequency stone/aggregate albedo contrast (boosted in twin wheel tracks)
		float asph_luma = dot(asph_raw, vec3(0.299, 0.587, 0.114));
		float aggregate_boost = mix(0.32, 0.72, rut_mask);
		vec3 asph_gritty = clamp(asph_raw + (asph_luma - 0.32) * aggregate_boost, vec3(0.08), vec3(0.82));

		// Distinct cool slate-grey stone lane with slightly brighter moonlit stone contrast in wheel tracks
		vec3 asph_col = mix(asph_gritty, vec3(0.28, 0.31, 0.36), 0.30) * vec3(0.94, 0.99, 1.08);
		asph_col *= (0.88 + macro_var * 0.24);
		asph_col *= mix(1.0, 1.12, rut_mask * 0.70);

		// Patchy damp-weather roughness (0.28 - 0.45) in damp bands + gritty dry patches
		float damp_patch = smoothstep(0.32, 0.72, macro_var * 0.7 + (1.0 - asph_r_raw) * 0.3);
		float damp_rough = mix(0.45, 0.28, damp_patch);
		float dry_rough = clamp(0.76 + (asph_r_raw - 0.5) * 0.22, 0.56, 0.90);
		float asph_r = mix(dry_rough, damp_rough, clamp(rut_mask * 0.85 + damp_patch * 0.45, 0.0, 1.0));
		float asph_spec = mix(0.48, 0.68, clamp(rut_mask * 0.7 + damp_patch * 0.4, 0.0, 1.0));

		// Subtle mossy/grassy centre strip along the crown between wheel tracks (roughness ~0.85)
		float moss_strip = crown_mask * smoothstep(0.22, 0.78, macro_var * 0.75 + asph_r_raw * 0.35) * 0.58;
		asph_col = mix(asph_col, moss_crown_col, moss_strip);
		asph_r = mix(asph_r, 0.85, moss_strip);
		asph_spec = mix(asph_spec, 0.36, moss_strip);

		final_albedo = mix(final_albedo, asph_col, tarmac_weight);
		final_rough = mix(final_rough, asph_r, tarmac_weight);
		final_spec = mix(final_spec, asph_spec, tarmac_weight);
		final_nrm_ts = mix(final_nrm_ts, asph_nrm, tarmac_weight);
	}

	ALBEDO = final_albedo;
	ROUGHNESS = final_rough;
	SPECULAR = final_spec;
	NORMAL_MAP = normalize(final_nrm_ts) * 0.5 + 0.5;
	NORMAL_MAP_DEPTH = mix(normal_depth, asphalt_normal_depth, tarmac_weight);
}
