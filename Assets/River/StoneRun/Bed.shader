Shader "StoneRun/Riverbed" {
 Properties{_Noise("Stone grain",2D)="gray"{}}
 SubShader{
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
 Pass{ Name "Bed" Tags{"LightMode"="UniversalForward"} Cull Off
 HLSLPROGRAM
 #pragma target 3.5
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 TEXTURE2D(_Noise);SAMPLER(sampler_Noise);
 struct V{float4 p:SV_POSITION;float3 w:TEXCOORD0;float3 n:TEXCOORD1;float3 c:TEXCOORD2;};
 V vert(float3 p:POSITION,float3 n:NORMAL,float4 c:COLOR){
 V o;o.p=TransformObjectToHClip(p);o.w=TransformObjectToWorld(p);o.n=TransformObjectToWorldNormal(n);o.c=c.rgb;return o;}
 half4 frag(V i):SV_Target{
 float2 p=i.w.xz+i.w.y*float2(.36,.83);
 float3 grain=SAMPLE_TEXTURE2D(_Noise,sampler_Noise,p*.54).xyz;
 float3 s=SAMPLE_TEXTURE2D(_Noise,sampler_Noise,p*3.8).xyz;
 float3 n=normalize(i.n+(grain-.5)*.21+(s-.5)*.16);
 float h=i.w.y+i.w.z*.032;
 float dry=smoothstep(.22,.51,h+(grain.r-.5)*.17);
 float3 rock=i.c*(.5+.8*grain.y+.32*(s.x-.5));
 rock*=lerp(float3(.48,.53,.56),float3(1.05,1,.97),dry);
 float moss=smoothstep(.52,.78,grain.x+.22*(s.y-.5))*dry*saturate(n.y);
 rock=lerp(rock,float3(.076,.108,.025)*(.74+s.z),moss);
 Light L=GetMainLight(TransformWorldToShadowCoord(i.w));
 float ndl=saturate(dot(n,L.direction));
 float3 ambient=float3(.25,.31,.37)*(.6+.42*saturate(n.y));
 float3 color=rock*(ambient+L.color*ndl*L.shadowAttenuation);
 color+=.19*L.color*pow(saturate(dot(n,normalize(L.direction+GetWorldSpaceNormalizeViewDir(i.w)))),50)*(1-dry)*L.shadowAttenuation;
 return half4(color,1);
 }
 ENDHLSL
 }
 // SSAO requests a depth-normals prepass. Match the two-sided visible bed and boulders.
 Pass {
  Name "DepthNormals"
  Tags { "LightMode"="DepthNormals" }
  Cull Off ZWrite On
  HLSLPROGRAM
  #pragma target 3.5
  #pragma vertex DepthNormalsVertex
  #pragma fragment DepthNormalsFragment
  #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
  ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
