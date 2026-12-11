#ifdef GL_ES
precision highp float;
#endif


// Return distance from point to geometry
float distanceField( in vec3 m )
{
    m = abs( fract( m + .5 ) - .5 );
    m = min(m, m.yzx);
    return .4 - max(m.x, max(m.y, m.z));
}

// Return distance from point to edge
float edgeDistance( in vec3 m )
{
    m = abs( vec3(0.4) - abs( fract( m + 0.5 ) - 0.5 ) );
    m = max(m, m.yzx);
    return min(m.x, min(m.y, m.z));
}

uint scramble(in uint k)
{
    k *= 0xcc9e2d51u;
    k = (k << 15) | (k >> 17);
    k *= 0x1b873593u;
    return k;
}

// Generate pseudo-random noise from input vector using Murmur3_32 hash function
uint noise(in uvec3 data)
{
    uint h = 0x900D5EEDu;
    #define NOISESTEP(x) \
        h ^= scramble(x); \
        h = (h << 13) | (h >> 19); \
        h = h * 5u + 0xe6546b64u;
    NOISESTEP(data.x)
    NOISESTEP(data.y)
    NOISESTEP(data.z)
    #undef NOISESTEP
    /* Finalize. */
    h ^= 12u; //len;
    h ^= h >> 16;
    h *= 0x85ebca6bu;
    h ^= h >> 13;
    h *= 0xc2b2ae35u;
    h ^= h >> 16;
    return h;
}

void mainImage( out vec4 fragColor, in vec2 fragCoord )
{
    // Normalized pixel coordinates (from -1 to 1)
    vec2 uv = 2.*fragCoord / iResolution.xy - 1.;

    // Account for aspect ratio
    uv.x *= iResolution.x / iResolution.y;

    // Deform
/*
    uv = vec2( length(uv), atan(uv.y, uv.x) );
    uv.x = 2.*pow(0.5*uv.x, 2.);
    uv = vec2 (uv.x*cos(uv.y), uv.x*sin(uv.y));
    */

    // Ray direction
    vec3 dir = normalize(vec3(uv, -1));
    float absdirz = abs(dir.z);

    uint inoise = noise(uvec3(fragCoord.x, fragCoord.y, iFrame));

/*
    // Deviate ray using gaussian distribution
    vec2 vnoise = vec2(
        float(inoise & 0xffffu),
        float((inoise>>16)&0xffffu) );
    vnoise /= vec2(65535.);
    vnoise.x *= 2. * 3.141592654;
    vnoise = vec2(cos(vnoise.x), sin(vnoise.x)) * vec2(log(vnoise.y));
    vnoise *= vec2( 0.025 * pow(sin(iTime*0.25), 2.) );
    dir += vec3(vnoise.xy, 0.);
    */
    float theta1 = 0.0314*iTime;
    float theta2 = 0.141*iTime;
    mat3 R = mat3( 1., 0.,          0.,
    0., cos(theta1),  sin(theta1),
    0., -sin(theta1), cos(theta1) )
    * mat3( cos(theta2),  sin(theta2), 0.,
    -sin(theta2), cos(theta2), 0.,
    0.,           0.,          1. );
    dir *= R;

    // Observer position
    vec3 m = vec3 (0.3*cos(iTime*.17), 0.3*sin(iTime*.13), fract(iTime));

    // Ray-march
    const float epsilon = 0.001;
    float s=float(inoise>>24)/1225.; // start at random distance to reduce banding
    int n;
    float d;
    for ( n=0 ; n<40 ; ++n ) {
        d = distanceField( m + s*dir );
        s += d;
        if (d < epsilon) {
            break;
        }
    }

    // Strokes
    vec3 col = vec3( smoothstep(0., 3., iResolution.y*edgeDistance(m+s*dir)/(s*absdirz)) );
    // Cheapo AO
    col *= 1. - 0.025*float(n);
    // Myst
    col += (vec3(0.8) + 0.2*abs(dir)) *(1.-exp(-0.25*s));
    // Output to screen
    fragColor = vec4(col,1.0);
}