/* Liquid glass renderer for the MayBi first-run prototype.
   One WebGL2 canvas: wallpaper + windows -> blurred copy -> every glass shape of the desktop as one liquid field. */
(function (root) {
'use strict';
const MAX = 34;
const VS = `#version 300 es
in vec2 a; out vec2 v; void main(){ v = a*.5+.5; gl_Position = vec4(a,0.,1.); }`;

const NOISE = `
float h1(float n){ return fract(sin(n*127.1)*43758.5453); }
float h2(vec2 p){ return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453); }
float n1(float x){ float i=floor(x), f=fract(x); f=f*f*(3.-2.*f); return mix(h1(i),h1(i+1.),f); }
float f1(float x){ return n1(x)*.55+n1(x*2.1+7.)*.28+n1(x*4.3+3.)*.17; }
`;

/* ---------- pass 1: wallpaper, weather, app windows ---------- */
const FS_BG = `#version 300 es
precision highp float; in vec2 v; out vec4 o;
uniform vec2 uRes; uniform float uT, uIm;
uniform sampler2D sky,wa,wb,ic;
uniform vec4 uFx; uniform float uFxKind;           // amount
uniform vec4 uWin[2]; uniform vec3 uWinS[2];       // box ; radius,alpha,focus
uniform vec4 uIco; uniform float uIcoA;            // desktop icons: left, top, width, height
${NOISE}
vec2 cover(vec2 p){ float ar=uRes.x/uRes.y; vec2 s = ar>uIm ? vec2(1.,uIm/ar) : vec2(ar/uIm,1.); return (p-.5)*s+.5; }
/* weather, in 720-high units */
vec3 weather(vec3 c, vec2 p){
  float a=uFx.x; if(a<.004) return c; float k=uFxKind;
  if(k<.5){ // snow
    for(int i=0;i<6;i++){ float z=float(i), s=34.+z*21.; vec2 q=p; q.y-=uT*(20.+z*17.); q.x+=sin(uT*.6+z*2.+q.y*.008)*(9.+z*3.); vec2 g=floor(q/s), f=fract(q/s)-.5;
      float r=h2(g+z*17.); vec2 of=vec2(h2(g+z*5.)-.5,h2(g+z*9.+2.)-.5)*.62; float rad=(.9+z*.62)*(.55+r*.7)/s; float d=length(f-of);
      c=mix(c,vec3(.97,.98,1.),smoothstep(rad,rad*(.25+.05*z),d)*step(r,.62)*a*(.42+.09*z)); }
  } else if(k<1.5){ // rain
    c*=1.-.16*a;
    for(int i=0;i<4;i++){ float z=float(i); vec2 s=vec2(15.+z*11.,150.+z*70.); vec2 q=p; q.x+=q.y*.09; float col=floor(q.x/s.x); q.y-=uT*(620.+z*240.)+h1(col+z*31.)*900.; vec2 g=vec2(col,floor(q.y/s.y)), f=vec2(fract(q.x/s.x),fract(q.y/s.y));
      float r=h2(g+z*13.); float w=(.8+z*.35)/s.x; float ln=smoothstep(w,0.,abs(f.x-.2-.6*r))*smoothstep(.30,.72,f.y)*smoothstep(.78,.74,f.y); c+=vec3(.74,.85,1.)*ln*step(r,.5)*a*(.20+.07*z); }
  } else if(k<3.5){ // petals, leaves
    bool leaf=k>2.5;
    for(int i=0;i<5;i++){ float z=float(i), s=92.+z*34.; vec2 q=p; q.y-=uT*(24.+z*13.); q.x-=uT*(13.+z*5.)+sin(uT*.8+z*1.7+q.y*.011)*15.; vec2 g=floor(q/s), f=(fract(q/s)-.5)*s;
      float r=h2(g+z*7.); if(r>.46) continue; vec2 of=(vec2(h2(g+z*3.),h2(g+z*4.+1.))-.5)*s*.55; f-=of; float an=uT*(.7+r)+r*30.; float ca=cos(an),sa=sin(an); f=mat2(ca,-sa,sa,ca)*f; float sz=3.4+z*1.25; f/=sz; f.y/=.34+.5*abs(sin(uT*(1.+r)+r*19.));
      float d=leaf ? length(f*vec2(.62,1.)+vec2(0.,.0))+abs(f.y)*.35 : length(f)+.22*abs(f.x)*step(0.,f.x);
      vec3 col=leaf ? mix(vec3(.96,.55,.20),vec3(.82,.26,.16),h2(g+5.)) : mix(vec3(1.,.80,.87),vec3(.98,.60,.74),h2(g+5.));
      col*=.86+.22*smoothstep(-1.,1.,f.y); c=mix(c,col,smoothstep(1.08,.86,d)*a*(.72+.06*z)); }
  } else { // fireflies
    for(int i=0;i<4;i++){ float z=float(i), s=170.+z*46.; vec2 q=p+vec2(z*51.,uT*(5.+z*2.)); vec2 g=floor(q/s), f=(fract(q/s)-.5)*s; float r=h2(g+z*7.); if(r>.62) continue;
      vec2 of=(vec2(h2(g+z*3.),h2(g+z*4.+1.))-.5)*s*.5+vec2(sin(uT*(.5+r)+r*20.),cos(uT*(.4+r*.6)+r*33.))*17.; float d=length(f-of); float bl=pow(.5+.5*sin(uT*(1.1+r)+r*50.),2.);
      c+=vec3(1.,.86,.42)*a*bl*(smoothstep(2.6,.6,d)+.34*exp(-d*.105)*smoothstep(80.,20.,d)); }
  } return c;
}
float sd(vec2 p, vec4 b, float r){ vec2 q=abs(p-b.xy)-b.zw+r; return min(max(q.x,q.y),0.)+length(max(q,0.))-r; }
void main(){
  vec2 uv=vec2(v.x,1.-v.y), p=uv*uRes;
  vec3 c=texture(sky,cover(uv)).rgb;
  if(uIcoA>.01){ vec2 t=(p-uIco.xy)/uIco.zw; if(t.x>0.&&t.x<1.&&t.y>0.&&t.y<1.){ vec4 q=texture(ic,t); c=mix(c,q.rgb,q.a*uIcoA); } }
  c=weather(c,p);
  for(int i=0;i<2;i++){ vec4 b=uWin[i]; vec3 s=uWinS[i]; if(s.y<.01) continue;
    float sh=sd(p-vec2(0.,14.),b,s.x+8.); c*=1.-.42*s.y*exp(-max(sh,0.)*.055);
    float d=sd(p,b,s.x); if(d<1.){ vec2 t=(p-b.xy)/(b.zw*2.)+.5; vec3 q=i==0?texture(wa,t).rgb:texture(wb,t).rgb; q=mix(q,vec3(1.),.16*smoothstep(-1.6,-.4,d)); c=mix(c,q,s.y*smoothstep(.7,-.7,d)); } }
  o=vec4(c,1.);
}`;

const FS_BLUR = `#version 300 es
precision mediump float; in vec2 v; out vec4 o; uniform sampler2D s; uniform vec2 d;
void main(){ vec3 c=texture(s,v).rgb*.1964; for(int i=1;i<5;i++){ float k=float(i)*1.9; float w=i==1?.1749:i==2?.1210:i==3?.0650:.0409; c+=(texture(s,v+d*k).rgb+texture(s,v-d*k).rgb)*w; } o=vec4(c,1.); }`;

/* ---------- pass 3: the glass ---------- */
const FS_GL = `#version 300 es
precision highp float; in vec2 v; out vec4 o;
uniform vec2 uRes; uniform float uPixel; uniform sampler2D bg,bl; uniform int uN;
uniform vec4 uBox[${MAX}], uPar[${MAX}], uTint[${MAX}]; uniform float uOwn[${MAX}]; uniform vec3 uFill[${MAX}]; // fill: where the new colour landed, how far it spread
uniform vec4 uThA,uThB; uniform vec4 uMA,uMB;                  // tint rgb+amount ; bright,frost,edge,sat
uniform vec3 uAcc; uniform vec2 uLight; uniform vec2 uGlow; uniform float uDim, uTg, uFlat; // uTg: clock of the glass; uFlat: 1 = economy, solid panels
float sd(vec2 p, vec4 b, float r){ vec2 q=abs(p-b.xy)-b.zw+r; return min(max(q.x,q.y),0.)+length(max(q,0.))-r; }
float smin(float a,float b,float k){ float h=max(k-abs(a-b),0.)/k; return min(a,b)-h*h*k*.25; }
float one(vec2 p,int i){ vec4 q=uPar[i]; float d=sd(p,uBox[i],q.x); return q.z>.02 ? d+q.z*(.62*sin(p.x*.021+uTg*8.5)+.38*sin(p.x*.043-uTg*6.1+1.3))*cos(p.y*.018-uTg*5.) : d; }
float field(vec2 p){ float d=p.y+7.; for(int i=0;i<uN;i++) d=smin(d,one(p,i),uPar[i].y); return d; }
vec3 spec(float t){ return .55+.45*cos(6.2832*(t+vec3(.72,.42,.08))); }
void main(){
  vec2 uv=vec2(v.x,1.-v.y), p=uv*uRes; vec3 c=texture(bg,v).rgb;
  c*=1.-uDim*.26*(1.-smoothstep(.0,.9,uv.y));
  float d=p.y+7., own=0., sel=0., ws=0., old=0., rim=0.; vec3 tint=vec3(0.); float amt=0.;
  for(int i=0;i<uN;i++){ float di=one(p,i); d=smin(d,di,uPar[i].y); float w=exp(-clamp(di,-30.,30.)*.34); ws+=w; float ow=w*uOwn[i]; own+=ow; tint+=ow*uTint[i].rgb; amt+=ow*uTint[i].a; sel+=w*uPar[i].w; float fd=length(p-uFill[i].xy)-uFill[i].z; old+=w*smoothstep(-2.5,2.5,fd); rim+=w*exp(-abs(fd)*.16)*step(0.,uFill[i].z); }
  tint/=max(own,1e-4); amt/=max(own,1e-4); own/=ws; sel/=ws; old/=ws; rim/=ws;
  if(uGlow.x>.004){ // light along the top edge and around what hangs there, running out from the island
    float e=p.y; for(int i=0;i<3;i++) e=min(e,max(sd(p,uBox[i],uPar[i].x),0.)+1.);
    float ax=p.x-uRes.x*.5, m=smoothstep(uGlow.y,uGlow.y-320.,abs(ax)), an=ax/uRes.x;
    float pu=.84+.16*sin(uTg*2.3)*sin(uTg*1.1+an*9.); vec3 g=mix(vec3(.486,.361,1.),vec3(.133,.827,.933),.5+.5*sin((an*1.6+uTg*.10)*6.2832)); g=mix(g,vec3(1.,.48,.62),.45*pow(.5+.5*sin((an*2.-uTg*.07)*6.2832),3.));
    c+=g*uGlow.x*pu*m*(.95*exp(-e*.050)*(1.-c*.45)+.95*exp(-e*.42)); }
  if(d>0.){ float s=exp(-max(field(p-vec2(0.,12.)),0.)*.062)*.36; s*=smoothstep(-9.,10.,p.y-4.); c*=1.-s; }
  if(d<1.2){
    vec2 n=vec2(0.); float inside=max(-d,0.), band=20.; float t=clamp(1.-inside/band,0.,1.);
    if(t>0.){ float e=1.1; vec2 g=vec2(field(p+vec2(e,0.))-field(p-vec2(e,0.)),field(p+vec2(0.,e))-field(p-vec2(0.,e))); n=g/max(length(g),1e-4); }
    float side=old; vec4 th=mix(uThB,uThA,side), m=mix(uMB,uMA,side);
    float f=t*t; vec2 sh=n*band*1.55*f*(1.-uFlat)/uRes; sh.y=-sh.y; vec3 q,r; float cf=.075;
    r=vec3(texture(bg,v+sh*(1.+cf)).r,texture(bg,v+sh).g,texture(bg,v+sh*(1.-cf)).b);
    q=vec3(texture(bl,v+sh*(1.+cf)).r,texture(bl,v+sh).g,texture(bl,v+sh*(1.-cf)).b);
    float fro=mix(m.y,.55,own)*(1.-.72*f); q=mix(r,q,fro);
    float lum=dot(q,vec3(.2126,.7152,.0722)); q=max(lum+(q-lum)*mix(m.w,1.25,own),0.);
    q*=mix(m.x,.9,own); q=mix(q,th.rgb,th.a*(1.-own)*(1.-.28*f)); q=mix(q,tint,own*amt*(1.-.22*f)); { float dk=(1.-own)*(1.-smoothstep(.4,.6,dot(th.rgb,vec3(.3333)))), y2=dot(q,vec3(.2126,.7152,.0722)); q*=mix(1.,min(1.,(.36+(y2-.36)*.22)/max(y2,.001)),dk); }
    q=mix(q,mix(th.rgb*1.12+.012,tint,own*min(1.,amt*1.5)),uFlat);
    float eg=mix(m.z,1.,own)*(1.-.72*uFlat), lg=1.-smoothstep(.55,.8,dot(mix(th.rgb,tint,own),vec3(.3333))); q+=(1.-q)*.05*lg*eg*exp(-inside*.045)*(1.+max(0.,-n.y)); q*=1.+.10*lg*eg*smoothstep(60.,0.,inside); vec2 L=normalize(vec2(-.55,-.83)+uLight*.55); float ld=dot(n,L);
    q*=1.+f*(.10+.12*max(0.,-n.y)-.18*max(0.,n.y))*eg;
    float line=smoothstep(2.3*uPixel,.5*uPixel,abs(inside-.9*uPixel)); q+=(1.-q)*line*(.16+.62*pow(max(ld,0.),1.6)+.34*pow(max(-ld,0.),2.2))*eg;
    float in2=exp(-inside*.30); q+=(1.-q)*in2*(.20*pow(max(ld,0.),3.)+.10*pow(max(-ld,0.),3.))*eg;
    q+=spec(ld*.5+p.x*.0016)*pow(t,5.)*.055*eg;
    q=mix(q,uAcc,sel*(smoothstep(3.4,2.4,inside)+.16*exp(-inside*.12)));
    q+=(1.-q)*rim*.34;
    c=mix(c,q,smoothstep(.75*uPixel,-.75*uPixel,d));
  }
  o=vec4(c+(fract(sin(dot(gl_FragCoord.xy,vec2(12.9898,78.233)))*43758.5453)-.5)/255.,1.);
}`;

function create(cv, images, wins) {
  const gl = cv.getContext('webgl2', { alpha: false, antialias: false, powerPreference: 'high-performance' });
  if (!gl) return null;
  const sh = (t, s) => { const x = gl.createShader(t); gl.shaderSource(x, s); gl.compileShader(x); if (!gl.getShaderParameter(x, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(x)); return x; };
  const prog = fs => { const p = gl.createProgram(); gl.attachShader(p, sh(gl.VERTEX_SHADER, VS)); gl.attachShader(p, sh(gl.FRAGMENT_SHADER, fs)); gl.bindAttribLocation(p, 0, 'a'); gl.linkProgram(p); if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(p)); const u = {}; return { p, u: n => n in u ? u[n] : (u[n] = gl.getUniformLocation(p, n)) }; };
  const A = prog(FS_BG), B = prog(FS_BLUR), C = prog(FS_GL);
  gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW); gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
  const par = f => { gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, f || gl.LINEAR); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR); };
  const tex = (im, mip) => { const t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, im); if (mip) gl.generateMipmap(gl.TEXTURE_2D); par(mip ? gl.LINEAR_MIPMAP_LINEAR : 0); return t; };
  gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, false);
  const T = { sky: tex(images.wall, true), wa: tex(wins[0], true), wb: tex(wins[1], true), ic: tex(wins[2], true) }; let ratio = images.wall.width / images.wall.height;
  const fbo = () => { const t = gl.createTexture(), f = gl.createFramebuffer(); return { t, f, size(w, h) { this.w = w; this.h = h; gl.bindTexture(gl.TEXTURE_2D, t); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, w, h, 0, gl.RGBA, gl.UNSIGNED_BYTE, null); par(); gl.bindFramebuffer(gl.FRAMEBUFFER, f); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, t, 0); } }; };
  const F = fbo(), H0 = fbo(), H1 = fbo(), H2 = fbo();
  const bind = (i, t, p, n) => { gl.activeTexture(gl.TEXTURE0 + i); gl.bindTexture(gl.TEXTURE_2D, t); gl.uniform1i(p.u(n), i); };
  const into = (f, w, h) => { gl.bindFramebuffer(gl.FRAMEBUFFER, f); gl.viewport(0, 0, w, h); };
  const tri = () => gl.drawArrays(gl.TRIANGLES, 0, 3);
  const dbg = gl.getExtension('WEBGL_debug_renderer_info');
  return {
    gpu: dbg ? gl.getParameter(dbg.UNMASKED_RENDERER_WEBGL) : '',
    wall(im) { gl.deleteTexture(T.sky); T.sky = tex(im, true); ratio = im.width / im.height; },
    resize(w, h) { if (cv.width === w && cv.height === h) return; cv.width = w; cv.height = h; F.size(w, h); const q = [Math.max(8, w >> 2), Math.max(8, h >> 2)]; H0.size(...q); H1.size(...q); H2.size(...q); },
    draw(s) {
      gl.useProgram(A.p); into(F.f, F.w, F.h); let i = 0; for (const k of ['sky', 'wa', 'wb', 'ic']) bind(i++, T[k], A, k);
      gl.uniform2f(A.u('uRes'), s.W, s.H); gl.uniform1f(A.u('uT'), s.T); gl.uniform1f(A.u('uIm'), ratio); gl.uniform4fv(A.u('uIco'), s.ico); gl.uniform1f(A.u('uIcoA'), s.icoA);
      gl.uniform4f(A.u('uFx'), s.fx, 0, 0, 0); gl.uniform1f(A.u('uFxKind'), s.fxKind); gl.uniform4fv(A.u('uWin'), s.win); gl.uniform3fv(A.u('uWinS'), s.winS); tri();
      gl.useProgram(B.p); const blur = (src, dst, x, y) => { into(dst.f, dst.w, dst.h); bind(0, src.t, B, 's'); gl.uniform2f(B.u('d'), x, y); tri(); };
      const k = s.H / 720, px = 3.2 * k / s.W, py = 3.2 * k / s.H; blur(F, H0, px * .5, 0); blur(H0, H1, 0, py * .5); blur(H1, H2, px, 0); blur(H2, H1, 0, py);
      gl.useProgram(C.p); into(null, cv.width, cv.height); bind(0, F.t, C, 'bg'); bind(1, H1.t, C, 'bl');
      gl.uniform2f(C.u('uRes'), s.W, s.H); gl.uniform1f(C.u('uTg'), s.Tg); gl.uniform1f(C.u('uFlat'), s.flat); gl.uniform1f(C.u('uPixel'), s.W / cv.width); gl.uniform1i(C.u('uN'), s.n);
      if (s.n) { gl.uniform4fv(C.u('uBox'), s.box); gl.uniform4fv(C.u('uPar'), s.parm); gl.uniform4fv(C.u('uTint'), s.tint); gl.uniform1fv(C.u('uOwn'), s.own); gl.uniform3fv(C.u('uFill'), s.fill); }
      gl.uniform4fv(C.u('uThA'), s.thA); gl.uniform4fv(C.u('uThB'), s.thB); gl.uniform4fv(C.u('uMA'), s.mA); gl.uniform4fv(C.u('uMB'), s.mB);
      gl.uniform3fv(C.u('uAcc'), s.acc); gl.uniform2fv(C.u('uLight'), s.light); gl.uniform2f(C.u('uGlow'), s.glow, s.glowR); gl.uniform1f(C.u('uDim'), s.dim); tri();
    }
  };
}
root.MayBiGlass = { create, MAX };
})(this);
