uniform vec2 uResolution;
uniform vec4 uRect;
uniform vec4 uColorTop;
uniform vec4 uColorBottom;
uniform float uRadius;
uniform float uBorderWidth;
uniform vec4 uBorderColor;
uniform float uHover;
uniform int uUseTexture;
uniform sampler2D uTexture0;
uniform vec4 uTint;
uniform float uScrim;

out vec4 FragColor;

float roundedBoxSDF(vec2 p, vec2 b, float r)
{
    vec2 q = abs(p) - b + vec2(r);
    return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
}

void main()
{
    vec2 p = vec2(gl_FragCoord.x, uResolution.y - gl_FragCoord.y);
    vec2 halfSize = uRect.zw * 0.5;
    vec2 center = uRect.xy + halfSize;
    vec2 local = p - center;

    float radius = min(uRadius, min(halfSize.x, halfSize.y));
    float sd = roundedBoxSDF(local, halfSize, radius);

    if (sd > 2.0)
    {
        discard;
    }

    float cover = 1.0 - smoothstep(-1.0, 1.0, sd);
    vec2 norm = (local + halfSize) / uRect.zw;

    vec3 base = mix(uColorTop.rgb, uColorBottom.rgb, clamp(norm.y, 0.0, 1.0));
    float baseAlpha = mix(uColorTop.a, uColorBottom.a, clamp(norm.y, 0.0, 1.0));

    if (uUseTexture == 1)
    {
        vec2 uv = vec2(norm.x, 1.0 - norm.y);
        vec3 tex = texture(uTexture0, uv).rgb;
        base = tex * uTint.rgb;
        baseAlpha = uTint.a;

        float scrimT = smoothstep(0.45, 1.0, norm.y);
        vec3 scrimColor = vec3(0.015, 0.02, 0.035);
        base = mix(base, scrimColor, scrimT * uScrim);
    }

    float bw = max(uBorderWidth, 0.0);
    float ring = smoothstep(-bw - 1.0, -bw + 0.5, sd) - smoothstep(-1.0, 0.5, sd);
    float borderMask = max(ring, 0.0);
    vec3 col = mix(base, uBorderColor.rgb, borderMask * uBorderColor.a);

    float glow = uHover * (1.0 - smoothstep(0.0, 20.0, -sd));
    col += uBorderColor.rgb * glow * 0.45;

    FragColor = vec4(col, cover * baseAlpha);
}
