Shader "StoneRun/Baked Stream" {
Properties {
 _BakedFlow("Flow RG, Depth B",2D)="black"{}
 _BakedFoam("Foam R",2D)="black"{}
 _Encoded("PNG Flow",Float)=0
 _BakeSize("Grid XZ (m)",Vector)=(10,20,0,0)
 _Phase("Captured time",Float)=0
 _Speed("Animation speed",Float)=1.25
 [HideInInspector] _RiverFrames("Water animation",2DArray)=""{}
 [HideInInspector] _FrameInfo("Count, Duration, Foam, Flow",Vector)=(1,1,0,0)
 _PlaybackSpeed("Baked playback speed",Range(0,6))=1
 _PlaybackOffset("Baked offset (s)",Float)=0
 [ToggleUI] _Interpolate("Blend baked frames",Float)=1
 _IOR("Index of refraction",Range(1,1.65))=1.333
 _Bend("Refraction strength",Range(0,1.6))=.67
 _RefractionDepth("Refraction Depth (m)",Range(0,1.25))=.12
 _MaxDistortion("Max Distortion (% screen height)",Range(0,6))=.85
 _ContactFade("Contact Fade (m)",Range(0,.30))=.085
 _Opacity("Water Opacity",Range(0,1))=.82
 _Clarity("Water Clarity",Range(0,1))=1
 _Roughness("Roughness",Range(.015,.55))=.105
 _Reflection("Sky Reflection",Range(0,2.5))=1.12
 _SkyFill("Sky Fill",Range(0,1))=0
 _Glint("Sun Glints",Range(0,1.5))=.32
 _Deep("Scattered light",Color)=(.055,.35,.34,1)
 [HDR] _Absorb("Absorption per metre (RGB)",Color)=(3.2,1.05,.76,1)
 [Normal] _Noise("Water Normal Map",2D)="bump"{}
 _Ripple("Water Normal Strength",Range(0,3))=.3
 _NormalFlowSpeed("Normal Flow Speed",Range(0,3))=1
 _NormalCycleDuration("Normal Cycle Duration (s)",Range(.2,6))=3
 _NormalFlowSmoothing("Normal Flow Smoothing",Range(0,1))=1
 _StillWaterMotion("Still Water Motion (m)",Range(0,.12))=.035
 _StillWaterLimit("Still Water Speed Limit (m/s)",Range(.01,1.5))=.45
 _White("Whitewater",Range(0,2))=1
 _FoamFlowSpeed("Foam Flow Speed",Range(0,3))=.55
 _FoamCycleDuration("Foam Cycle Duration (s)",Range(.2,6))=2.4
 _FoamFlowSmoothing("Foam Flow Smoothing",Range(0,1))=.5
 _FoamTiling("Foam Tiling",Range(.05,4))=.55
 _FoamTex("Foam Texture (R)",2D)="gray"{}
 _FoamCutoff("Foam Cutoff",Range(0,1))=.43
 _FoamSoftness("Foam Softness",Range(0,.5))=.12
 [Normal] [NoScaleOffset] _FoamNormalMap("Foam Normal Map",2D)="bump"{}
 _FoamNormalStrength("Foam Normal Strength",Range(0,3))=1
 _FoamRoughness("Foam Roughness",Range(.025,1))=.56

 _Sky("Reflected environment",Cube)=""{}
}
SubShader{
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
 Pass{
 Tags{"LightMode"="UniversalForward"}
 Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma target 4.5
 #pragma shader_feature_local _RIVER_ANIMATED
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
 #include "Assets/RiverBaker/Runtime/RiverRefraction.hlsl"
 TEXTURE2D(_BakedFlow); SAMPLER(sampler_BakedFlow);
 TEXTURE2D(_BakedFoam); SAMPLER(sampler_BakedFoam);
 TEXTURE2D(_Noise); SAMPLER(sampler_Noise);
 TEXTURE2D(_FoamTex); SAMPLER(sampler_FoamTex);
 TEXTURE2D(_FoamNormalMap); SAMPLER(sampler_FoamNormalMap);
 TEXTURECUBE(_Sky); SAMPLER(sampler_Sky);
 float _RiverNormalView, _RiverNormalGain, _RiverNormalXYZ;
 CBUFFER_START(UnityPerMaterial)
 float4 _Noise_ST, _FoamTex_ST;
 float _StillWaterMotion,_StillWaterLimit;
 float _NormalFlowSpeed,_NormalCycleDuration,_NormalFlowSmoothing;
 float _FoamFlowSpeed,_FoamCycleDuration,_FoamFlowSmoothing;
 float _FoamTiling,_FoamCutoff,_FoamSoftness,_FoamNormalStrength,_FoamRoughness;
 float4 _Deep,_Absorb;float _IOR,_Bend,_Ripple,_White,_ContactFade,_Clarity,_Reflection,_SkyFill,_Glint,_Opacity,_Roughness,_RefractionDepth,_MaxDistortion;
 float4 _BakeSize; float _Phase,_Speed,_Encoded;
 float4 _FrameInfo;
 float _PlaybackSpeed,_PlaybackOffset,_Interpolate;
 CBUFFER_END

 #if defined(_RIVER_ANIMATED)
 TEXTURE2D_ARRAY(_RiverFrames); SAMPLER(sampler_RiverFrames);
 float RiverRate(){return _Speed*_PlaybackSpeed;}
 float RiverClock(){return _Time.y*_PlaybackSpeed+_PlaybackOffset;}
 float4 RiverFrame(float2 uv){
  float f=frac(RiverClock()/max(.001,_FrameInfo.y))*_FrameInfo.x;
  float a=floor(f),b=a+1>=_FrameInfo.x?0:a+1;
  float4 first=SAMPLE_TEXTURE2D_ARRAY_LOD(_RiverFrames,sampler_RiverFrames,uv,a,0);
  if(_Interpolate<.5)return first;
  return lerp(first,SAMPLE_TEXTURE2D_ARRAY_LOD(_RiverFrames,sampler_RiverFrames,uv,b,0),frac(f));
 }
 #else
 float RiverRate(){return _Speed;}
 float RiverClock(){return _Time.y;}
 #endif


 #define RIVER_BAKED 1
 #include "Assets/RiverBaker/Runtime/RiverFoam.hlsl"
 struct V {float4 pos:SV_POSITION;float3 ws:TEXCOORD0;float2 uv:TEXCOORD1;};
 V vert(float3 p:POSITION,float2 uv:TEXCOORD0){
  // The fine solver pads the river bounds to whole 8x8 blocks.
  uv=p.xz/_BakeSize.xy+.5;
  #if defined(_RIVER_ANIMATED)
  p.y+=RiverFrame(uv).r;
  #endif
  V o;
  o.ws=TransformObjectToWorld(p);o.pos=TransformWorldToHClip(o.ws);o.uv=uv;return o;
 }
 half4 frag(V i):SV_Target{
  float4 data=SAMPLE_TEXTURE2D(_BakedFlow,sampler_BakedFlow,i.uv);
  float depth=_Encoded>.5 ? data.b*8 : data.b;
  // Keep the continuous sheet even over dry simulation cells.
  float foam=SAMPLE_TEXTURE2D(_BakedFoam,sampler_BakedFoam,i.uv).r;
  float2 v=_Encoded>.5 ? (data.rg*255.-128.)*(4./127.) : data.rg;

  float2 p=(i.uv-.5)*_BakeSize.xy;
  #if defined(_RIVER_ANIMATED)
  float4 motion=RiverFrame(i.uv);
  if(_FrameInfo.z>.5)foam=motion.g;
  if(_FrameInfo.w>.5)v+=motion.ba;
  #endif
  float flowClock=_Phase + RiverClock() * _Speed;
  float2 filteredV=RiverFilteredVelocity(i.uv,v);
  float2 normalV=lerp(v,filteredV,_NormalFlowSmoothing);
  float3 waterTS=RiverWaterNormal(p,normalV,flowClock,RiverRate());
  float2 slope=-waterTS.xy*sign(_Noise_ST.xy)*_Ripple/max(waterTS.z,.2);
  float3 N=normalize(float3(-slope.x,1,-slope.y));
  float3 Vw=GetWorldSpaceNormalizeViewDir(i.ws);
  float2 uv=GetNormalizedScreenSpaceUV(i.pos);
  float front=-TransformWorldToView(i.ws).z;
  float thickness=clamp(LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams)-front,0,2.8);
  // Fade only the gap to opaque geometry behind the surface, measured along the view ray.
  float rayGap=thickness/max(.1,dot(Vw,UNITY_MATRIX_V[2].xyz));
  float width=max(_ContactFade,.0001);
  float contact=smoothstep(0.,width,rayGap);
  float coverage=_ContactFade > 0.0 ? contact : 1.0;
  half rayLength;float3 hit;half3 ray;
  RefractionModelBox_float(Vw,i.ws,N,_IOR,min(thickness,_RefractionDepth)*max(.15,abs(dot(Vw,N))),rayLength,hit,ray);
  float4 projected=ComputeScreenPos(TransformWorldToHClip(hit));
  half edge;EdgeOfScreenFade_float(uv,10,edge);
  float2 delta=projected.xy/max(projected.w,.001)-uv;
  // Limit displacement isotropically, even when a steep wave fills the screen.
  float2 aspect=float2(_ScaledScreenParams.x/_ScaledScreenParams.y,1.);
  float2 shift=delta*_Bend*edge*coverage;
  float cap=max(_MaxDistortion*.01,.000001);
  shift*=cap*rsqrt(cap*cap+dot(shift*aspect,shift*aspect));
  if(_MaxDistortion<=0. || _RefractionDepth<=0.)shift=0.;
  // A sphere silhouette can be well behind the surface, yet far in front of
  // the riverbed. Reject jumps between those two depth layers in both directions.
  float2 candidate=uv+shift;
  float sampledDepth=LinearEyeDepth(SampleSceneDepth(saturate(candidate)),_ZBufferParams);
  float discontinuity=abs(sampledDepth-(front+thickness));
  float trust=(1.-smoothstep(.025,.115,discontinuity))*smoothstep(.002,.04,sampledDepth-front);
  float2 dest=saturate(uv+shift*trust);
  float3 under=SampleSceneColor(dest);
  // Full clarity disables absorption and coloured in-scattering.
  // Absorption uses the visible water column even when refraction is disabled.
  float opticalPath=rayGap;
  float density=1.-saturate(_Clarity);
  density*=density; // More control near the clear end of the slider.
  float3 atten=exp(-max(_Absorb.rgb,0.)*opticalPath*density);
  float3 color=lerp(_Deep.rgb,under,atten);
  float3 R=reflect(-Vw,N);
  float3 env=SAMPLE_TEXTURECUBE_LOD(_Sky,sampler_Sky,R,6.*_Roughness).rgb;
  float f0=(_IOR-1.)/(_IOR+1.); f0*=f0;
  float fresnel=f0+(1.-f0)*pow(1.-saturate(dot(N,Vw)),5);
  float3 sky=lerp(float3(.038,.095,.10),float3(.56,.8,1.),smoothstep(-.01,.84,R.y));
  // Sky Fill restores the previous synthetic sky and its minimum reflection.
  // Keep the studio reflection at grazing angles without a constant blue veil.
  float3 reflected=lerp(min(env,3.),sky*float3(.85,1.08,1.24)+.36*min(env,3.),_SkyFill);
  float reflectivity=saturate(_Reflection*(fresnel+_SkyFill*.034*(1.-fresnel)));
  color=lerp(color,reflected,reflectivity);
  Light sun=GetMainLight();
  float spec=saturate(dot(normalize(sun.direction+Vw),N));
  float exponent=clamp(6./max(.001,_Roughness*_Roughness),20.,2300.);
  float glint=pow(spec,exponent)*saturate(exponent/480.);
  color+=sun.color*_Glint*glint*smoothstep(.02,.16,rayGap);
  // Foam has separate UVs. Simulation depth and coverage stay in the original grid.
  // Scale both the position and its displacement in metres so tiling never changes drift speed.
  float2 repeats=_FoamTex_ST.xy*_FoamTiling;
  float2 foamA,foamB;
  float foamBlend;
  RiverFoamUV(p,lerp(v,filteredV,_FoamFlowSmoothing),flowClock,repeats,foamA,foamB,foamBlend);
  float coarse=lerp(SAMPLE_TEXTURE2D(_FoamTex,sampler_FoamTex,foamA).r,
                    SAMPLE_TEXTURE2D(_FoamTex,sampler_FoamTex,foamB).r,foamBlend);
  float2x2 fineBasis=float2x2(2.48,-1.86,1.86,2.48);
  float fine=lerp(SAMPLE_TEXTURE2D(_FoamTex,sampler_FoamTex,mul(fineBasis,foamA)).r,
                  SAMPLE_TEXTURE2D(_FoamTex,sampler_FoamTex,mul(fineBasis,foamB)).r,foamBlend);
  float grain=(coarse-.5)*.63+(fine-.5)*.32;
  float amount=foam*_White;
  float froth=smoothstep(.08,.62,amount*(1.+grain*2.5)+grain*.35)*smoothstep(.012,.06,depth);
  froth*=smoothstep(0.,.05,amount);
  // Threshold the same advected R samples as the foam detail, never the water alpha.
  float gray=lerp(coarse,fine,.34);
  float halfWidth=max(.0001,.5*max(_FoamSoftness,fwidth(gray)));
  float mask=smoothstep(_FoamCutoff-halfWidth,_FoamCutoff+halfWidth,gray);
  froth*=(_FoamCutoff<=0.0 ? 1.0 : mask);
  // Derive relief from the moving grayscale itself so it also works with a flat normal map.
  // Differentiate before applying the cutoff to avoid a raised outline around the mask.
  float3 dx=ddx(i.ws), dy=ddy(i.ws);
  float3 gx=cross(dy,N), gy=cross(N,dx);
  float det=dot(dx,gx);
  float3 grad=(gx*ddx(gray)+gy*ddy(gray))*sign(det)/max(abs(det),1e-8);
  grad*=.034*rsqrt(max(.2,length(repeats)*.707));
  grad*=rsqrt(1.+dot(grad,grad));
  float3 na=UnpackNormal(SAMPLE_TEXTURE2D(_FoamNormalMap,sampler_FoamNormalMap,foamA));
  float3 nb=UnpackNormal(SAMPLE_TEXTURE2D(_FoamNormalMap,sampler_FoamNormalMap,foamB));
  float3 nt=lerp(na,nb,foamBlend);
  float3 T=normalize(float3(1,slope.x,0));
  float3 B=cross(T,N);
  float2 xy=nt.xy*sign(repeats)/max(nt.z,.3);
  float3 foamN=normalize(N+_FoamNormalStrength*(T*xy.x+B*xy.y-grad));

  // Foam has its own light response. Do not perturb the refracted scene or the water normals.
  float rough=clamp(_FoamRoughness,.025,1.);
  float nv=saturate(dot(foamN,Vw));
  float nl=saturate(dot(foamN,sun.direction));
  float nh=saturate(dot(foamN,SafeNormalize(sun.direction+Vw)));
  float alpha2=max(.001,rough*rough*rough*rough);
  float denom=1.+(alpha2-1.)*nh*nh;
  float D=alpha2/(PI*denom*denom);
  float k=(rough+1.)*(rough+1.)*.125;
  float visibility=.25/max(.001,lerp(nv,1.,k)*lerp(nl,1.,k));
  float3 foamR=reflect(-Vw,foamN);
  float3 foamEnv=SAMPLE_TEXTURECUBE_LOD(_Sky,sampler_Sky,foamR,6.*rough).rgb;
  float foamF=.045+.955*pow(1.-nv,5);
  float3 foamBase=float3(.80,.94,.96)*(.77+.39*fine);
  float3 foamLit=foamBase*(float3(.48,.51,.55)+sun.color*nl*.49);
  foamLit+=sun.color*_Glint*min(.92,.04*D*visibility*nl);
  foamLit+=_Reflection*foamF*(1.-.82*rough)*(.25*sky+.6*min(foamEnv,2.));
  color=lerp(color,foamLit,froth);
  // World-space normals. Keep the debug surface independent of refraction and opacity.
  if (_RiverNormalView > .5) {
   float3 face = SafeNormalize(cross(dy,dx));
   float3 normalWS = _RiverNormalView > 1.5 ? (face.y < 0 ? -face : face)
                                           : SafeNormalize(lerp(N,foamN,froth));
   normalWS.xz*=max(1.,_RiverNormalGain);
   // Blue preview maps world up to B without changing the lighting normal.
   float3 debugColor=SafeNormalize(normalWS)*.5+.5;
   if (_RiverNormalXYZ < .5) debugColor=debugColor.xzy;
   #if !defined(UNITY_COLORSPACE_GAMMA)
   debugColor=SRGBToLinear(debugColor);
   #endif
   return half4(debugColor,1);
  }
  return half4(color,coverage*_Opacity);
 }
 ENDHLSL
 }
}
}

