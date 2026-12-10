in vec3 aPos;
in vec2 aUV;

uniform mat4 uMVP;

out vec2 vUV;

void main()
{
    vUV = aUV;
    gl_Position = uMVP * vec4(aPos, 1.0);
}
