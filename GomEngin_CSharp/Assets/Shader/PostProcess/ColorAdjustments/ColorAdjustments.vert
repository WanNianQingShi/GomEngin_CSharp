#include "/Common/BlitVertInput.glsl"

out vec2 uv;

void main()
{
    uv = aUV;
    gl_Position = vec4(aPos, 0.0, 1.0);
}