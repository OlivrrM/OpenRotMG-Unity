Shader "Tide/Finish" {
 Properties { _MainTex ("Frame",2D)="white" {} _Lights ("Highlights",2D)="black" {} }
 SubShader {
  Cull Off ZWrite Off ZTest Always
  CGINCLUDE
  #include "UnityCG.cginc"
  sampler2D _MainTex, _Lights;
  float4 _Bounds, _Style, _MainTex_TexelSize;
  half field(float2 uv) {
   float2 d=min(uv-_Bounds.xy,_Bounds.zw-uv);
   return step(0,min(d.x,d.y));
  }
  half3 lightAt(float2 uv) {
   half3 c=tex2D(_MainTex,uv).rgb;
   half bright=max(c.r,max(c.g,c.b));
   half chroma=bright-min(c.r,min(c.g,c.b));
   // Exclude white lettering and the neutral stone floor.
   return c*(field(uv)*smoothstep(.76,.99,bright)*smoothstep(.11,.48,chroma));
  }
  fixed4 highlights(v2f_img i):SV_Target {
   float2 d=_MainTex_TexelSize.xy;
   return half4(.25*(lightAt(i.uv+d)+lightAt(i.uv-d)+lightAt(i.uv+float2(d.x,-d.y))+lightAt(i.uv+float2(-d.x,d.y))),1);
  }
  fixed4 finish(v2f_img i):SV_Target {
   float2 uv=i.uv, d=_Style.zw;
   fixed4 src=tex2D(_MainTex,uv);
   if(field(uv)<.5) return src;
   half3 c=src.rgb;
   half l=dot(c,half3(.26,.63,.11));
   half3 tone=lerp(half3(-.029,.002,.052),half3(.052,.016,-.032),l);
   half chroma=max(c.r,max(c.g,c.b))-min(c.r,min(c.g,c.b));
   c+=_Style.y*((c-l)*.047+tone*4*l*(1-l)*smoothstep(.025,.21,chroma));
   half3 glow=tex2D(_Lights,uv).rgb*2;
   glow+=tex2D(_Lights,uv+d).rgb+tex2D(_Lights,uv-d).rgb;
   d.y=-d.y;
   glow+=tex2D(_Lights,uv+d).rgb+tex2D(_Lights,uv-d).rgb;
   c+=(1-c)*glow*(_Style.x*.048)*smoothstep(.02,.19,l);
   return half4(c,src.a);
  }
  ENDCG
  Pass {
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert_img
   #pragma fragment highlights
   ENDCG
  }
  Pass {
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert_img
   #pragma fragment finish
   ENDCG
  }
 }
}
