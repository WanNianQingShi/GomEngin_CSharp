#version 330 core
in vec2 uv;
out vec4 FragColor;

uniform sampler2D uTexture0;

void main()
{
    FragColor = texture(uTexture0, uv);

}