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
   #pragma multi_compile __ TIDE_FLOOR TIDE_CAST
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   sampler2D _MiniMap;
   sampler2D _Surface,_Terrain,_Ripples;
   float _MaterialScale;
   float4 _Basis,_Center,_Sun;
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
   float2 worldAt(float2 p) {
    float2 v=p-_Center.zw;
    return _Center.xy+float2(dot(v,_Basis.xy),dot(v,_Basis.zw));
   }
   half4 swell(float2 w) {
    float t=_Time.y;
    half4 a=tex2Dlod(_Ripples,float4(w*.117+float2(.012,-.018)*t,0,0));
    half4 b=tex2Dlod(_Ripples,float4(w.yx*float2(.25,.39)+float2(-.021,.009)*t,0,0));
    return a*.66+b*.34;
   }
   fixed4 projected(Output i) {
    float2 w=worldAt(i.screen.xy);
    half4 terrain=tex2Dlod(_Terrain,float4((floor(w)+.5)/64,0,0));
    bool mirror=i.screen.z< -6.5;
    if(mirror) clip(terrain.r-.5);
    float height=i.screen.w;
    half4 waves=swell(w*float2(1,1.7));
    float2 warp=(waves.xy-.5)*min(1,height*4);
    float2 tex=i.uv;
    half valid=1;
    if(i.frame.z>.5) {
     tex+=mirror?warp*1.6:float2(0,0);
     float2 within=saturate(min(tex,i.frame.zw-tex)*2);
     valid=within.x*within.y;
     tex=(i.frame.xy+clamp(tex,.5,i.frame.zw-.5))*_MainTex_TexelSize.xy;
    } else if(mirror) tex+=warp*_MainTex_TexelSize.xy;
    half4 ink=tex2Dlod(_MainTex,float4(tex,0,0))*i.tint;
    half shade=ink.a*valid;
    if(!mirror) {
     shade*=saturate(1-.38*height)*(1-.54*terrain.r);
     clip(shade-.003);
     return fixed4(.045,.073,.13,shade);
    }
    half shore=tex2Dlod(_Terrain,float4(w/64,0,0)).r;
    shade*=saturate(1.1-.45*height)*(.75+.43*waves.z)*smoothstep(.47,.87,shore);
    clip(shade-.003);
    return fixed4(ink.rgb*half3(.74,.87,.97)+half3(.02,.07,.11),shade);
   }
   fixed4 frag(Output i):SV_Target {
    float2 edge=float2(320-_StageEdge,180)-abs(i.screen.xy-float2(320,180));
    clip(min(edge.x,edge.y));
    float2 p=floor(i.screen.xy);
    float mode=i.screen.z;
    float2 uv=i.uv;
    #if defined(TIDE_CAST)
    return projected(i);
    #else
    #if !defined(TIDE_FLOOR)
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
     // Returning here avoids merging the outline coverage branches with the scrolling-tile path.
     half4 material=tex2Dlod(_Surface,float4(tex.x,tex.y*_MaterialScale,0,0));
     half rimLight=dot(material.xy*2-1,half2(-_Sun.x,_Sun.y));
     body.rgb*=1+rimLight*.27+illuminate(p,_Lamp)*half3(1,.76,.36)
               +illuminate(p,_Beacon)*half3(.25,.8,1)+illuminate(p,_Fire)*half3(1,.46,.13);
     body.rgb+=(1-material.b)*(.05+.16*material.a)*saturate(.32+rimLight);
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
    #endif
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
    // The original sprites use nearest sampling. Only the glyph masks use linear filtering.
    if(mode<5.5) uv=(floor(uv*_MainTex_TexelSize.zw)+.5)*_MainTex_TexelSize.xy;
    fixed4 c=tex2Dlod(_MainTex,float4(uv,0,0))*i.tint;
    clip(c.a-.001);
    if(mode<-.5) c.rgb=i.tint.rgb;
    if(mode<.5 || mode>5.5 || _Lit<.5) return c;
    half key=illuminate(p,_Lamp);
    half fill=illuminate(p,_Beacon);
    half spark=illuminate(p,_Fire);
    #if defined(TIDE_FLOOR)
    float2 w=worldAt(i.screen.xy);
    half3 terrain=tex2Dlod(_Terrain,float4((floor(w)+.5)/64,0,0)).rgb;
    #endif
    half4 mat=tex2Dlod(_Surface,float4(uv.x,uv.y*_MaterialScale,0,0));
    half2 slope=mat.rg*2-1;
    half gloss=1-mat.b;
    half ridge=dot(slope,mode>3.5?half2(-_Sun.x,_Sun.y):half2(-.69,.46));
    half3 specular=lerp(half3(.12,.15,.18),c.rgb,mat.a);
    half3 light=1+key*half3(1,.76,.36)+fill*half3(.25,.8,1)+spark*half3(1,.46,.13);
    c.rgb=c.rgb*(light+ridge*.27)+specular*gloss*gloss*saturate(.32+ridge);
    #if defined(TIDE_FLOOR)
    if(mode<2.5 && terrain.g>.5) {
     half4 flow=swell(w*.69);
     half4 crust=swell(w*1.23+flow.xy*.42);
     half cracks=1-smoothstep(.01,.085,abs(flow.a+.24*crust.b-.61));
     half heat=saturate(flow.b*.92+cracks*.5+crust.r*.21);
     half3 coal=lerp(half3(.32,.055,.018),half3(1,.28,.018),smoothstep(.32,.63,heat));
     c.rgb=lerp(c.rgb,coal+half3(.62,.62,.22)*smoothstep(.63,1,heat),.79);
    } else if(mode<2.5 && terrain.r>.5) {
     half4 waves=swell(w*float2(1,1.7));
     half4 bed=tex2Dlod(_Terrain,float4(w/64,0,0));
     half depth=bed.b;
     half foam=(1-bed.r)*(.52+.48*waves.g);
     half2 n=waves.xy-.5;
     half sky=saturate(.51+1.38*n.y-.68*n.x);
     half sun=pow(saturate(1-14*dot(n-half2(.16,-.21),n-half2(.16,-.21))),14);
     half caustic=1-smoothstep(0,.047,abs(waves.w+waves.z*.35-.69));
     half3 water=lerp(half3(.08,.69,.65),half3(.025,.26,.45),depth);
     c.rgb=lerp(c.rgb,water,.62)*(.86+.22*waves.z);
     c.rgb+=sky*sky*half3(.14,.18,.22)+sun*half3(.54,.49,.33)+caustic*(1-depth)*.20+foam*.38;
    }
    #endif
    return c;
    #endif
   }
   ENDCG
  }
 }
}
