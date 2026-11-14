shader_type canvas_item;

uniform sampler2D feed_texture : source_color, hint_default_black, filter_linear;
uniform float static_intensity : hint_range(0.0, 1.0) = 0.05;
uniform float scanline_strength : hint_range(0.0, 1.0) = 0.28;
uniform float noise_strength : hint_range(0.0, 1.0) = 0.85;
uniform float range_ratio : hint_range(0.0, 1.0) = 0.0;
uniform float battery_level : hint_range(0.0, 1.0) = 1.0;
uniform float weather_degradation : hint_range(0.0, 1.0) = 0.0;
uniform vec3 recon_tint : source_color = vec3(0.76, 0.90, 0.80);

float hash12(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

void fragment() {
	vec2 uv = UV;
	float severity = clamp(
		max(static_intensity, 0.04 + 0.30 * weather_degradation + 0.25 * range_ratio * (1.0 - 0.5 * battery_level)),
		0.0,
		1.0
	);

	// Horizontal sync jitter confined strictly inside the feed frame edges.
	float edge_guard = smoothstep(0.0, 0.04, uv.x) * smoothstep(1.0, 0.96, uv.x);
	float band_noise = hash12(vec2(floor(uv.y * 56.0), floor(TIME * 14.0)));
	float tear_gate = step(1.0 - severity * 0.42, band_noise);
	float jitter_px = (band_noise - 0.5) * 6.0 * severity * (0.25 + 0.75 * tear_gate) * edge_guard;
	vec2 texel_size = 1.0 / max(vec2(textureSize(feed_texture, 0)), vec2(1.0));
	vec2 sample_uv = clamp(uv + vec2(jitter_px * texel_size.x, 0.0), vec2(0.002), vec2(0.998));

	vec3 base_rgb = texture(feed_texture, sample_uv).rgb;

	// Tactical recon monochrome/desaturated feed grading.
	float luma = dot(base_rgb, vec3(0.299, 0.587, 0.114));
	vec3 recon_rgb = mix(base_rgb, vec3(luma) * recon_tint, 0.78);

	// Rolling CRT scanlines + interference wave.
	float scan_fine = 0.5 + 0.5 * sin(uv.y * 210.0 + TIME * 6.5);
	float scan_bar = 0.5 + 0.5 * sin(uv.y * 16.0 - TIME * 2.6);
	float scan_mask = mix(1.0, 0.74 + 0.26 * scan_fine, scanline_strength * (0.45 + 0.55 * severity));
	recon_rgb *= scan_mask * mix(1.0, 0.86 + 0.14 * scan_bar, severity);

	// Animated snow/grain static + horizontal signal dropout streaks.
	float grain = hash12(floor(uv * vec2(220.0, 150.0)) + vec2(floor(TIME * 30.0) * 17.0, floor(TIME * 23.0) * 31.0));
	float streak = hash12(vec2(floor(uv.y * 90.0), floor(TIME * 19.0)));
	float static_luma = mix(grain, 1.0, tear_gate * 0.45 * streak);
	vec3 static_snow = vec3(static_luma) * mix(recon_tint, vec3(0.92, 0.96, 0.94), 0.55);

	float snow_blend = clamp(severity * noise_strength * (0.58 + 0.42 * tear_gate), 0.0, 0.92);
	vec3 final_rgb = mix(recon_rgb, static_snow, snow_blend);

	// Subtle monitor vignette.
	vec2 centered = uv * 2.0 - 1.0;
	float vignette = clamp(1.0 - dot(centered, centered) * 0.18, 0.72, 1.0);
	final_rgb *= vignette;

	COLOR = vec4(final_rgb, 1.0);
}
