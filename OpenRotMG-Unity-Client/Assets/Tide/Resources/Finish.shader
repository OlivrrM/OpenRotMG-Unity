Shader "Tide/Finish" {
 Properties { _MainTex ("Frame",2D)="white" {} }
 SubShader {
  Cull Off ZWrite Off ZTest Always
  CGINCLUDE
  #include "UnityCG.cginc"
  sampler2D _MainTex;
  float4 _Bounds;
  half field(float2 uv) {
   float2 d=min(uv-_Bounds.xy,_Bounds.zw-uv);
   return step(0,min(d.x,d.y));
  }
  fixed4 finish(v2f_img i):SV_Target {
   float2 uv=i.uv;
   fixed4 src=tex2D(_MainTex,uv);
   if(field(uv)<.5) return src;
   half3 c=src.rgb;
   half l=dot(c,half3(.26,.63,.11));
   half3 tone=lerp(half3(-.029,.002,.052),half3(.052,.016,-.032),l);
   half chroma=max(c.r,max(c.g,c.b))-min(c.r,min(c.g,c.b));
   c+=((c-l)*.047+tone*4*l*(1-l)*smoothstep(.025,.21,chroma));
   return half4(c,src.a);
  }
  ENDCG
  Pass {
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert_img
   #pragma fragment finish
   ENDCG
  }
 }
}
