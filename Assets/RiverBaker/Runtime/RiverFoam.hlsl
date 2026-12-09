#ifndef RIVER_FOAM_INCLUDED
#define RIVER_FOAM_INCLUDED

// Bilinear taps beside the centre give a small symmetric spatial filter.
// Reject dry neighbours instead of pulling a zero velocity into whitewater.
float3 FoamTap(float2 uv)
{
#ifdef RIVER_BAKED
    float3 cell = SAMPLE_TEXTURE2D_LOD(_BakedFlow, sampler_BakedFlow, uv, 0).rgb;
    if (_Encoded > .5) cell = float3((cell.rg * 255. - 128.) * (4. / 127.), cell.b * 8.);
#else
    float3 cell = SAMPLE_TEXTURE2D_LOD(_State, sampler_State, uv, 0).gbr;
#endif
    float wet = smoothstep(.005, .05, cell.z);
    return float3(cell.xy * wet, wet);
}

float2 FoamVelocity(float2 uv, float2 velocity)
{
    UNITY_BRANCH if (_FoamFlowSmoothing > 0.) {
        uint w,h;
#ifdef RIVER_BAKED
        _BakedFlow.GetDimensions(w,h);
#else
        _State.GetDimensions(w,h);
#endif
        float2 d = 1. / float2(w,h);
        float3 taps = FoamTap(uv + float2(d.x,0)) + FoamTap(uv - float2(d.x,0))
                    + FoamTap(uv + float2(0,d.y)) + FoamTap(uv - float2(0,d.y));
        velocity = lerp(velocity, (taps.xy + velocity * 2.) / (taps.z + 2.), _FoamFlowSmoothing);
    }
    return velocity;
}

// The displacement grows with cycle duration so changing the reset frequency
// preserves the per-layer travel rate. Both layers share a stationary origin.
void RiverFoamUV(float2 p, float2 uv, float2 velocity, float clock, float2 repeats,
                 out float2 foamA, out float2 foamB, out float blend)
{
    float duration = max(.1, _FoamCycleDuration);
    float a = frac(clock / duration);
    float b = frac(a + .5);
    float2 travel = FoamVelocity(uv,velocity) * (.32 * 1.26 * _FoamFlowSpeed * duration);
    foamA = (p - travel * (a - .5)) * repeats + _FoamTex_ST.zw;
    foamB = (p - travel * (b - .5)) * repeats + _FoamTex_ST.zw;
    blend = smoothstep(0., 1., abs(2. * a - 1.));
}
#endif
