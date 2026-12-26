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
   sampler2D _Surface,_Terrain,_Bank,_Ripples,_Wake;
   float _MaterialScale;
   float4 _Basis,_Center,_Sun;
   float4 _MainTex_TexelSize;
   float4 _Lamp, _Beacon, _Fire;
   float _Lit, _StageEdge;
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
   // Sample the moving fields at the centres of the original 8x8 tile texels.
   // This grid turns and zooms with the map, independently of display resolution.
   float2 artPixel(float2 w) {
    return (floor(w*8)+.5)*.125;
   }
   half4 swell(float2 w) {
    float t=_Time.y*.48;
    half4 a=tex2Dlod(_Ripples,float4(w*.117+float2(.012,-.018)*t,0,0));
    half4 b=tex2Dlod(_Ripples,float4(w.yx*float2(.25,.39)+float2(-.021,.009)*t,0,0));
    return a*.66+b*.34;
   }
   half3 wakeAt(float2 w) {
    return tex2Dlod(_Wake,float4(w/32,0,0)).rgb-.50196;
   }
   // Each wake alpha contains four 2-bit highlights. Read the centre of
   // the sample so neighbouring packed values never interpolate together.
   half splashAt(float2 w) {
    float2 cell=floor(w*4);
    float2 subPixel=floor(w*8)-cell*2;
    float shift=dot(subPixel,float2(2,4));
    float bits=floor(tex2Dlod(_Wake,float4((cell+.5)/128,0,0)).a*255+.5);
    float level=fmod(floor(bits*exp2(-shift)),4);
    float2 dist=abs(floor(w)-floor(_Center.xy));
    return max(dist.x,dist.y)<15 ? level : 0;
   }
   half4 ripplesAt(float2 w,half3 wake) {
    half4 waves=swell(w*float2(.82,1.26));
    waves.xy+=wake.xy*.86;
    waves.z+=wake.z*.48;
    return waves;
   }
   fixed4 projected(Output i) {
    float2 w=worldAt(i.screen.xy);
    half4 terrain=tex2Dlod(_Terrain,float4((floor(w)+.5)/128,0,0));
    bool mirror=i.screen.z< -6.5;
    if(mirror) clip(min(terrain.r,terrain.a)-.5);
    float height=i.screen.w;
    float2 grid=artPixel(w);
    half4 waves=ripplesAt(grid,wakeAt(grid));
    float2 warp=(waves.xy-.5)*min(1,height*4);
    float2 tex=i.uv;
    half valid=1;
    if(i.frame.z>.5) {
     if(mirror) tex+=warp*(.63+height*.33);
     float2 q=floor(tex);
     valid=step(0,min(min(q.x,q.y),min(i.frame.z-1-q.x,i.frame.w-1-q.y)));
     tex=(i.frame.xy+q+.5)*_MainTex_TexelSize.xy;
    } else if(mirror) {
     float2 q=tex*_MainTex_TexelSize.zw+warp*(1+height*.62);
     if(i.frame.z<-.5) q=clamp(q,i.frame.xy+.5,i.frame.xy-i.frame.zw-.5);
     tex=(floor(q)+.5)*_MainTex_TexelSize.xy;
    }
    half4 ink=tex2Dlod(_MainTex,float4(tex,0,0))*i.tint;
    half shade=ink.a*valid;
    if(!mirror) {
     if(i.frame.z>.5) {
      // Filter the silhouette's alpha itself. At grazing angles no sharp
      // duplicate remains under the penumbra, even near the feet.
      half mixAmount=saturate(i.screen.z+6);
      if(mixAmount>.001) {
       float2 d=float2(.57+.72*saturate(height),0);
       float2 a=d+d.yx,b=d-d.yx;
       half core=softCover(i.uv,i.frame);
       half crossTaps=softCover(i.uv+d,i.frame)+softCover(i.uv-d,i.frame)
                     +softCover(i.uv+d.yx,i.frame)+softCover(i.uv-d.yx,i.frame);
       half corners=softCover(i.uv+a,i.frame)+softCover(i.uv-a,i.frame)
                   +softCover(i.uv+b,i.frame)+softCover(i.uv-b,i.frame);
       shade=lerp(shade,(4*core+2*crossTaps+corners)*i.tint.a*.0625,mixAmount);
      }
     }
     // Solid wall sides must not inherit the atlas padding along each seam.
     if(i.frame.z<-.5) shade=i.tint.a;
     shade*=saturate(1-.34*height)*(1-.54*terrain.r);
     clip(shade-.003);
     return fixed4(.045,.073,.13,shade);
    }
    half shore=tex2Dlod(_Terrain,float4(w/128,0,0)).a;
    half attenuation=i.frame.z<-.5?1-smoothstep(.04,1.42,height):1-smoothstep(.23,1.65,height);
    shade*=attenuation*(.76+.36*waves.z)*smoothstep(.47,.87,shore);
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
     float tip=max(abs(uv.x-i.frame.x)+.66*tail-9,tail-13.75);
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
      if(mode< -2.5) { rim*=1-_SpriteOptions.x; glow*=1-_SpriteOptions.y; }
      half alpha=max(rim,glow*.145)*i.tint.a;
      clip(alpha-.003);
      return fixed4(mode< -3.5 ? (1-rim):0,0,0,alpha);
     }
     half shade=saturate((f.w*.5-uv.y)/(f.w*.5+12*radius))*(40.0/255.0);
     body.rgb=max(0,saturate(body.rgb+half3(1,-1,-1)*i.pulse)-shade);
     if(mode> -2.5 || _Lit<.5) return body*i.tint;
     #if defined(SHADER_API_XBOX360)
     // Returning here avoids merging the outline coverage branches with the scrolling-tile path.
     half4 material=tex2Dlod(_Surface,float4(tex*float2(1,_MaterialScale),0,0));
     half rimLight=dot(material.xy*2-1,half2(-_Sun.x,_Sun.y));
     body.rgb*=1+rimLight*.36+illuminate(p,_Lamp)*half3(1,.76,.36)
               +illuminate(p,_Beacon)*half3(.25,.8,1)+illuminate(p,_Fire)*half3(1,.46,.13);
     body.rgb+=(1-material.b)*(.05+.33*material.a)*saturate(.32+rimLight*1.4);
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
    #if defined(TIDE_FLOOR)
    float2 w=artPixel(worldAt(i.screen.xy));
    float3 terrain=tex2Dlod(_Terrain,float4((floor(w)+.5)/128,0,0)).rgb;
    #endif
    if(mode>15.5) {
     float2 mask=(floor(float2(mode-16,i.screen.w))+.5)*_MainTex_TexelSize.xy;
     i.tint.a*=tex2Dlod(_MainTex,float4(mask,0,0)).a;
     mode=1;
    } else if(mode>7.5) {
     float2 local=(uv*_MainTex_TexelSize.zw-i.frame.xy)/8;
     #if defined(TIDE_FLOOR)
     if(max(terrain.r,terrain.g)>.5) local=frac(float2(w.x,-w.y));
     #endif
     float2 rawPixel=frac(local+float2(mode-8,i.screen.w))*8;
     float2 samplePixel=floor(rawPixel);
     uv=(i.frame.xy+samplePixel+.5)*_MainTex_TexelSize.xy;
     mode=mode>9.5 ? 2 : 1;
    }
    // The original sprites use nearest sampling. Only the glyph masks use linear filtering.
    if(mode<5.5) uv=(floor(uv*_MainTex_TexelSize.zw)+.5)*_MainTex_TexelSize.xy;
    fixed4 c=tex2Dlod(_MainTex,float4(uv,0,0))*i.tint;
    clip(c.a-.001);
    if(mode<-.5) c.rgb=i.tint.rgb;
    #if !defined(TIDE_FLOOR)
    c.rgb=saturate(c.rgb+half3(1,-1,-1)*i.pulse);
    #endif
    if(mode<.5 || mode>5.5 || _Lit<.5) return c;
    half key=illuminate(p,_Lamp);
    half fill=illuminate(p,_Beacon);
    half spark=illuminate(p,_Fire);
    half4 mat=tex2Dlod(_Surface,float4(uv*float2(1,_MaterialScale),0,0));
    half2 slope=mat.rg*2-1;
    half gloss=1-mat.b;
    half ridge=dot(slope,mode>3.5?half2(-_Sun.x,_Sun.y):half2(-.69,.46));
    half3 specular=lerp(half3(.12,.15,.18),c.rgb,mat.a);
    half3 light=1+key*half3(1,.76,.36)+fill*half3(.25,.8,1)+spark*half3(1,.46,.13);
    half sheen=smoothstep(.07,.64,ridge+.22*gloss);
    c.rgb=c.rgb*(light+ridge*.36)+specular*gloss*gloss*saturate(.32+ridge);
    c.rgb+=half3(.24,.21,.16)*mat.a*gloss*sheen;
    #if defined(TIDE_FLOOR)
    if(mode>2.5) return c;
    half4 bed=tex2Dlod(_Terrain,float4(w/128,0,0));
    half4 bank=tex2Dlod(_Bank,float4(w/128,0,0));
    half3 sand=bank.rgb/max(.01,bank.a);
    // Use the same edge colour on both sides of the tile boundary. Masked
    // neighbours contribute their ground colour through the linear bank texture.
    // At a shore the blue channel is premultiplied by liquid coverage.
    // Decode it before shading dry pixels so only the vats tint their banks.
    // Keep the material selectors at full precision for the GLES3 compiler.
    float solution=terrain.r>.5 ? terrain.b : bed.b/max(.001,bed.r);
    float vat=step(.001,bed.r)*step(.46,abs(solution-.5));
    float3 neon=lerp(float3(.39,1,.075),float3(.03,.68,1),step(.5,solution));
    half lavaCoverage=saturate(bed.g);
    half3 rim=lerp(sand,half3(.82,.225,.056),.42);
    if(terrain.g>.5) {
     // Dark plates cool against the banks. Small hot seams move with the flow.
     half3 wake=wakeAt(w);
     half4 flow=swell(w*.63+wake.xy*.28);
     half4 crust=swell(w*1.13+flow.xy*.36);
     half cracks=1-smoothstep(.012,.09,abs(flow.a+.23*crust.b-.61));
     half heat=saturate(flow.b*.69+crust.r*.21+cracks*.37-.49*bank.a+wake.z*.60);
     half3 coal=lerp(half3(.30,.075,.047),half3(.97,.29,.046),smoothstep(.17,.58,heat));
     coal+=half3(.18,.47,.13)*smoothstep(.57,.98,heat);
     half3 molten=lerp(c.rgb,coal,.70);
     half inside=smoothstep(.48,.94,lavaCoverage);
     c.rgb=lerp(rim,molten+half3(.068,.045,.014)*heat,inside);
    } else if(terrain.r>.5) {
     // Let wakes and foam dissipate across the last few wet pixels.
     // Keep the underlying liquid mask discrete for mirror clipping.
     half wet=smoothstep(.43,.86,bed.r);
     half3 wake=wakeAt(w)*wet;
     half4 waves=ripplesAt(w,wake);
     half depth=bed.b;
     half2 n=waves.xy-.5;
     half sky=saturate(.50+1.15*n.y-.55*n.x);
     half2 glint=n-half2(.16,-.21);
     // Concentrate the glints along a broad sun path in world space.
     half ray=1-smoothstep(.1,3.9,abs(dot(w-_Center.xy,float2(.84,-.54))));
     half sun=1-smoothstep(.0015,.022,dot(glint,glint));
     half caustic=1-smoothstep(.008,.08,abs(waves.w+waves.z*.35-.69));
     half3 water=lerp(half3(.13,.65,.63),half3(.055,.245,.47),depth);
     water=lerp(c.rgb,water,.48)*(.88+.18*waves.z);
     water+=sky*sky*half3(.075,.11,.14)+sun*half3(.23,.216,.16)+caustic*(1-depth)*.105;
     half runup=sin(8*bank.a-1.34*_Time.y+waves.g*1.45+.65*sin(dot(w,float2(1.15,.86))+.52*_Time.y));
     half foam=smoothstep(.39,.99,runup)*smoothstep(.025,.29,bank.a)*wet;
     water+=half3(.44,.37,.225)*ray*ray*(.13+.87*sun);
     half crest=smoothstep(.016,.18,length(wake.xy)+abs(wake.z)*.44);
     water+=half3(.13,.21,.24)*crest+clamp(wake.z*1.7,-.14,.12);
     half splash=splashAt(w);
     water=lerp(water,half3(.84,.975,1),splash*(.06+.04*splash)*wet);
     if(vat>.5) {
      // Slow eddies and effervescent beads are locked to the 8x8 art grid.
      half swirl=smoothstep(.23,.84,waves.z+.29*(waves.w-.5));
      half streak=1-smoothstep(.025,.095,abs(waves.w+.28*waves.z-.61));
      half3 fluid=neon*(.49+.32*swirl+.15*streak+.14*bank.a);
      // Chemical vats emit light but have no reflected sky, sun path or scenery.
      water=c.rgb*.23+fluid+half3(.115,.142,.098)*streak*swirl;

      // A dome grows, ruptures and dissolves on the same texel grid as
      // the eddies. Its broken rim stays in the liquid and turns with it.
      float2 cell=floor(w/1.5);
      float2 hash=frac(cell*float2(.3183,.3679)+cell.yx*float2(.741,.163));
      float seed=frac(dot(hash,hash.yx+float2(5.19,9.23)));
      float age=frac(_Time.y*.2+seed)*5;
      if(age<1.32) {
       float2 delta=w-1.5*cell-(.52+.46*hash);
       float radius=.225+.103*frac(seed*31);
       float rise=smoothstep(0,.87,age);
       float burst=saturate((age-.85)/.47);
       float dist=length(delta);
       float edgeDist=dist-radius*(.24+.76*rise)-.21*burst;
       float rimLight=1-smoothstep(.015,.092,abs(edgeDist));
       float dome=(1-smoothstep(-.06,.04,edgeDist))*(1-smoothstep(.83,.92,age));
       float glint=1-smoothstep(.042,.116,length(delta+float2(.094,.108)*rise));
       float gleam=saturate(.32-1.95*delta.y-1.23*delta.x);
       float fleck=step(.44,frac(dot(floor(delta*8),float2(.274,.421))+seed));
       float ring=rimLight*lerp(1,fleck,saturate(burst*3));
       float life=smoothstep(0,.32,age)*(1-smoothstep(.89,1.32,age));
       half3 film=water*(1-.26*dome-.17*ring);
       film+=lerp(neon,half3(1,1,1),.68)*(.39*glint*dome+ring*(.30*gleam+.24*burst));
       water=lerp(water,film,life*wet);
      }
     }
     half3 edge=lerp(sand,lerp(half3(.21,.57,.69),neon,vat),bed.r*.76);
     c.rgb=lerp(water,edge,smoothstep(.02,.52,bank.a))+foam*half3(.16,.20,.19);
    } else {
     // Restrict the tint to the original bilinear shoreline. No water on dry tiles.
     half wash=sin(12*(1-bed.r)-1.34*_Time.y+1.2);
     half fade=smoothstep(0,.5,bed.r);
     half3 beach=lerp(c.rgb,sand,fade*fade);
     c.rgb=lerp(beach,lerp(half3(.21,.57,.69),neon,vat),.38*fade*(1+.25*wash*(1-fade)));
     c.rgb+=neon*(.18*vat*fade);
     half warmth=smoothstep(.015,.5,lavaCoverage);
     c.rgb=lerp(c.rgb+half3(.095,.029,.006)*warmth,rim,warmth);
    }
    c.rgb*=1-.25*smoothstep(.025,.74,bed.a-bed.r);
    #endif
    return c;
    #endif
   }
   ENDCG
  }
 }
}
