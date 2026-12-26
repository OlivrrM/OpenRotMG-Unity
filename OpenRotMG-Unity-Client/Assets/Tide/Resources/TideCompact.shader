Shader "Tide/Compact" {
 Properties {
  _MainTex ("Atlas",2D)="white" {}
  _MiniMap ("Minimap",2D)="black" {}
 }
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" }
  Cull Off Lighting Off ZWrite On ZTest LEqual
  Blend SrcAlpha OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma target 2.0
   #pragma only_renderers gles gles3 d3d11
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex, _MiniMap;
   float4 _MainTex_TexelSize;
   float _StageEdge;
   float4 _SpriteOptions;
   struct Input { float4 pos:POSITION; float2 uv:TEXCOORD0; float2 mode:TEXCOORD1; float2 origin:TEXCOORD2; float2 span:TEXCOORD3; fixed4 tint:COLOR; };
   struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 screen:TEXCOORD1; float4 frame:TEXCOORD2; fixed4 tint:COLOR; half pulse:TEXCOORD3; };
   Output vert(Input i) {
    Output o;
    o.pos=mul(UNITY_MATRIX_MVP,i.pos);
    o.uv=i.uv;
    o.screen=float4(i.pos.x,360-i.pos.y,i.mode);
    // Portrait touch controls sit below the clipped playfield.
    if(i.pos.z==-4.0) o.screen.y=180;
    // Flash uses a ten-step additive red transform before outlining.
    half critical=step(i.mode.x,-12.0);
    o.screen.z+=16*critical;
    o.pulse=critical*floor(abs(sin(_Time.y*5))*10)*(12.8/255.0);
    o.frame=float4(i.origin,i.span);o.tint=i.tint;return o;
   }
   fixed4 sampleCell(float2 q,float4 f) {
    float2 valid=min(q,f.zw-1-q);
    fixed4 tex=tex2D(_MainTex,(f.xy+q+.5)*_MainTex_TexelSize.xy);
    tex.a*=step(0,min(valid.x,valid.y));
    return tex;
   }
   fixed4 frag(Output i):SV_Target {
    float2 edge=float2(320-_StageEdge,180)-abs(i.screen.xy-float2(320,180));
    clip(min(edge.x,edge.y));
    float2 uv=i.uv;
    float mode=i.screen.z;
    fixed4 body=i.tint;
    if(mode< -4.5) {
     float2 gap=abs(uv)-i.frame.zw;
     float d=length(max(0,gap));
     float tail=uv.y-i.frame.w;
     float tip=max(abs(uv.x-i.frame.x)+.66*tail-9,tail-13.75);
     if(i.screen.w>.5) d=min(d,max(tip,-tail));
     body=fixed4(0,0,0,.38*saturate(1-d/9)*body.a);
    } else if(mode< -1.5) {
     float2 lo=floor(uv-i.screen.w),hi=floor(uv+i.screen.w);
     fixed4 pixel=sampleCell(floor(uv),i.frame);
     pixel.rgb=saturate(pixel.rgb+half3(1,-1,-1)*i.pulse);
     fixed a=max(sampleCell(lo,i.frame).a,sampleCell(hi,i.frame).a);
     a=max(a,max(sampleCell(float2(lo.x,hi.y),i.frame).a,sampleCell(float2(hi.x,lo.y),i.frame).a));
     if(mode< -2.5) a*=1-_SpriteOptions.x;
     body*=pixel.a>.001?pixel:fixed4(0,0,0,a);
    } else if(mode>4.5&&mode<5.5) {
     float2 delta=uv*2-1;
     half k=saturate(1-dot(delta,delta));
     body.a*=k*k;
    } else if(mode>6.5&&mode<7.5) {
     body=tex2D(_MiniMap,uv);
    } else {
     if(mode>15.5) {
      float2 mask=floor(float2(mode-16,i.screen.w))+.5;
      body.a*=tex2D(_MainTex,mask*_MainTex_TexelSize.xy).a;
     } else if(mode>7.5) {
      float2 local=(uv*_MainTex_TexelSize.zw-i.frame.xy)/8;
      uv=(i.frame.xy+floor(frac(local+float2(mode-8,i.screen.w))*8)+.5)*_MainTex_TexelSize.xy;
     }
     if(mode<5.5||mode>7.5) uv=(floor(uv*_MainTex_TexelSize.zw)+.5)*_MainTex_TexelSize.xy;
     fixed4 ink=tex2D(_MainTex,uv);
     if(mode>=-.5) body.rgb*=ink.rgb;
     body.rgb=saturate(body.rgb+half3(1,-1,-1)*i.pulse);
     body.a*=ink.a;
    }
    clip(body.a-.001);return body;
   }
   ENDCG
  }
 }
}
