#version 330 core

in vec3 vNormalWS;
in vec3 vPositionWS;
in vec2 vUV;

out vec4 FragColor;

uniform vec3 uLightDirWS = vec3(0.0, 1.0, 0.5);
uniform vec3 uLightColor = vec3(1.0, 1.0, 1.0);
uniform vec3 uAmbientColor = vec3(0.1, 0.1, 0.1);
uniform vec3 uDiffuseColor = vec3(0.8, 0.8, 0.8);
uniform float uLightIntensity = 1.0;

void main()
{
    vec3 normalWS = normalize(vNormalWS);
    vec3 lightDirWS = normalize(uLightDirWS);
    
    float diff = max(dot(normalWS, lightDirWS), 0.0);
    vec3 diffuse = diff * uLightColor * uDiffuseColor * uLightIntensity;
    vec3 ambient = uAmbientColor;
    
    vec3 finalColor = ambient + diffuse;
    FragColor = vec4(finalColor, 1.0);
}