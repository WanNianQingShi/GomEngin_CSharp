#include "/Common/MeshVertInput.glsl"

out vec3 vNormalWS;
out vec3 vPositionWS;
out vec2 vUV;



void main()
{
    vec4 positionPS = uMVP * vec4(aPos, 1.0);
    vPositionWS = vec3(uModel * vec4(aPos, 1.0));
    vNormalWS = mat3(uModel) * aNormal;
    vUV = aUV;
    
    gl_Position = positionPS;
}