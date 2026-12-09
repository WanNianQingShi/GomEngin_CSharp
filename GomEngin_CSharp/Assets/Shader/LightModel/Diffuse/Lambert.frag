#include "/Common/Lighting.glsl"
in vec3 vNormalWS;
in vec3 vPositionWS;
in vec2 vUV;

out vec4 FragColor;

uniform vec3 uBaseColor=vec3(1.0);

void main()
{
    vec3 normalWS = normalize(vNormalWS);
    vec3 albedo = uBaseColor;

    // Multi-light accumulation: ambient + sum of per-light diffuse contributions
    FragColor = vec4(ComputeLighting(vPositionWS, normalWS, albedo), 1.0);
}