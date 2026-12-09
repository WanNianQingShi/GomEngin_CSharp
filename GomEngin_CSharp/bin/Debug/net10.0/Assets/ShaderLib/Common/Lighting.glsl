// Shared lighting block, pulled in by main shaders via #include "/Common/Lighting.glsl".
// Included files must NOT declare #version / #extension: GE_Shader injects both at the top of
// the main shader. Keep this file pure ASCII (it is uploaded through an ANSI marshalled call).
// Uniform names map 1:1 to the constants in GE_Light; changing one side requires changing the other.

#ifndef GOM_LIGHTING_GLSL
#define GOM_LIGHTING_GLSL

// Must match GE_Light.MaxLightCount
#define MAX_LIGHTS 9

// Must match the order of the C# LightType enum
#define LIGHT_TYPE_DIRECTIONAL 0
#define LIGHT_TYPE_POINT 1
#define LIGHT_TYPE_SPOT 2
#define LIGHT_TYPE_AREA 3

uniform int uLightNumber;                  // valid light count (<= MAX_LIGHTS)
uniform int uLightType[MAX_LIGHTS];        // light type
uniform vec3 uLightDirWS[MAX_LIGHTS];      // light direction (world space, surface to light)
uniform vec4 uLightColor[MAX_LIGHTS];      // xyz = light color, w = light intensity
uniform float uRange[MAX_LIGHTS];          // light range
uniform float uSpotAngle[MAX_LIGHTS];      // full angle at the base of the spot cone (degrees)
uniform float uSpotInnerRatio[MAX_LIGHTS]; // inner / outer spot cone ratio

uniform vec3 uAmbientColor = vec3(0.1, 0.1, 0.1);
uniform vec3 uDiffuseColor = vec3(0.8, 0.8, 0.8);

vec3 GetLightDirection(int index)
{
    vec3 direction = uLightDirWS[index];
    float lengthSq = dot(direction, direction);
    return lengthSq > 1e-8 ? direction * inversesqrt(lengthSq) : vec3(0.0, 1.0, 0.0);
}

// Distance falloff: fades smoothly to zero at Range
float RangeAttenuation(int index, float distanceToLight)
{
    float range = max(uRange[index], 1e-4);
    float ratio = clamp(distanceToLight / range, 0.0, 1.0);
    return 1.0 - ratio * ratio;
}

// Spot cone falloff: cosTheta is the cosine between the light axis and the surface-to-light direction
float SpotAttenuation(int index, float cosTheta)
{
    float outerHalfAngle = radians(uSpotAngle[index]) * 0.5;
    float innerHalfAngle = outerHalfAngle * clamp(uSpotInnerRatio[index], 0.0, 1.0);
    return smoothstep(cos(outerHalfAngle), cos(innerHalfAngle), cosTheta);
}

// Irradiance of a single light (material albedo excluded)
vec3 EvaluateLight(int index, vec3 positionWS, vec3 normalWS)
{
    int lightType = uLightType[index];
    vec3 lightDirection = GetLightDirection(index);

    float attenuation = 1.0;
    if (lightType == LIGHT_TYPE_POINT || lightType == LIGHT_TYPE_SPOT)
    {
        // The uniform contract has no per-light world position yet (uLightDirWS carries only a
        // direction), so the light is assumed to sit one unit away along uLightDirWS. Reading the
        // direction length keeps uRange live in the program (a constant distance would let the
        // compiler fold the whole falloff away); replace it with the real distance once a position
        // channel is introduced.
        float pseudoDistance = length(uLightDirWS[index]);
        attenuation = RangeAttenuation(index, pseudoDistance);
        if (lightType == LIGHT_TYPE_SPOT)
        {
            attenuation *= SpotAttenuation(index, 1.0);
        }
    }

    float nDotL = max(dot(normalWS, lightDirection), 0.0);
    return uLightColor[index].xyz * uLightColor[index].w * nDotL * attenuation;
}

// Accumulate direct lighting of all lights on top of the ambient term
vec3 ComputeLighting(vec3 positionWS, vec3 normalWS, vec3 albedo)
{
    vec3 result = vec3(0.0);
    for (int i = 0; i < uLightNumber; i++)
    {
        result += EvaluateLight(i, positionWS, normalWS) * albedo;
    }
    return result;
}

#endif
