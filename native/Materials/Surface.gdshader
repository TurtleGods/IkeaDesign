shader_type spatial;
uniform sampler2D color_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D roughness_map : filter_linear_mipmap_anisotropic, repeat_enable;
uniform vec4 sample_region = vec4(0.0, 0.0, 1.0, 1.0);
uniform bool mirror_repeat = false;
uniform float normal_depth = 0.3;
uniform float roughness_scale = 1.0;
void fragment() {
    vec2 uv = UV;
    vec2 direction = vec2(1.0);
    if (mirror_repeat) {
        // Sample only the porcelain interior. Mirror repetition joins the same
        // edge to itself; grout, bevels and their baked shadows are never sampled.
        vec2 phase = mod(uv, vec2(2.0));
        direction = mix(vec2(1.0), vec2(-1.0), step(vec2(1.0), phase));
        uv = sample_region.xy + (vec2(1.0) - abs(phase - vec2(1.0))) * sample_region.zw;
    }
    ALBEDO = texture(color_map, uv).rgb;
    ROUGHNESS = clamp(texture(roughness_map, uv).r * roughness_scale, 0.08, 1.0);
    vec3 n = texture(normal_map, uv).rgb;
    n.xy = (n.xy * 2.0 - 1.0) * direction * 0.5 + 0.5;
    NORMAL_MAP = n;
    NORMAL_MAP_DEPTH = normal_depth;
}
