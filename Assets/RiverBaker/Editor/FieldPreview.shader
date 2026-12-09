Shader "Hidden/RiverBaker/FieldPreview" {
Properties { _MainTex("Grid",2D)="black"{} _Mode("Mode",Float)=0 _Range("Range",Vector)=(0,1,0,0) }
SubShader { Pass {
Cull Off ZWrite Off ZTest Always
CGPROGRAM
#pragma vertex vert_img
#pragma fragment frag
#include "UnityCG.cginc"
sampler2D _MainTex;
float _Mode;
float4 _Range;
float4 frag(v2f_img i):SV_Target{
 float4 v=tex2D(_MainTex,i.uv);
 float g=saturate((v.r-_Range.x)/max(.01,_Range.y-_Range.x));
 if(_Mode==1)return float4(.5+v.gb*.125,.08,1);
 if(_Mode==2)return float4(v.aaa,1);
 if(_Mode==3 && v.a>=100)return float4(.055,.055,.055,1);
 return float4(g,g,g,1);
}
ENDCG
} }
}
