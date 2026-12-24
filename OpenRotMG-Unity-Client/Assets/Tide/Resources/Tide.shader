Shader "Tide/Coast" {
 Properties {
  _MainTex ("Atlas", 2D) = "white" {}
  _MiniMap ("Minimap", 2D) = "black" {}
 }
 SubShader {
  Tags { "Queue"="Transparent" "RenderType"="Transparent" }
  Cull Off Lighting Off ZWrite On ZTest LEqual
  Blend SrcAlpha OneMinusSrcAlpha
  Pass {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   sampler2D _MiniMap;
   float4 _MainTex_TexelSize;
   float4 _Lamp, _Beacon, _Fire;
   float _Lit, _StageEdge;
   struct Input { float4 pos:POSITION; float2 uv:TEXCOORD0; float2 mode:TEXCOORD1; float2 origin:TEXCOORD2; float2 span:TEXCOORD3; fixed4 tint:COLOR; };
   struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 screen:TEXCOORD1; float4 frame:TEXCOORD2; fixed4 tint:COLOR; };
   Output vert(Input i) {
    Output o;
    o.pos=mul(UNITY_MATRIX_MVP,i.pos);
    o.uv=i.uv;
    o.screen=float4(i.pos.x,360-i.pos.y,i.mode);
    o.frame=float4(i.origin,i.span);
    o.tint=i.tint;
    return o;
   }
   half illuminate(float2 p,float4 light) {
    float2 delta=(p-light.xy)*light.z;
    half d=saturate(1-dot(delta,delta));
    return d*d*light.w;
   }
   // A square dilation of the bound frame. Never sample across an atlas border.
   half cover(float2 pt,float4 frame) {
    float2 q=floor(pt);
    float2 edge=min(q,frame.zw-1-q);
    float2 coord=(frame.xy+q+.5)*_MainTex_TexelSize.xy;
    return step(0,min(edge.x,edge.y))*tex2Dlod(_MainTex,float4(coord,0,0)).a;
   }
   half softCover(float2 pt,float4 frame) {
    float2 inside=clamp(pt,.5,frame.zw-.5);
    float2 weight=saturate(1-abs(inside-pt));
    return weight.x*weight.y*tex2Dlod(_MainTex,float4((frame.xy+inside)*_MainTex_TexelSize.xy,0,0)).a;
   }
   fixed4 frag(Output i):SV_Target {
    float2 edge=float2(320-_StageEdge,180)-abs(i.screen.xy-float2(320,180));
    clip(min(edge.x,edge.y));
    float2 p=floor(i.screen.xy);
    float mode=i.screen.z;
    float2 uv=i.uv;
    if(mode< -4.5) {
     float2 q=abs(uv)-i.frame.zw;
     float d=length(max(q+4,0))-4;
     float tail=uv.y-i.frame.w;
     float tip=max(abs(uv.x)+.67*tail-8,tail-12);
     if(i.screen.w>.5) d=min(d,max(tip,-tail));
     float alpha=.53*(1-smoothstep(-5,12,d));
     clip(alpha-.003);
     return fixed4(0,0,0,alpha*i.tint.a);
    }
    if(mode< -1.5) {
     float4 f=i.frame;
     float2 q=floor(uv);
     float2 edge=min(q,f.zw-1-q);
     float2 tex=(f.xy+q+.5)*_MainTex_TexelSize.xy;
     fixed4 body=tex2Dlod(_MainTex,float4(tex,0,0));
     body.a*=step(0,min(edge.x,edge.y));
     float radius=i.screen.w;
     if(body.a<.001) {
      #if defined(SHADER_API_XBOX360)
      // In one half-texel radius every touched texel is a corner sample.
      // Share coordinate and border arithmetic between the four fetches.
      float2 lo=floor(uv-radius), hi=floor(uv+radius);
      float2 validLo=step(0,lo)*step(lo,f.zw-1);
      float2 validHi=step(0,hi)*step(hi,f.zw-1);
      float4 xy=(f.xyxy+float4(lo,hi)+.5)*_MainTex_TexelSize.xyxy;
      half4 taps=half4(tex2Dlod(_MainTex,float4(xy.xy,0,0)).a,
                       tex2Dlod(_MainTex,float4(xy.zy,0,0)).a,
                       tex2Dlod(_MainTex,float4(xy.xw,0,0)).a,
                       tex2Dlod(_MainTex,float4(xy.zw,0,0)).a);
      taps*=float4(validLo.x,validHi.x,validLo.x,validHi.x)*float4(validLo.yy,validHi.yy);
      half rim=max(max(taps.x,taps.y),max(taps.z,taps.w));
      float2 inset=clamp(uv,1,f.zw-1);
      float2 glowTex=(f.xy+inset)*_MainTex_TexelSize.xy;
      half glow=tex2Dlod(_MainTex,float4(glowTex,0,0)).a * saturate(3-length(inset-uv)/max(.45,radius*2));
      #else
      float2 dx=float2(radius,0),dy=dx.yx;
      half rim=max(max(cover(uv+dx,f),cover(uv-dx,f)),max(cover(uv+dy,f),cover(uv-dy,f)));
      rim=max(rim,max(cover(uv+dx+dy,f),cover(uv+dx-dy,f)));
      rim=max(rim,max(cover(uv-dx+dy,f),cover(uv-dx-dy,f)));
      // A separate, bilinear halo leaves the one-pixel stroke perfectly square.
      float2 blur=max(.4,radius*3)*float2(1,1);
      half glow=softCover(uv+blur,f)+softCover(uv-blur,f);
      blur.y=-blur.y;
      glow+=softCover(uv+blur,f)+softCover(uv-blur,f);
      #endif
      half alpha=max(rim,glow*.145)*i.tint.a;
      clip(alpha-.003);
      return fixed4(mode< -3.5 ? (1-rim):0,0,0,alpha);
     }
     half shade=saturate((f.w*.5-uv.y)/(f.w*.5+12*radius))*(40.0/255.0);
     body.rgb=max(0,body.rgb-shade);
     if(mode> -2.5 || _Lit<.5) return body*i.tint;
     #if defined(SHADER_API_XBOX360)
     body.rgb*=half3(.53,.63,.86)+illuminate(p,_Lamp)*half3(.70,.55,.26)
               +illuminate(p,_Beacon)*half3(.21,.59,.54)+illuminate(p,_Fire)*half3(.77,.42,.12);
     return body*i.tint;
     #else
     uv=tex;
     mode=4;
     #endif
    }
    if(mode>4.5 && mode<5.5) {
     float2 q=uv*2-1;
     float alpha=saturate(1-dot(q,q));
     clip(alpha-.005);
     return fixed4(i.tint.rgb,i.tint.a*alpha*alpha);
    }
    if(mode>6.5 && mode<7.5) return tex2Dlod(_MiniMap,float4(uv,0,0));
    if(mode>15.5) {
     float2 mask=(floor(float2(mode-16,i.screen.w))+.5)*_MainTex_TexelSize.xy;
     i.tint.a*=tex2Dlod(_MainTex,float4(mask,0,0)).a;
     mode=1;
    } else if(mode>7.5) {
     float2 local=(uv*_MainTex_TexelSize.zw-i.frame.xy)/8;
     float2 samplePixel=floor(frac(local+float2(mode-8,i.screen.w))*8);
     uv=(i.frame.xy+samplePixel+.5)*_MainTex_TexelSize.xy;
     mode=mode>9.5 ? 2 : 1;
    }
    float wave=sin(p.y*.71+_Time.y*2.1+sin(.073*p.x));
    if(mode>2.5 && mode<3.5) {
     // Keep reflections within their atlas frame at the edges of the ripple.
     half fade=saturate(1-abs(i.screen.w));
     uv.x+=wave*1.45*fade*_MainTex_TexelSize.x;
     i.tint.a*=.76+.24*wave;
    }
    // The original sprites use nearest sampling. Only the glyph masks use linear filtering.
    if(mode<5.5) uv=(floor(uv*_MainTex_TexelSize.zw)+.5)*_MainTex_TexelSize.xy;
    fixed4 c=tex2Dlod(_MainTex,float4(uv,0,0))*i.tint;
    clip(c.a-.001);
    if(mode<-.5) c.rgb=i.tint.rgb;
    if(mode<.5 || mode>5.5 || _Lit<.5) return c;
    half key=illuminate(p,_Lamp);
    half fill=illuminate(p,_Beacon);
    half spark=illuminate(p,_Fire);
    half3 light=half3(.53,.63,.86)+key*half3(.70,.55,.26)+fill*half3(.21,.59,.54)+spark*half3(.77,.42,.12);
    if(mode>1.5 && mode<2.5) {
     half spec=pow(saturate(.52*wave+.48*sin(.12*p.x+.4*p.y+_Time.y*1.4)),5);
     c.rgb+=half3(.17,.49,.56)*spec;
    } else if(mode>3.5) {
     float2 stepSize=_MainTex_TexelSize.xy;
     half top=tex2Dlod(_MainTex,float4(uv+float2(0,stepSize.y),0,0)).a;
     half side=tex2Dlod(_MainTex,float4(uv-float2(stepSize.x,0),0,0)).a;
     c.rgb+=half3(.45,.32,.17)*saturate(1-.65*top-.35*side);
    }
    c.rgb*=light;
    return c;
   }
   ENDCG
  }
 }
}
