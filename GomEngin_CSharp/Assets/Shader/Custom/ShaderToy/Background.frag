uniform vec2 uResolution;
uniform float uTime;
uniform vec4 uAccentA;
uniform vec4 uAccentB;

out vec4 FragColor;

void main()
{
    vec2 uv = gl_FragCoord.xy / uResolution;
    float aspect = uResolution.x / max(uResolution.y, 1.0);

    vec3 top = vec3(0.035, 0.045, 0.085);
    vec3 bottom = vec3(0.006, 0.008, 0.018);
    vec3 col = mix(bottom, top, smoothstep(0.0, 1.0, uv.y));

    vec2 c1 = vec2(0.25 + 0.08 * sin(uTime * 0.23), 0.78 + 0.06 * cos(uTime * 0.19));
    vec2 c2 = vec2(0.78 + 0.07 * cos(uTime * 0.17), 0.30 + 0.07 * sin(uTime * 0.21));

    vec2 p = vec2(uv.x * aspect, uv.y);
    float d1 = length(p - vec2(c1.x * aspect, c1.y));
    float d2 = length(p - vec2(c2.x * aspect, c2.y));

    col += uAccentA.rgb * uAccentA.a * exp(-d1 * d1 * 3.2);
    col += uAccentB.rgb * uAccentB.a * exp(-d2 * d2 * 3.0);

    float vig = smoothstep(1.15, 0.15, length(uv - vec2(0.5, 0.52)));
    col *= mix(0.55, 1.0, vig);

    FragColor = vec4(col, 1.0);
}
