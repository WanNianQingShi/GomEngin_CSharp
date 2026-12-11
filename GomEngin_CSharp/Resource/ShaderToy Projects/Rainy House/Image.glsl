vec3 drawHouse(vec2 uv, float tt){

    float w = 4./iResolution.y;
    vec3 col = vec3(0.);

    vec2 wallOff = vec2(0.0, -0.1);
    float wall = sdBox(uv - wallOff, vec2(0.15, 0.15));
    float wallMask = smoothstep(w, -w, wall);

    vec2 doorOff = vec2(0.0, -0.16);
    float door = sdBox(uv - doorOff, vec2(0.05, 0.1));
    float doorMask = smoothstep(w, -w, door);

    vec2 knobOff = vec2(-0.02, -.16);
    float knob = length(uv - knobOff) - .007;
    float knobMask = smoothstep(w, -w, knob);

    vec2 roofOff = vec2(0.,.1);
    float roof = sdEqTri(uv - roofOff, .2);
    float roofMask = smoothstep(w,-w,roof);

    vec2 windowOff = vec2(0.0, .11);
    float window = sdBox(uv - windowOff, vec2(.055,.055));
    float windowMask = smoothstep(w,-w, window);

    vec2 a = vec2(-.05, .11);
    vec2 b = vec2(.05, .11);
    float winLine = sdSegment(uv,a,b);
    float winLineMask = 2.*smoothstep(w,-w, winLine);

    a = vec2(0.0, .06);
    b = vec2(0.0, .16);
    float winLine2 = sdSegment(uv,a,b);
    float winLineMask2 = 2.*smoothstep(w,-w,winLine2);

    vec2 v0 = vec2(0.44, 0.25);
    vec2 v1 = vec2(0.44, .4);
    vec2 v2 = vec2(0.52, .4);
    vec2 v3 = vec2(0.52, 0.14);
    vec2[] c1vec = vec2[](v0,v1,v2,v3);
    float c1 = sdPolygon(c1vec, uv);
    float c1Mask = smoothstep(w,-w,c1);

    col = mix(col, vec3(1.0), roofMask);
    col = mix(col, vec3(0.0), windowMask);
    col = mix(col, vec3(1.0), winLineMask);
    col = mix(col, vec3(1.0), winLineMask2);
    col = mix(col, vec3(1.0), c1Mask);

    col = mix(col, vec3(1.0), wallMask);
    col = mix(col, vec3(0.0), doorMask);
    col = mix(col, vec3(1.0), knobMask);

    vec2 winOff = vec2(.26, -.11);
    float win = sdBox(uv - winOff, vec2(.035,.035));
    col += smoothstep(w,-w,abs(win)-.005);

    winOff = vec2(.41, -.11);
    win = sdBox(uv - winOff, vec2(.035,.035));
    col += smoothstep(w,-w,abs(win)-.005);

    winOff = vec2(.56, -.11);
    win = sdBox(uv - winOff, vec2(.035,.035));
    col += smoothstep(w,-w,abs(win)-.005);

    a = vec2(0.0, .328);
    b = vec2(0.5, .328);
    float roofLine = sdSegment(uv,a,b);
    col += 2.*smoothstep(w,-w, roofLine);

    a = vec2(0.2, -.015);
    b = vec2(0.7, -.015);
    roofLine = sdSegment(uv,a,b);
    col += 2.*smoothstep(w,-w, roofLine);

    a = vec2(0.5, .325);
    b = vec2(0.7, -.01);
    roofLine = sdSegment(uv,a,b);
    col += 2.*smoothstep(w,-w, roofLine);

    a = vec2(.16,-.245);
    b = vec2(.66,-.245);
    roofLine = sdSegment(uv,a,b);
    col += 2.*smoothstep(w,-w, roofLine);

    a = vec2(.66,-.245);
    b = vec2(.66, -.017);
    roofLine = sdSegment(uv,a,b);
    col += 2.*smoothstep(w,-w, roofLine);

    for(float i=0.; i<4.; i++){
        a = vec2(.48, .42);
        b = vec2(.48, .8);
        float h = clamp((uv.y - a.y) / (b.y - a.y), 0.0, 1.0);
        float smokeWave = 0.025 * h * sin(TAU * tt - 16.0 * uv.y + 2.*i);
        vec2 smokeuv = uv;
        smokeuv.x -= smokeWave;
        float smoke = sdSegment(smokeuv, a, b);
        float fade = smoothstep(0.0, 0.1, h) * smoothstep(1.0, 0.6, h);
        col += 2.0 * fade * smoothstep(w, -w, smoke);
    }
    return col;
}

