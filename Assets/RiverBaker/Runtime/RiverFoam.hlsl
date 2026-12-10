#ifndef RIVER_FOAM_INCLUDED
#define RIVER_FOAM_INCLUDED

// Bilinear taps beside the centre give a small symmetric spatial filter.
// Reject dry neighbours instead of pulling a zero velocity into whitewater.
float3 RiverVelocityTap(float2 uv)
{
#ifdef RIVER_BAKED
    float3 cell = SAMPLE_TEXTURE2D_LOD(_BakedFlow, sampler_BakedFlow, uv, 0).rgb;
    if (_Encoded > .5) cell = float3((cell.rg * 255. - 128.) * (4. / 127.), cell.b * 8.);
    #if defined(_RIVER_ANIMATED)
    if (_FrameInfo.w > .5) cell.xy += RiverFrame(uv).ba;
    #endif
#else
    float3 cell = SAMPLE_TEXTURE2D_LOD(_State, sampler_State, uv, 0).gbr;
#endif
    float wet = smoothstep(.005, .05, cell.z);
    return float3(cell.xy * wet, wet);
}

float2 RiverFilteredVelocity(float2 uv, float2 velocity)
{
    UNITY_BRANCH if (max(_FoamFlowSmoothing,_NormalFlowSmoothing) > 0.) {
        uint w,h;
#ifdef RIVER_BAKED
        _BakedFlow.GetDimensions(w,h);
#else
        _State.GetDimensions(w,h);
#endif
        float2 d = 1. / float2(w,h);
        float3 taps = RiverVelocityTap(uv + float2(d.x,0)) + RiverVelocityTap(uv - float2(d.x,0))
                    + RiverVelocityTap(uv + float2(0,d.y)) + RiverVelocityTap(uv - float2(0,d.y));
        velocity = (taps.xy + velocity * 2.) / (taps.z + 2.);
    }
    return velocity;
}

// Match both phases at zero velocity. Derive the mip footprint from the
// undistorted grid, so changing velocities cannot switch mip levels every frame.
float3 RiverWaterNormal(float2 p, float2 velocity, float clock, float rate)
{
    float duration = max(.1, _NormalCycleDuration);
    float a = frac(clock / duration);
    float b = frac(a + .5);
    float2 scale = .87 * _Noise_ST.xy;
    float2 uv = p * scale + _Noise_ST.zw;
    float2 travel = velocity * (.32 * 1.26 * _NormalFlowSpeed * duration) * scale;
    float2 dx = ddx(uv), dy = ddy(uv);
    // Displace both samples together so the quiet-water ripple survives phase resets.
    // Keep the motion bounded, with no net transport or change to foam advection.
    float quiet = 1. - smoothstep(0.,max(.001,_StillWaterLimit),length(velocity));
    float2 wave = sin(float2(dot(p,float2(2.6,1.3)),dot(p,float2(-1.4,3.1)))
                     + clock * _NormalFlowSpeed * float2(.43,-.32));
    uv += wave * scale * (_StillWaterMotion * quiet * saturate(_NormalFlowSpeed * 10.));
    // Cover half a 60 Hz frame of travel to filter fine ripples in fast water.
    // Keep this independent of editor repaint timing and of the phase reset.
    float2 motion = travel * (abs(rate) / (120. * duration));
    float footprint = max(dot(dx,dx),dot(dy,dy));
    float widen = sqrt(1. + dot(motion,motion) / max(footprint,1e-10));
    dx *= widen;
    dy *= widen;
    float3 first = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_Noise,sampler_Noise,uv-travel*(a-.5),dx,dy));
    float3 second = UnpackNormal(SAMPLE_TEXTURE2D_GRAD(_Noise,sampler_Noise,uv-travel*(b-.5),dx,dy));
    return lerp(first,second,smoothstep(0.,1.,abs(2.*a-1.)));
}

// The displacement grows with cycle duration so changing the reset frequency
// preserves the per-layer travel rate. Both layers share a stationary origin.
void RiverFoamUV(float2 p, float2 velocity, float clock, float2 repeats,
                 out float2 foamA, out float2 foamB, out float blend)
{
    float duration = max(.1, _FoamCycleDuration);
    float a = frac(clock / duration);
    float b = frac(a + .5);
    float2 travel = velocity * (.32 * 1.26 * _FoamFlowSpeed * duration);
    foamA = (p - travel * (a - .5)) * repeats + _FoamTex_ST.zw;
    foamB = (p - travel * (b - .5)) * repeats + _FoamTex_ST.zw;
    blend = smoothstep(0., 1., abs(2. * a - 1.));
}
#endif
