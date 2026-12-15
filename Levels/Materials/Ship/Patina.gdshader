shader_type spatial;

uniform vec4 paint : source_color = vec4(1.0);
uniform sampler2D grime : repeat_enable, filter_linear_mipmap;
uniform float metal = 0.2;
uniform float weathering = 0.5;
uniform float rough = 0.6;
uniform vec3 tiling = vec3(1.0);
varying vec3 point;
varying vec3 weights;

void vertex() {
    point = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
    vec3 n = abs(MODEL_NORMAL_MATRIX * NORMAL);
    weights = pow(n, vec3(5.0));
    weights /= max(dot(weights, vec3(1.0)), 0.001);
}

float sample_grain(vec3 p) {
    return dot(weights, vec3(texture(grime,p.zy).r,texture(grime,p.xz).r,texture(grime,p.xy).r));
}

void fragment() {
    vec3 p = point * tiling;
    float stain = sample_grain(p * 0.29);
    float grain = sample_grain(p * 3.6);
    float wear = weathering * (stain * 1.4 + grain * 0.8 - 1.1);
    ALBEDO = paint.rgb * max(0.22, 0.94 + wear);
    ALBEDO *= mix(vec3(1.0), vec3(0.65,0.44,0.32), weathering*smoothstep(0.65,0.85,stain));
    ROUGHNESS = clamp(rough + wear * 0.37, 0.15, 0.96);
    METALLIC = metal;
    NORMAL_MAP = vec3(vec2(0.5) + (vec2(grain, stain)-0.5) * weathering * 0.33, 1.0);
}