vec3 drawTerrain(in vec2 uv, in vec3 col){
    float w = 4./iResolution.y;
    float curve = abs(uv.x * uv.x * uv.x * uv.x) * .05;
    vec2 a = vec2(-1.8,-.25 - curve);
    vec2 b = vec2(1.8,-.25 - curve);
    float groundLine = sdSegment(uv,a,b);
    col += 2.*smoothstep(w,-w, groundLine);
    return col;
}


vec3 drawTrees(in vec2 uv, in vec3 col){
    float w = 4./iResolution.y;
    vec2 treeOff = vec2(1.,0.);
    float trunk1=sdBox(uv - treeOff, vec2(.03,.4));
    col += smoothstep(w,-w, trunk1);
    for (float i=0.; i<=3.; i++){
        vec2 leaves1Off = vec2(1.0,+.1 * i);
        float cA = abs(uv.x - leaves1Off.x);
        float curve = .6*cA*cA;
        float leaves1 = sdEqTri(uv - leaves1Off - vec2(0.,curve), .25 - (.03*i));
        col += smoothstep(w,-w, leaves1);
    }

    vec2 tree2Off = vec2(-1.,0.);
    for (float i=0.; i<=3.; i++){
        vec2 leaves2Off = vec2(-.7,-.4+.1 * i);
        float cA = abs(uv.x - leaves2Off.x);
        float curve = .6*cA*cA;
        float leaves2 = sdEqTri(uv - leaves2Off - vec2(0.,curve), .25 - (.03*i));
        col += smoothstep(w,-w, leaves2);
    }

    return col;
}

void mainImage( out vec4 fragColor, in vec2 fragCoord )
{
    vec2 uv = (fragCoord - 0.5 * iResolution.xy) / iResolution.y;
    vec3 col = vec3(.0);

    float tt = fract(.5*iTime);
    float w = 4./iResolution.y;

    uv.y += .08;
    uv *= 2.;

    col += drawHouse(uv - vec2(-.25,0.), tt);
    col += drawTerrain(uv, col);
    col += drawTrees(uv, col);

    float moon = length(uv - vec2(-1.,.7)) - .3;
    col += smoothstep(w, -w, moon);

    for(float numLayers = 0.; numLayers <15.; numLayers++){
        float scale = 8. + numLayers;
        vec2 uv_layer = uv;
        uv_layer *= scale;
        float cellIDx = floor(uv_layer.x);
        uv_layer.x = fract(uv_layer.x) - .5;
        float cellOff = fract(324.6*sin(46.7*cellIDx + numLayers));
        float n_cellOff = fract(324.6*sin(46.7*(cellIDx+1.) + numLayers));
        float xVal = 1.0 - 1.0*fract(tt + cellOff);
        float n_xVal = 1.0 - 1.0*fract(tt + n_cellOff);
        float curve = abs(uv.x * uv.x * uv.x * uv.x) * 1.1;
        float rainfallCutOff = -6. - curve;
        float fallHeight = (2.5 * scale/2.);
        float rainDelta = fallHeight - rainfallCutOff;
        float yVal =  fallHeight - rainDelta*fract(tt + cellOff);
        float n_yVal =  fallHeight - rainDelta*fract(tt + n_cellOff);
        float drop1 = sdEllipse(uv_layer - vec2(n_xVal, n_yVal), vec2(.03,.15));
        float drop2 = sdEllipse((uv_layer - vec2(xVal, yVal) - vec2(-1.0,0.0)), vec2(.03,.15));
        float drop = min(drop1,drop2);
        float w = 10./iResolution.y;
        col += smoothstep(w,-w,drop);
        if (n_yVal < rainfallCutOff + 3.5){
            float dropDelta = map((rainfallCutOff + 3.5) - n_yVal, 0., 4.5, 0., 1.);
            float ell = abs(sdEllipse(uv_layer - vec2(0., rainfallCutOff), vec2(.45*dropDelta,.2*dropDelta))) - .03;
            w = 20./iResolution.y;
            col += smoothstep(w,-w,ell);
        }

    }

    col *= 2.;
    fragColor = vec4(col, 1.);
}