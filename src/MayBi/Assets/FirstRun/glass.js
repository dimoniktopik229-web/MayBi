/* Liquid glass of the MayBi quick setup. The page is clear: one WebGL2 canvas draws only the drops and the panels that are on their way,
   and everything else on the screen is the live desk. The glass bends a still of the desk, blurred once at the start, and while an open
   window lies under it, what the screen shows there (feed). */
(function (root) {
'use strict';
const MAX = 34;
const VS = `#version 300 es
in vec2 a; out vec2 v; void main(){ v = a*.5+.5; gl_Position = vec4(a,0.,1.); }`;
const FS_COPY = `#version 300 es
precision mediump float; in vec2 v; out vec4 o; uniform sampler2D s; uniform vec2 uK,uO;
void main(){ o=vec4(texture(s,(vec2(v.x,1.-v.y)-.5)*uK+uO).rgb,1.); }`;
const FS_BLUR = `#version 300 es
precision mediump float; in vec2 v; out vec4 o; uniform sampler2D s; uniform vec2 d;
void main(){ vec3 c=texture(s,v).rgb*.1964; for(int i=1;i<5;i++){ float k=float(i)*1.9; float w=i==1?.1749:i==2?.1210:i==3?.0650:.0409; c+=(texture(s,v+d*k).rgb+texture(s,v-d*k).rgb)*w; } o=vec4(c,1.); }`;

const FS_GL = `#version 300 es
precision highp float; in vec2 v; out vec4 o;
uniform vec2 uRes; uniform float uPixel; uniform sampler2D bg,bl,pic,bare; uniform int uN,uM;
uniform vec4 uBox[${MAX}], uPar[${MAX}], uTint[${MAX}]; uniform float uOwn[${MAX}], uShow[${MAX}]; uniform vec3 uFill[${MAX}]; // fill: where the new colour landed, how far it spread; show: 1 = drawn here, 0 = the real window stands there
uniform vec4 uHole[8]; uniform vec4 uHoleP[8];                 // real panels: box ; radius, ring of light
uniform vec4 uThA,uThB; uniform vec4 uMA,uMB;                  // tint rgb+amount ; bright,frost,edge,sat
uniform vec3 uAcc; uniform vec2 uLight; uniform float uTg, uFlat; // uTg: clock of the glass; uFlat: 1 = economy, solid panels
uniform vec4 uPic; uniform float uPicA,uPicB; uniform int uPicN;     // the taskbar of Windows on the panel it turns into
float sd(vec2 p, vec4 b, float r){ vec2 q=abs(p-b.xy)-b.zw+r; return min(max(q.x,q.y),0.)+length(max(q,0.))-r; }
float smin(float a,float b,float k){ float h=max(k-abs(a-b),0.)/k; return min(a,b)-h*h*k*.25; }
float one(vec2 p,int i){ vec4 q=uPar[i]; float d=sd(p,uBox[i],q.x); return q.z>.02 ? d+q.z*(.62*sin(p.x*.021+uTg*8.5)+.38*sin(p.x*.043-uTg*6.1+1.3))*cos(p.y*.018-uTg*5.) : d; }
float field(vec2 p){ float d=p.y+7.; for(int i=0;i<uN;i++) d=smin(d,one(p,i),uPar[i].y); return d; }
vec3 spec(float t){ return .55+.45*cos(6.2832*(t+vec3(.72,.42,.08))); }
void main(){
  vec2 uv=vec2(v.x,1.-v.y), p=uv*uRes; vec3 c=vec3(0.); float a=0., ring=0.;
  for(int i=0;i<uM;i++){ float di=sd(p,uHole[i],uHoleP[i].x); float fd=length(p-uHoleP[i].yz)-uHoleP[i].w; if(uHoleP[i].w>0.) ring+=exp(-abs(fd)*.16)*smoothstep(.7,-.7,di); }
  float d=p.y+7., own=0., sel=0., ws=0., old=0., rim=0., vis=0.; vec3 tint=vec3(0.); float amt=0., near=1e5; int nr=-1;
  for(int i=0;i<uN;i++){ float di=one(p,i); d=smin(d,di,uPar[i].y); if(di<near){ near=di; nr=i; } float w=exp(-clamp(di,-30.,30.)*.34); ws+=w; vis+=w*uShow[i]; float ow=w*uOwn[i]; own+=ow; tint+=ow*uTint[i].rgb; amt+=ow*uTint[i].a; sel+=w*uPar[i].w; float fd=length(p-uFill[i].xy)-uFill[i].z; old+=w*smoothstep(-2.5,2.5,fd); rim+=w*exp(-abs(fd)*.16)*step(0.,uFill[i].z); }
  tint/=max(own,1e-4); amt/=max(own,1e-4); ws=max(ws,1e-5); own/=ws; sel/=ws; old/=ws; rim/=ws; vis=clamp(vis/ws,0.,1.);
  if(near>60.){ if(ring>0.){ c=vec3(ring*.34); a=max(a,ring*.34); } o=vec4(c,a); return; }
  if(d>0.){ float s=exp(-max(field(p-vec2(0.,8.)),0.)*.075)*.27; s*=smoothstep(-9.,10.,p.y-4.)*smoothstep(58.,34.,near)*vis; a=1.-(1.-a)*(1.-s); }
  if(d<1.2){
    vec2 n=vec2(0.); float inside=max(-d,0.), band=18.; float t=clamp(1.-inside/band,0.,1.);
    if(t>0.){ float e=1.1; vec2 g=vec2(field(p+vec2(e,0.))-field(p-vec2(e,0.)),field(p+vec2(0.,e))-field(p-vec2(0.,e))); n=g/max(length(g),1e-4); }
    float side=old; vec4 th=mix(uThB,uThA,side), m=mix(uMB,uMA,side);
    float f=t*t; vec2 sh=n*band*1.55*f*(1.-uFlat)/uRes; sh.y=-sh.y; vec3 q,r; float cf=.075;
    r=vec3(texture(bg,v+sh*(1.+cf)).r,texture(bg,v+sh).g,texture(bg,v+sh*(1.-cf)).b);
    q=vec3(texture(bl,v+sh*(1.+cf)).r,texture(bl,v+sh).g,texture(bl,v+sh*(1.-cf)).b);
    float fro=mix(m.y,.55,own)*(1.-.72*f); q=mix(r,q,fro);
    float lum=dot(q,vec3(.2126,.7152,.0722)); q=max(lum+(q-lum)*mix(m.w,1.25,own),0.);
    q*=mix(m.x,.9,own); q=mix(q,th.rgb,th.a*(1.-own)*(1.-.28*f)); q=mix(q,tint,own*amt*(1.-.22*f)); { float dk=(1.-own)*(1.-smoothstep(.4,.6,dot(th.rgb,vec3(.3333)))), y2=dot(q,vec3(.2126,.7152,.0722)); q*=mix(1.,min(1.,(.36+(y2-.36)*.22)/max(y2,.001)),dk); }
    q=mix(q,mix(th.rgb*1.12+.012,tint,own*min(1.,amt*1.5)),uFlat);
    if(uPicA>.004&&nr==uPicN){ vec2 u=(p-uPic.xy)/uPic.zw; q=mix(q,mix(texture(pic,clamp(u,0.,1.)).rgb,texture(bare,clamp(u,0.,1.)).rgb,uPicB),uPicA); }
    float eg=mix(m.z,1.,own)*(1.-.72*uFlat)*(nr==uPicN?1.-uPicA:1.), lg=1.-smoothstep(.55,.8,dot(mix(th.rgb,tint,own),vec3(.3333))); q+=(1.-q)*.05*lg*eg*exp(-inside*.045)*(1.+max(0.,-n.y)); vec2 L=normalize(vec2(-.55,-.83)+uLight*.55); float ld=dot(n,L);
    q*=1.+f*(.05+.07*max(0.,-n.y)-.09*max(0.,n.y))*eg;
    // the edge itself: one hairline, lit from the upper left
    float line=smoothstep(1.5*uPixel,.3*uPixel,abs(inside-.6*uPixel)); q+=(1.-q)*line*(.13+.46*pow(max(ld,0.),1.6)+.24*pow(max(-ld,0.),2.2))*eg;
    float in2=exp(-inside*.42); q+=(1.-q)*in2*(.10*pow(max(ld,0.),3.)+.05*pow(max(-ld,0.),3.))*eg;
    q+=spec(ld*.5+p.x*.0016)*pow(t,5.)*.035*eg;
    q=mix(q,uAcc,sel*(smoothstep(1.9,1.1,inside)+.10*exp(-inside*.12)));
    q+=(1.-q)*rim*.34;
    float k=smoothstep(.75*uPixel,-.75*uPixel,d)*vis; q=clamp(q+(fract(sin(dot(gl_FragCoord.xy,vec2(12.9898,78.233)))*43758.5453)-.5)/255.,0.,1.);
    c=c*(1.-k)+q*k; a=a+(1.-a)*k;
  }
  if(ring>0.){ float k=ring*.34*(1.-vis); c+=(1.-c)*k; a=max(a,k); }
  o=vec4(c,a);
}`;

function create(cv, images) {
  const gl = cv.getContext('webgl2', { alpha: true, premultipliedAlpha: true, antialias: false, powerPreference: 'high-performance', desynchronized: false });
  if (!gl) return null;
  const sh = (t, s) => { const x = gl.createShader(t); gl.shaderSource(x, s); gl.compileShader(x); if (!gl.getShaderParameter(x, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(x)); return x; };
  const prog = fs => { const p = gl.createProgram(); gl.attachShader(p, sh(gl.VERTEX_SHADER, VS)); gl.attachShader(p, sh(gl.FRAGMENT_SHADER, fs)); gl.bindAttribLocation(p, 0, 'a'); gl.linkProgram(p); if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(p)); const u = {}; return { p, u: n => n in u ? u[n] : (u[n] = gl.getUniformLocation(p, n)) }; };
  const A = prog(FS_COPY), B = prog(FS_BLUR), C = prog(FS_GL);
  gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW); gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
  const par = () => { gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR); };
  const tex = im => { const t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, im); par(); return t; };
  const fbo = () => { const t = gl.createTexture(), f = gl.createFramebuffer(); return { t, f, size(w, h) { if (this.w === w && this.h === h) return; this.w = w; this.h = h; gl.bindTexture(gl.TEXTURE_2D, t); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, w, h, 0, gl.RGBA, gl.UNSIGNED_BYTE, null); par(); gl.bindFramebuffer(gl.FRAMEBUFFER, f); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, t, 0); } }; };
  const F = fbo(), H1 = fbo(), H2 = fbo(), bind = (i, t, p, n) => { gl.activeTexture(gl.TEXTURE0 + i); gl.bindTexture(gl.TEXTURE_2D, t); gl.uniform1i(p.u(n), i); };
  const into = (f, w, h) => { gl.bindFramebuffer(gl.FRAMEBUFFER, f); gl.viewport(0, 0, w, h); }, tri = () => gl.drawArrays(gl.TRIANGLES, 0, 3), sky = tex(images.wall), ratio = images.wall.width / images.wall.height;
  let pic = tex(new ImageData(1, 1)), bare = tex(new ImageData(1, 1)), last = ''; const dbg = gl.getExtension('WEBGL_debug_renderer_info');
  let live = null, size = [0, 0];
  // the still of the desk in the size of the screen, and its frosted copy: once, not in every frame
  function frost(w, h) {
    const k = Math.min(1, 1920 / w); F.size(Math.round(w * k), Math.round(h * k)); const q = [Math.max(8, F.w >> 2), Math.max(8, F.h >> 2)]; H1.size(...q); H2.size(...q); gl.disable(gl.SCISSOR_TEST);
    gl.useProgram(A.p); into(F.f, F.w, F.h); bind(0, sky, A, 's'); const ar = w / h; gl.uniform2f(A.u('uK'), ar > ratio ? 1 : ar / ratio, ar > ratio ? ratio / ar : 1); gl.uniform2f(A.u('uO'), .5, .5); tri();
    if (live && live.a > 0) { bind(0, live.t, A, 's'); gl.uniform2f(A.u('uK'), live.at[2], live.at[3]); gl.uniform2f(A.u('uO'), live.at[0] + live.at[2] / 2, live.at[1] + live.at[3] / 2); gl.enable(gl.BLEND); gl.blendColor(0, 0, 0, live.a); gl.blendFunc(gl.CONSTANT_ALPHA, gl.ONE_MINUS_CONSTANT_ALPHA); tri(); gl.disable(gl.BLEND); }
    gl.useProgram(B.p); const blur = (src, dst, x, y) => { into(dst.f, dst.w, dst.h); bind(0, src.t, B, 's'); gl.uniform2f(B.u('d'), x, y); tri(); }, s = 3.2 / 720, px = s * h / w, py = s; blur(F, H1, px * .5, 0); blur(H1, H2, 0, py * .5); blur(H2, H1, px, 0); blur(H1, H2, 0, py);
  }
  return {
    gpu: dbg ? gl.getParameter(dbg.UNMASKED_RENDERER_WEBGL) : '',
    resize(w, h) { if (cv.width === w && cv.height === h) return; cv.width = w; cv.height = h; size = [w, h]; frost(w, h); last = ''; },
    // what the screen shows right now: a new picture of it, the part that is this screen, and how much it covers the still (0: the still alone)
    feed(video, at, a) { if (!live) live = { t: tex(new ImageData(1, 1)) }; gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, live.t); if (video) gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, video); live.at = at; live.a = a; frost(...size); last = ''; },
    picture(im, empty) { gl.deleteTexture(pic); gl.deleteTexture(bare); pic = tex(im); bare = tex(empty); last = ''; },
    draw(s) {
      const k = cv.width / s.W, u = (n, v) => v.length ? gl['uniform' + v.length + 'fv'](C.u(n), v) : gl.uniform1f(C.u(n), v);
      // a picture that did not change is not drawn again
      let sum = ''; for (const n in s) if (n !== 'Tg') sum += (s[n].length ? Array.prototype.map.call(s[n].length > 30 ? s[n].subarray(0, s[n].length / MAX * s.n || 32) : s[n], v => v.toFixed(2)) : s[n]) + '|'; let wob = false; for (let i = 0; i < s.n; i++) if (s.parm[i * 4 + 2] > .02) wob = true;
      if (sum === last && !wob) return; last = sum;
      // only the places of the drops are worked on, not the whole screen
      const parts = [], add = (x, y, w, h) => { let b = [x - w - 64, y - h - 64, x + w + 64, y + h + 80]; for (let i = parts.length - 1; i >= 0; i--) { const q = parts[i]; if (q[0] < b[2] && b[0] < q[2] && q[1] < b[3] && b[1] < q[3]) { b = [Math.min(b[0], q[0]), Math.min(b[1], q[1]), Math.max(b[2], q[2]), Math.max(b[3], q[3])]; parts.splice(i, 1); i = parts.length; } } parts.push(b); };
      for (let i = 0; i < s.n; i++) add(...s.box.subarray(i * 4, i * 4 + 4)); for (let i = 0; i < s.m; i++) add(...s.hole.subarray(i * 4, i * 4 + 4));
      into(null, cv.width, cv.height); gl.disable(gl.SCISSOR_TEST); gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT); if (!parts.length) return;
      gl.useProgram(C.p); bind(0, F.t, C, 'bg'); bind(1, H2.t, C, 'bl'); bind(2, pic, C, 'pic');
      gl.uniform2f(C.u('uRes'), s.W, s.H); u('uPixel', 1 / k); gl.uniform1i(C.u('uN'), s.n); gl.uniform1i(C.u('uM'), s.m); gl.uniform1i(C.u('uPicN'), s.picN); u('uPicA', s.picA); u('uPicB', s.picB); bind(3, bare, C, 'bare'); u('uPic', s.pic); u('uTg', s.Tg); u('uFlat', s.flat);
      gl.uniform4fv(C.u('uBox'), s.box); gl.uniform4fv(C.u('uPar'), s.parm); gl.uniform4fv(C.u('uTint'), s.tint); gl.uniform1fv(C.u('uOwn'), s.own); gl.uniform1fv(C.u('uShow'), s.show); gl.uniform3fv(C.u('uFill'), s.fill); gl.uniform4fv(C.u('uHole'), s.hole); gl.uniform4fv(C.u('uHoleP'), s.holeP);
      u('uThA', s.thA); u('uThB', s.thB); u('uMA', s.mA); u('uMB', s.mB); u('uAcc', s.acc); u('uLight', s.light);
      gl.enable(gl.SCISSOR_TEST); for (const q of parts) { const x = Math.max(0, Math.floor(q[0] * k)), y = Math.max(0, Math.floor((s.H - q[3]) * k)); gl.scissor(x, y, Math.max(0, Math.ceil(q[2] * k) - x), Math.max(0, Math.ceil((s.H - q[1]) * k) - y)); tri(); }
    }
  };
}
root.MayBiGlass = { create, MAX };
})(this);
