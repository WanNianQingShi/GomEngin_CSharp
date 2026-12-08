#version 330 core

layout (location = 0) in vec3 aPos;
layout (location = 1) in vec3 aNormal;
layout (location = 2) in vec3 aTangent;
layout (location = 3) in vec2 aUV;

out vec3 vNormalWS;
out vec3 vPositionWS;
out vec2 vUV;

uniform mat4 uMVP;
uniform mat4 uModel;

void main()
{
    vec4 positionPS = uMVP * vec4(aPos, 1.0);
    vPositionWS = vec3(uModel * vec4(aPos, 1.0));
    vNormalWS = mat3(uModel) * aNormal;
    vUV = aUV;
    
    gl_Position = positionPS;
}