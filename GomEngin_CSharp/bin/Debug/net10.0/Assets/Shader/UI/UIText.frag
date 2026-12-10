in vec2 vUV;
in vec4 vColor;

out vec4 FragColor;

uniform sampler2D uTexture0;

void main()
{
    float alpha = texture(uTexture0, vUV).r;
    FragColor = vec4(vColor.rgb, vColor.a * alpha);
}
