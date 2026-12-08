#version 330 core

in vec2 uv;
out vec4 FragColor;

uniform sampler2D uTexture0;

uniform float uPostExposure;
uniform float uContrast;
uniform vec3 uColorFilter;
uniform float uHueShift;
uniform float uSaturation;

vec3 RGBToHSV(vec3 c)
{
    vec4 K = vec4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
    vec4 p = mix(vec4(c.bg, K.wz), vec4(c.gb, K.xy), step(c.b, c.g));
    vec4 q = mix(vec4(p.xyw, c.r), vec4(c.r, p.yzx), step(p.x, c.r));
    float d = q.x - min(q.w, q.y);
    float e = 1.0e-10;
    return vec3(abs(q.z + (q.w - q.y) / (6.0 * d + e)), d / (q.x + e), q.x);
}

vec3 HSVToRGB(vec3 c)
{
    vec4 K = vec4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
    vec3 p = abs(fract(c.xxx + K.xyz) * 6.0 - K.www);
    return c.z * mix(K.xxx, clamp(p - K.xxx, 0.0, 1.0), c.y);
}

float Luminance(vec3 color)
{
    return dot(color, vec3(0.2126, 0.7152, 0.0722));
}

void main()
{
    vec4 color = texture(uTexture0, uv);

    color.rgb *= exp2(uPostExposure);

    color.rgb = (color.rgb - 0.5) * uContrast + 0.5;

    color.rgb *= uColorFilter;

    if (abs(uHueShift) > 0.0001)
    {
        vec3 hsv = RGBToHSV(max(color.rgb, vec3(0.0)));
        hsv.x = fract(hsv.x + uHueShift / 360.0);
        color.rgb = HSVToRGB(hsv);
    }

    float luminance = Luminance(color.rgb);
    color.rgb = mix(vec3(luminance), color.rgb, uSaturation);

    FragColor = vec4(clamp(color.rgb, 0.0, 1.0), color.a);
}