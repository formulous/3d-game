(function(){
'use strict';
const add=(a,b)=>[a[0]+b[0],a[1]+b[1],a[2]+b[2]],sub=(a,b)=>[a[0]-b[0],a[1]-b[1],a[2]-b[2]],mul=(a,s)=>[a[0]*s,a[1]*s,a[2]*s];
const dot=(a,b)=>a[0]*b[0]+a[1]*b[1]+a[2]*b[2],cross=(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]];
const len=a=>Math.hypot(a[0],a[1],a[2]),norm=a=>{const l=len(a)||1;return[a[0]/l,a[1]/l,a[2]/l]},clamp=(x,a,b)=>Math.min(b,Math.max(a,x));
function h3(x,y,z){let n=(Math.imul(x|0,73856093)^Math.imul(y|0,19349663)^Math.imul(z|0,83492791))>>>0;n=Math.imul(n^(n>>>15),2246822519)>>>0;n=Math.imul(n^(n>>>13),3266489917)>>>0;return((n^(n>>>16))>>>0)/4294967296}
function rng(seed){let s=(Math.floor(seed*4294967295)>>>0)||7;return()=>{s^=s<<13;s>>>=0;s^=s>>>17;s^=s<<5;s>>>=0;return s/4294967296}}
function vn(x,y,z){const xi=Math.floor(x),yi=Math.floor(y),zi=Math.floor(z);let fx=x-xi,fy=y-yi,fz=z-zi;fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy);fz=fz*fz*(3-2*fz);const L=(a,b,t)=>a+(b-a)*t;return L(L(L(h3(xi,yi,zi),h3(xi+1,yi,zi),fx),L(h3(xi,yi+1,zi),h3(xi+1,yi+1,zi),fx),fy),L(L(h3(xi,yi,zi+1),h3(xi+1,yi,zi+1),fx),L(h3(xi,yi+1,zi+1),h3(xi+1,yi+1,zi+1),fx),fy),fz)}

const ROCKS={
 rock:{name:'일반 돌',col:[.46,.46,.47],grain:0,hits:2,gloss:0,note:'결 없음, 드문 얽은 자국'},
 hardrock:{name:'굳은 암반',col:[.29,.29,.3],grain:1,hits:3,gloss:0,note:'가로 지층 줄'},
 blackrock:{name:'검은 암반',col:[.17,.17,.19],grain:2,hits:3,gloss:.15,note:'모난 갈라짐 무늬'},
 ironrock:{name:'검푸른 암반',col:[.1,.14,.26],grain:3,hits:4,gloss:.35,note:'촘촘한 세로 기둥 결'},
 gate:{name:'강한 벽',col:[.3,.13,.42],grain:4,hits:5,gloss:.2,note:'엇물린 큰 판'},
 gate2:{name:'더 강한 벽',col:[.2,.07,.27],grain:5,hits:8,gloss:.3,note:'잔 판 + 고리 무늬, 빛나는 이음매'},
 bedrock:{name:'깨지지 않는 암반',col:[.13,.13,.16],grain:6,hits:Infinity,gloss:.9,fused:true,note:'틈 없이 붙은 매끈한 덩어리'}
};
const ROCK_ORDER=['rock','hardrock','blackrock','ironrock','gate','gate2','bedrock'];
const MIN={
 copper:{name:'구리',col:[.86,.48,.18],host:'rock',mat:1,gloss:.5,form:'큰 혹 3개',shape:'lump',cls:'금속'},
 tin:{name:'주석',col:[.22,.62,.62],host:'rock',mat:1,gloss:.65,form:'잔 구슬 송이',shape:'bead',cls:'금속'},
 iron:{name:'철',col:[.52,.12,.1],host:'blackrock',mat:1,gloss:.22,form:'비스듬한 띠 3줄',shape:'band',cls:'금속(거친)'},
 quartz:{name:'석영',col:[.96,.96,.96],host:'hardrock',mat:2,gloss:.8,form:'길고 뾰족한 육각 기둥 다발',shape:'spire',cls:'반투명'},
 coal:{name:'석탄',col:[.05,.05,.06],host:'rock',mat:5,gloss:.25,emis:[.82,.82,.86],form:'겹친 얇은 비늘',shape:'flake',cls:'무광 + 반점'},
 salt:{name:'소금돌',col:[1,.66,.76],host:'rock',mat:2,gloss:.4,form:'크고 작은 정육면체',shape:'cube',cls:'반투명'},
 lead:{name:'납',col:[.3,.32,.62],host:'hardrock',mat:1,gloss:.3,form:'낮고 넓은 덩이 2~3개',shape:'ingot',cls:'금속(둔한)'},
 silver:{name:'은',col:[.62,.76,1],host:'rock',mat:1,gloss:.95,form:'가지 치는 가는 줄기',shape:'wire',cls:'금속(거울)'},
 gold:{name:'금',col:[1,.86,.15],host:'rock',mat:1,gloss:.85,form:'흩어진 모난 알갱이',shape:'nugget',cls:'금속(거울)'},
 jade:{name:'비취',col:[.18,.72,.3],host:'ironrock',mat:3,gloss:.5,form:'매끈한 큰 둥근 돌 하나',shape:'boulder',cls:'무광(밀랍)'},
 amethyst:{name:'자수정',col:[.74,.36,.96],host:'rock',mat:4,gloss:.8,emis:[.42,.16,.62],form:'둥글게 둘러선 짧은 결정',shape:'druse',cls:'발광'},
 topaz:{name:'황옥',col:[.74,.4,.05],host:'rock',mat:2,gloss:.8,form:'한쪽으로 누운 납작 끌 모양 기둥',shape:'prism',cls:'반투명'},
 obsidian:{name:'흑요석',col:[.07,.03,.1],host:'ironrock',mat:5,gloss:.95,emis:[.6,.95,1],form:'부채꼴로 솟은 얇은 칼날',shape:'shard',cls:'유리 + 빛나는 반점'}
};
for(const k in ROCKS)ROCKS[k].lin=ROCKS[k].col.map(x=>Math.pow(x,2.2));
for(const k in MIN)MIN[k].lin=MIN[k].col.map(x=>Math.pow(x,2.2));
const ORE_ORDER=['copper','tin','iron','quartz','coal','salt','lead','silver','gold','jade','amethyst','topaz','obsidian'];
const VAR={
 A:{style:0,name:'깎인 암벽',tint:[1,1,1.02],jit:.1},
 B:{style:1,name:'둥근 바위벽',tint:[1.07,1,.93],jit:.03},
 C:{style:2,name:'층진 암벽',tint:[1.03,1,.97],jit:.06}
};
const FACES=[
 {n:[1,0,0],u:[0,0,-1],v:[0,1,0]},{n:[-1,0,0],u:[0,0,1],v:[0,1,0]},
 {n:[0,1,0],u:[1,0,0],v:[0,0,-1]},{n:[0,-1,0],u:[1,0,0],v:[0,0,1]},
 {n:[0,0,1],u:[1,0,0],v:[0,1,0]},{n:[0,0,-1],u:[-1,0,0],v:[0,1,0]}];
const STRIDE=23;

class Geo{
 constructor(){this.a=[];this.col=[1,1,1];this.emis=[0,0,0];this.mat=0;this.grain=0;this.crack=0;this.seed=0;this.gloss=0;this.frame=null;this.warp=null;this.org=[0,0,0];this.jit=0;this.smooth=false;this.full=false;this.cap=false;this.R=Math.random;this.tris=0}
 P(p){const f=this.frame;if(!f)return p;return[f.o[0]+f.u[0]*p[0]+f.v[0]*p[1]+f.n[0]*p[2],f.o[1]+f.u[1]*p[0]+f.v[1]*p[1]+f.n[1]*p[2],f.o[2]+f.u[2]*p[0]+f.v[2]*p[1]+f.n[2]*p[2]]}
 N(p){const f=this.frame;if(!f)return p;return[f.u[0]*p[0]+f.v[0]*p[1]+f.n[0]*p[2],f.u[1]*p[0]+f.v[1]*p[1]+f.n[1]*p[2],f.u[2]*p[0]+f.v[2]*p[1]+f.n[2]*p[2]]}
 tri(v0,v1,v2,ref){
  const W=this.warp,w0=W?W(v0.p):v0.p;let w1=W?W(v1.p):v1.p,w2=W?W(v2.p):v2.p;
  let fn=cross(sub(w1,w0),sub(w2,w0));const l=len(fn);if(l<1e-10)return;fn=[fn[0]/l,fn[1]/l,fn[2]/l];
  if(ref){const r=W?W(ref):ref;const c=[(w0[0]+w1[0]+w2[0])/3-r[0],(w0[1]+w1[1]+w2[1])/3-r[1],(w0[2]+w1[2]+w2[2])/3-r[2]];if(dot(c,fn)<0){fn=[-fn[0],-fn[1],-fn[2]];const t=v1;v1=v2;v2=t;const tw=w1;w1=w2;w2=tw}}
  const j=1+(this.R()-.5)*this.jit,c=this.col,e=this.emis,o=this.org,a=this.a,sm=this.smooth;
  const vs=[v0,v1,v2],ws=[w0,w1,w2];
  for(let i=0;i<3;i++){const v=vs[i],w=ws[i],n=sm&&v.n?v.n:fn;
   a.push(o[0]+w[0],o[1]+w[1],o[2]+w[2],n[0],n[1],n[2],c[0]*j,c[1]*j,c[2]*j,v.p[0],v.p[1],v.p[2],this.mat,v.ao,v.e||0,v.h||0,this.grain,this.crack,this.seed,this.gloss,e[0],e[1],e[2])}
  this.tris++}
}

function chunkGrid(g,hid,N,aoFn){
 const ref=[0,0,0];
 for(let f=0;f<6;f++){if(hid[f])continue;const F=FACES[f],P=[];
  for(let j=0;j<=N;j++){P.push([]);for(let i=0;i<=N;i++){const a=i/N-.5,b=j/N-.5;P[j].push({p:[F.u[0]*a+F.v[0]*b+F.n[0]*.5,F.u[1]*a+F.v[1]*b+F.n[1]*.5,F.u[2]*a+F.v[2]*b+F.n[2]*.5],ao:aoFn(F,a,b),e:1})}}
  for(let j=0;j<N;j++)for(let i=0;i<N;i++){const q0=P[j][i],q1=P[j][i+1],q2=P[j+1][i+1],q3=P[j+1][i];
   if((i+j)%2){g.tri(q0,q1,q2,ref);g.tri(q0,q2,q3,ref)}else{g.tri(q0,q1,q3,ref);g.tri(q1,q2,q3,ref)}}}
}
function chunkRound(g,hid,H,r,amp,R){
 const s=H-r,T=[-H,-s,0,s,H],vm=new Map(),tris=[],so=R()*50;
 const get=(p,f,inner)=>{const k=Math.round(p[0]*1e3)+','+Math.round(p[1]*1e3)+','+Math.round(p[2]*1e3);let v=vm.get(k);if(v)return v;
  const q=p.map(x=>clamp(x,-s,s)),d=norm(sub(p,q));let pos=add(q,mul(d,r));
  if(inner)pos=add(pos,mul(FACES[f].n,(vn(pos[0]*2.1+so,pos[1]*2.1,pos[2]*2.1)-.4)*amp));
  v={p:pos,n:[0,0,0],ao:1,e:1};vm.set(k,v);return v};
 for(let f=0;f<6;f++){if(hid[f])continue;const F=FACES[f];const fp=(x,y)=>[F.u[0]*x+F.v[0]*y+F.n[0]*H,F.u[1]*x+F.v[1]*y+F.n[1]*H,F.u[2]*x+F.v[2]*y+F.n[2]*H];
  const G=[];for(let j=0;j<5;j++){G.push([]);for(let i=0;i<5;i++)G[j].push(get(fp(T[i],T[j]),f,i>0&&i<4&&j>0&&j<4))}
  for(let j=0;j<4;j++)for(let i=0;i<4;i++){tris.push([G[j][i],G[j][i+1],G[j+1][i+1]],[G[j][i],G[j+1][i+1],G[j+1][i]])}}
 for(const t of tris){let fn=cross(sub(t[1].p,t[0].p),sub(t[2].p,t[0].p));const c=mul(add(add(t[0].p,t[1].p),t[2].p),1/3);if(dot(fn,c)<0)fn=mul(fn,-1);for(const v of t)v.n=add(v.n,fn)}
 for(const v of vm.values())v.n=norm(v.n);
 const ref=[0,0,0];for(const t of tris)g.tri(t[0],t[1],t[2],ref);
}
function fieldWarp(vk,o){
 const C=vk==='C',a1=C?.2:.24,a2=C?.05:.09;
 return p=>{const x=o[0]+p[0],y=o[1]+p[1],z=o[2]+p[2];
  let dx=(vn(x*.8+3.1,y*.8,z*.8)-.5)*a1+(vn(x*2.3+9.2,y*2.3,z*2.3)-.5)*a2;
  let dy=(vn(x*.8,y*.8+7.7,z*.8)-.5)*a1*.8+(vn(x*2.3,y*2.3+4.1,z*2.3)-.5)*a2;
  let dz=(vn(x*.8,y*.8,z*.8+5.3)-.5)*a1+(vn(x*2.3,y*2.3,z*2.3+6.6)-.5)*a2;
  if(C){const b=Math.floor(y*2+.26),k=.26*(.45+vn(x*.45,b*1.7,z*.45));dx+=(h3(b,17,3)-.5)*k;dz+=(h3(b,5,29)-.5)*k}
  return[p[0]+dx,p[1]+dy,p[2]+dz]}}
function addWire(g,x,y,z){
 g.org=[x,y,z];g.frame=null;g.warp=null;g.mat=3;g.col=[.05,.3,.35];g.emis=[.25,.95,1.1];g.gloss=0;g.crack=0;g.grain=0;g.jit=0;g.smooth=false;g.cap=false;g.full=false;
 for(let a=0;a<3;a++){const b=(a+1)%3,c=(a+2)%3;for(const sb of[-.5,.5])for(const sc of[-.5,.5]){const base=[0,0,0],d=[0,0,0];base[a]=-.5;base[b]=sb;base[c]=sc;d[a]=1;prism(g,base,d,{sides:4,r1:.007,len:1,sink:0,tip:'flat'})}}
 g.emis=[0,0,0];
}
function dome(g,c,r,ht,seg,rings,jit,R){
 const rows=[],ph0=R()*6.283;
 for(let k=0;k<rings;k++){const phi=k/rings*Math.PI/2,row=[];
  for(let i=0;i<seg;i++){const th=ph0+(i+(k%2)*.5)/seg*6.283,rr=r*Math.cos(phi)*(1+(R()-.5)*2*jit),hz=ht*Math.sin(phi)*(1+(R()-.5)*jit);
   row.push({p:g.P([c[0]+Math.cos(th)*rr,c[1]+Math.sin(th)*rr,c[2]+hz]),n:g.N(norm([Math.cos(th)*Math.cos(phi)/r,Math.sin(th)*Math.cos(phi)/r,Math.sin(phi)/ht])),ao:k||g.full?1:.4,h:Math.sin(phi)})}
  rows.push(row)}
 const top={p:g.P([c[0],c[1],c[2]+ht]),n:g.N([0,0,ht>0?1:-1]),ao:1,h:1},ref=g.P(c);
 for(let k=0;k<rings-1;k++){const L=rows[k],U=rows[k+1];
  for(let i=0;i<seg;i++){const i1=(i+1)%seg;if(k%2===0){g.tri(L[i],L[i1],U[i],ref);g.tri(L[i1],U[i1],U[i],ref)}else{g.tri(L[i],L[i1],U[i1],ref);g.tri(L[i],U[i1],U[i],ref)}}}
 const L=rows[rings-1];for(let i=0;i<seg;i++)g.tri(L[i],L[(i+1)%seg],top,ref);
 if(g.full&&ht>0){const sv=g.full;g.full=1;dome2(g,c,r,-ht*.7,seg,rings,jit,R,rows[0]);g.full=sv}
}
function dome2(g,c,r,ht,seg,rings,jit,R,base){
 const bot={p:g.P([c[0],c[1],c[2]+ht]),n:g.N([0,0,-1]),ao:1,h:.3},ref=g.P(c);
 for(let i=0;i<seg;i++)g.tri(base[i],base[(i+1)%seg],bot,ref);
}
function prism(g,base,dir,o){
 const d=norm(dir);let e1=norm(cross(d,Math.abs(d[2])<.9?[0,0,1]:[1,0,0])),e2=cross(d,e1);
 const sp=o.spin||0;if(sp){const c=Math.cos(sp),s=Math.sin(sp),a=add(mul(e1,c),mul(e2,s)),b=add(mul(e1,-s),mul(e2,c));e1=a;e2=b}
 const n=o.sides,rot=o.rot||0,r1=o.r1,r2=o.r2==null?o.r1:o.r2,sink=o.sink==null?.04:o.sink,tp=o.taper==null?1:o.taper;
 const at=(t,x,y)=>[base[0]+d[0]*t+e1[0]*x+e2[0]*y,base[1]+d[1]*t+e1[1]*x+e2[1]*y,base[2]+d[2]*t+e1[2]*x+e2[2]*y];
 const ring=(t,sc,ao,h)=>{const r=[];for(let i=0;i<n;i++){const th=rot+i/n*6.283;r.push({p:g.P(at(t,Math.cos(th)*r1*sc,Math.sin(th)*r2*sc)),ao,h,cs:Math.cos(th)})}return r};
 const b0=ring(-sink,1,g.cap?1:.4,0),b1=ring(o.len,tp,1,.8),ref=g.P(at(o.len*.5,0,0));
 for(let i=0;i<n;i++){const j=(i+1)%n;g.tri(b0[i],b0[j],b1[j],ref);g.tri(b0[i],b1[j],b1[i],ref)}
 if(g.cap){const c={p:g.P(at(-sink,0,0)),ao:1,h:0};for(let i=0;i<n;i++)g.tri(b0[i],b0[(i+1)%n],c,ref)}
 if(o.tip==='point'){const a={p:g.P(at(o.len+o.tipLen,0,0)),ao:1,h:1};for(let i=0;i<n;i++)g.tri(b1[i],b1[(i+1)%n],a,ref)}
 else if(o.tip==='chisel'){const A={p:g.P(at(o.len+o.tipLen,r1*tp*.55,0)),ao:1,h:1},B={p:g.P(at(o.len+o.tipLen,-r1*tp*.55,0)),ao:1,h:1};
  for(let i=0;i<n;i++){const j=(i+1)%n,si=b1[i].cs>=0,sj=b1[j].cs>=0;if(si===sj)g.tri(b1[i],b1[j],si?A:B,ref);else{g.tri(b1[i],b1[j],si?A:B,ref);g.tri(b1[j],sj?A:B,si?A:B,ref)}}}
 else{const c={p:g.P(at(o.len,0,0)),ao:1,h:.9};for(let i=0;i<n;i++)g.tri(b1[i],b1[(i+1)%n],c,ref)}
}
const Q4=Math.PI/4;
const ORN={
 copper(g,R,m){const n=Math.max(1,Math.round(3*m.k)),rr=(a,b)=>a+(b-a)*R();
  for(let i=0;i<n;i++){const th=R()*6.283,d=i?.17*m.sp:0,r=rr(.15,.22)*m.s*(i?.85:1);dome(g,[m.c[0]+Math.cos(th)*d,m.c[1]+Math.sin(th)*d,-.02],r,r*.72,7,2,.12,R)}},
 tin(g,R,m){const n=Math.max(2,Math.round(11*m.k)),rr=(a,b)=>a+(b-a)*R();
  for(let i=0;i<n;i++){const rad=.074*m.s*Math.sqrt(i+.2),th=i*2.4,r=rr(.045,.068)*m.s;dome(g,[m.c[0]+Math.cos(th)*rad,m.c[1]+Math.sin(th)*rad,-.01],r,r*1.05,6,2,.04,R)}},
 iron(g,R,m){const n=Math.max(1,Math.round(3*m.k)),rr=(a,b)=>a+(b-a)*R(),ang=rr(.45,.85);
  for(let i=0;i<n;i++){const off=(i-(n-1)/2)*.2*m.s,sl=rr(-.06,.06);
   prism(g,[m.c[0]-Math.sin(ang)*off+Math.cos(ang)*sl,m.c[1]+Math.cos(ang)*off+Math.sin(ang)*sl,0],[0,0,1],{sides:4,rot:Q4,spin:ang-1.5708,r1:rr(.36,.44)*m.s,r2:.09*m.s,len:rr(.045,.1)*Math.sqrt(m.s),taper:.88,tip:'flat'})}},
 lead(g,R,m){const n=Math.max(1,Math.round(2.6*m.k)),rr=(a,b)=>a+(b-a)*R(),pos=[[-.09,-.13],[.1,.1],[-.15,.17]];
  for(let i=0;i<n;i++)prism(g,[m.c[0]+pos[i][0]*m.sp,m.c[1]+pos[i][1]*m.sp,0],[0,0,1],{sides:4,rot:Q4,spin:rr(-.2,.2),r1:rr(.23,.27)*m.s,r2:rr(.16,.19)*m.s,len:rr(.075,.115)*Math.sqrt(m.s),taper:.74,tip:'flat'})},
 quartz(g,R,m){const n=Math.max(1,Math.round(5*m.k)),rr=(a,b)=>a+(b-a)*R(),t0=R()*6.283;
  for(let i=0;i<n;i++){const th=t0+i*2.4,tl=i?rr(.3,.85):.1,r=rr(.045,.066)*m.s*(i?1:1.2);
   prism(g,[m.c[0]+Math.cos(th)*.05*m.sp,m.c[1]+Math.sin(th)*.05*m.sp,0],[Math.cos(th)*tl,Math.sin(th)*tl,1],{sides:6,r1:r,len:rr(.16,.3)*m.s*(i?1:1.2),taper:.82,tip:'point',tipLen:r*1.8})}},
 coal(g,R,m){const n=Math.max(2,Math.round(6*m.k)),rr=(a,b)=>a+(b-a)*R();
  for(let i=0;i<n;i++){const r=rr(.12,.17)*m.s;prism(g,[m.c[0]+rr(-.13,.13)*m.sp,m.c[1]+(i-(n-1)/2)*.1*m.s,.02*m.s],[rr(-.15,.15),-.85,1],{sides:5,rot:R()*6,r1:r,r2:r*.8,len:.03,sink:0,taper:.9,tip:'flat'})}},
 salt(g,R,m){const n=Math.max(1,Math.round(5*m.k)),rr=(a,b)=>a+(b-a)*R();
  for(let i=0;i<n;i++){const a=rr(.1,.2)*m.s*(i?1:1.15),th=R()*6.283,d=i?rr(.12,.24)*m.sp:0;
   prism(g,[m.c[0]+Math.cos(th)*d,m.c[1]+Math.sin(th)*d,-a*.3],[rr(-.3,.3),rr(-.3,.3),1],{sides:4,rot:Q4,spin:R()*3,r1:a*.707,len:a,sink:0,tip:'flat'})}},
 silver(g,R,m){const st=Math.max(1,Math.round(3*m.k)),rr=(a,b)=>a+(b-a)*R(),p0=[m.c[0]-.27*m.sp+rr(-.05,.05),m.c[1]-.27*m.sp+rr(-.05,.05)];
  for(let s=0;s<st;s++){let p=p0.slice(),a=.15+s*.62+rr(-.12,.12);const segs=m.k<1?2:4;
   for(let j=0;j<segs;j++){const L=rr(.12,.17)*m.s;let q=[clamp(p[0]+Math.cos(a)*L,-.4,.4),clamp(p[1]+Math.sin(a)*L,-.4,.4)];const d=[q[0]-p[0],q[1]-p[1],0],dl=Math.hypot(d[0],d[1]);if(dl<.03)break;
    const r=.03*m.s*(1-j*.17);prism(g,[p[0],p[1],.028*m.s],d,{sides:4,rot:Q4,r1:r,len:dl+.01,sink:.01,taper:.82,tip:'flat'});
    if(j===1&&m.k>=1){const a2=a+(R()<.5?1:-1)*rr(.7,1.1),L2=.11*m.s;prism(g,[q[0],q[1],.028*m.s],[Math.cos(a2)*L2,Math.sin(a2)*L2,0],{sides:4,rot:Q4,r1:r*.7,len:L2,sink:.01,taper:.5,tip:'flat'})}
    p=q;a+=rr(-.75,.75)}}},
 gold(g,R,m){const n=Math.max(1,Math.round(6*m.k)),rr=(a,b)=>a+(b-a)*R();
  for(let i=0;i<n;i++){const r=rr(.055,.1)*m.s;dome(g,[m.c[0]+(((i%3)-1)*.25+rr(-.07,.07))*m.sp,m.c[1]+((Math.floor(i/3)-.5)*.3+rr(-.08,.08))*m.sp,-.01],r,r*.85,5,1,.32,R)}},
 jade(g,R,m){dome(g,[m.c[0],m.c[1],-.02],.33*m.s,.16*m.s,10,3,.04,R);if(m.k>=1)dome(g,[m.c[0]+.25,m.c[1]-.21,-.01],.12,.075,8,2,.04,R)},
 amethyst(g,R,m){const n=Math.max(2,Math.round(10*m.k)),rr=(a,b)=>a+(b-a)*R(),sc=g.col,sm=g.mat,se=g.emis;
  if(m.k>=1){g.col=mul(sc,.28);g.mat=3;g.emis=[0,0,0];dome(g,[m.c[0],m.c[1],0],.27*m.s,.012,8,1,.08,R);g.col=sc;g.mat=sm;g.emis=se}
  for(let i=0;i<n;i++){const th=i/n*6.283+rr(-.15,.15),rad=.2*m.s,r=rr(.042,.056)*m.s;
   prism(g,[m.c[0]+Math.cos(th)*rad,m.c[1]+Math.sin(th)*rad,0],[-Math.cos(th)*.4,-Math.sin(th)*.4,1],{sides:6,r1:r,len:rr(.06,.11)*m.s,taper:.85,tip:'point',tipLen:r*1.5})}
  if(m.k>=1)for(let i=0;i<3;i++){const th=i*2.1+R();prism(g,[m.c[0]+Math.cos(th)*.06,m.c[1]+Math.sin(th)*.06,0],[0,0,1],{sides:6,r1:.035,len:.04,taper:.85,tip:'point',tipLen:.05})}},
 topaz(g,R,m){const n=Math.max(1,Math.round(3.4*m.k)),rr=(a,b)=>a+(b-a)*R(),t=R()*6.283,T=[Math.cos(t)*.55,Math.sin(t)*.55,1];
  for(let i=0;i<n;i++){const off=(i-(n-1)/2)*.17*m.s,al=rr(-.06,.06);
   prism(g,[m.c[0]-Math.sin(t)*off+Math.cos(t)*(al-.08*m.sp),m.c[1]+Math.cos(t)*off+Math.sin(t)*(al-.08*m.sp),0],T,{sides:4,rot:Q4,spin:0,r1:.1*m.s,r2:.06*m.s,len:rr(.15,.27)*m.s,taper:.94,tip:'chisel',tipLen:.055*m.s})}},
 obsidian(g,R,m){const n=Math.max(1,Math.round(5*m.k)),rr=(a,b)=>a+(b-a)*R(),t0=R()*6.283,cx=Math.cos(t0),sy=Math.sin(t0);
  for(let i=0;i<n;i++){const k=i-(n-1)/2,fa=k*.4+rr(-.08,.08),L=rr(.11,.2)*m.s*(1-Math.abs(k)*.12);
   prism(g,[m.c[0]+cx*k*.065*m.sp,m.c[1]+sy*k*.065*m.sp,0],[cx*Math.sin(fa),sy*Math.sin(fa),Math.cos(fa)],{sides:4,spin:rr(-.3,.3),r1:.085*m.s,r2:.017*m.s,len:L,taper:.75,tip:'point',tipLen:L*.9})}}
};
function setOre(g,id,style){const M=MIN[id];g.mat=M.mat;g.col=M.lin;g.gloss=M.gloss;g.emis=M.emis||[0,0,0];g.grain=0;g.crack=0;g.jit=style===0?.14:.07;g.smooth=style===1}

class Grid{
 constructor(virtualSolid){this.m=new Map();this.vs=virtualSolid||null}
 k(x,y,z){return x+','+y+','+z}
 get(x,y,z){return this.m.get(x+','+y+','+z)}
 set(x,y,z,c){this.m.set(x+','+y+','+z,c)}
 del(x,y,z){this.m.delete(x+','+y+','+z)}
 solid(x,y,z){return this.m.has(x+','+y+','+z)||(this.vs?this.vs(x,y,z):false)}
}
const BODY={copper:.62,tin:.6,iron:.6,quartz:.8,coal:1,salt:.82,lead:.62,silver:.6,gold:.62,jade:.7,amethyst:.28,topaz:.7,obsidian:1};
function buildCell(g,grid,x,y,z,vk,stats){
 const cell=grid.get(x,y,z),rock=ROCKS[cell.rock],V=VAR[vk],seed=h3(x*3+11,y*5+7,z*7+3),R=rng(seed+.0001);
 const hid=FACES.map(F=>grid.solid(x+F.n[0],y+F.n[1],z+F.n[2]));
 g.R=R;g.org=[x,y,z];g.frame=null;g.full=false;g.cap=false;g.warp=vk==='B'?null:fieldWarp(vk,[x,y,z]);
 g.seed=seed*10;g.smooth=vk==='B';
 if(cell.ore){setOre(g,cell.ore,V.style);g.col=mul(MIN[cell.ore].lin,BODY[cell.ore]);g.gloss*=.35;if(cell.ore==='coal')g.col=[.02,.02,.023];if(cell.ore==='obsidian')g.col=[.016,.008,.024];if(cell.ore==='amethyst'){g.mat=3;g.emis=[0,0,0];g.gloss=.2}}
 else{g.mat=0;g.grain=rock.grain;g.gloss=rock.gloss;g.col=[rock.lin[0]*V.tint[0],rock.lin[1]*V.tint[1],rock.lin[2]*V.tint[2]];g.jit=rock.fused?.02:V.jit;const lk=cell.leak||0;g.emis=[.85*lk,.95*lk,1.1*lk]}
 g.crack=cell.crack||0;
 const t0=g.tris,H=.6;
 if(vk==='B')chunkRound(g,hid,H,.22,.08,R);
 else chunkGrid(g,hid,vk==='A'?2:4,(F,a,b)=>{let o=1;if(Math.abs(a)>.49&&grid.solid(x+F.n[0]+Math.sign(a)*F.u[0],y+F.n[1]+Math.sign(a)*F.u[1],z+F.n[2]+Math.sign(a)*F.u[2]))o=.5;if(Math.abs(b)>.49&&grid.solid(x+F.n[0]+Math.sign(b)*F.v[0],y+F.n[1]+Math.sign(b)*F.v[1],z+F.n[2]+Math.sign(b)*F.v[2]))o=Math.min(o,.5);return o});
 if(stats)stats.chunk=g.tris-t0;
 const off=vk==='B'?H-.035:.5;
 for(let f=0;f<6;f++){if(hid[f])continue;const F=FACES[f];g.frame={o:mul(F.n,off),u:F.u,v:F.v,n:F.n};
  const R2=rng(h3(x*7+f*13+1,y*3+f,z*5+2)+.0003);g.R=R2;
  if(cell.ore){const t1=g.tris;setOre(g,cell.ore,V.style);g.crack=0;ORN[cell.ore](g,R2,{k:1.15,s:1.3,sp:1.25,c:[(R2()-.5)*.06,(R2()-.5)*.06]});if(stats)stats.orn=g.tris-t1}
  else if(!rock.fused&&rock.grain<4){
   const dirs=[[F.u,1,0],[F.u,-1,0],[F.v,0,1],[F.v,0,-1]];
   for(const d of dirs){const sg=d[1]||d[2],nb=grid.get(x+d[0][0]*sg,y+d[0][1]*sg,z+d[0][2]*sg);
    if(nb&&nb.ore&&(cell.trace||R2()<.6)){setOre(g,nb.ore,V.style);g.crack=0;ORN[nb.ore](g,R2,{k:.34,s:.42,sp:.5,c:[d[1]*.27+(R2()-.5)*.14,d[2]*.27+(R2()-.5)*.14]});break}}}}
 g.frame=null;g.warp=null;
}
function buildPiece(vk,ore,rockId,seed){
 const g=new Geo(),R=rng(seed+.01),V=VAR[vk];g.R=R;g.full=true;g.cap=true;
 g.frame={o:[0,0,0],u:[1,0,0],v:[0,0,-1],n:[0,1,0]};
 if(ore){setOre(g,ore,V.style);ORN[ore](g,R,{k:ore==='tin'?.3:ore==='coal'?.34:ore==='silver'?.5:ore==='amethyst'?.3:ore==='obsidian'?.4:.2,s:({jade:.36,iron:.36,quartz:.5,lead:.42,coal:.5,topaz:.55,silver:.75,salt:.7,gold:.9,copper:.55})[ore]||.62,sp:.4,c:[0,0]})}
 else{const rk=ROCKS[rockId];g.mat=0;g.grain=0;g.col=mul(rk.lin,1.05);g.gloss=rk.gloss;g.jit=.2;g.smooth=vk==='B';g.seed=seed*10;const r=.05+R()*.04;dome(g,[0,0,0],r,r*.8,5,1,.35,R)}
 return new Float32Array(g.a);
}

const VS=`#version 300 es
layout(location=0) in vec3 aP;layout(location=1) in vec3 aN;layout(location=2) in vec3 aC;layout(location=3) in vec3 aL;layout(location=4) in vec4 aA;layout(location=5) in vec4 aB;layout(location=6) in vec3 aE;
uniform mat4 uVP,uM;out vec3 vW,vN,vC,vL,vE,vO;out vec4 vA,vB;
void main(){vec4 w=uM*vec4(aP,1.);vW=w.xyz;vO=aP;vN=mat3(uM)*aN;vC=aC;vL=aL;vA=aA;vB=aB;vE=aE;gl_Position=uVP*w;}`;
const FS=`#version 300 es
precision highp float;
in vec3 vW,vN,vC,vL,vE,vO;in vec4 vA,vB;
uniform vec3 uCam,uLamp,uLdir;uniform int uLight,uStyle,uGray;uniform float uTime,uEnv,uInt,uGrid;uniform vec4 uHit,uAim;
out vec4 o;
float h21(vec2 p){p=fract(p*vec2(123.34,456.21));p+=dot(p,p+45.32);return fract(p.x*p.y);}
float h31(vec3 p){p=fract(p*vec3(.1031,.1030,.0973));p+=dot(p,p.yxz+33.33);return fract((p.x+p.y)*p.z);}
float vn2(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(h21(i),h21(i+vec2(1,0)),f.x),mix(h21(i+vec2(0,1)),h21(i+vec2(1,1)),f.x),f.y);}
float voroE(vec2 p){vec2 n=floor(p),f=fract(p);vec2 mg=vec2(0),mr=vec2(0);float md=8.;
 for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){vec2 g=vec2(float(i),float(j));vec2 q=vec2(h21(n+g),h21(n+g+17.3));vec2 r=g+q-f;float d=dot(r,r);if(d<md){md=d;mr=r;mg=g;}}
 md=8.;
 for(int j=-2;j<=2;j++)for(int i=-2;i<=2;i++){vec2 g=mg+vec2(float(i),float(j));vec2 q=vec2(h21(n+g),h21(n+g+17.3));vec2 r=g+q-f;if(dot(mr-r,mr-r)>1e-5)md=min(md,dot(.5*(mr+r),normalize(r-mr)));}
 return md;}
float grain(int id,vec2 uv,float sd){
 if(id==0){vec2 p=uv*5.+sd*3.,i=floor(p),f=fract(p);vec2 c=vec2(h21(i+3.1),h21(i+7.7))*.6+.2;return step(.74,h21(i+1.3))*(1.-smoothstep(.05,.13,length(f-c)))*.7;}
 if(id==1){float y=uv.y*4.+vn2(vec2(uv.x*3.,sd))*.5+sd;return 1.-smoothstep(0.,.09,abs(fract(y)-.5));}
 if(id==2)return 1.-smoothstep(0.,.05,voroE(uv*3.2+sd));
 if(id==3){float x=uv.x*6.+vn2(vec2(uv.y*2.,sd))*.35+sd;float l=1.-smoothstep(0.,.11,abs(fract(x)-.5));float br=step(.72,h21(vec2(floor(x+.5),floor(uv.y*3.+sd))));float yb=1.-smoothstep(0.,.035,abs(fract(uv.y*3.+sd)-.5));return max(l,yb*br);}
 if(id==4||id==5){float k=id==4?1.:1.8;float w=uv.y*2.6*k+2.2*vn2(uv*1.1*k)+.8*vn2(uv*2.7*k+5.);float l=1.-smoothstep(0.,id==4?.16:.11,abs(fract(w)-.5));return l;}
 return 0.;}
void main(){
 vec3 N=normalize(vN),V=normalize(uCam-vW);
 int mat=int(vA.x+.5);float ao=vA.y,edge=vA.z,hh=vA.w,gloss=vB.w,sd=vB.z;
 vec3 alb=vC,emis=vec3(0.);
 vec3 m=abs(vL);vec2 uv,uo;float te;
 if(m.x>m.y&&m.x>m.z){uv=vL.zy;uo=vO.zy;te=max(m.y,m.z);}else if(m.y>m.z){uv=vL.xz;uo=vO.xz;te=max(m.x,m.z);}else{uv=vL.xy;uo=vO.xy;te=max(m.x,m.y);}
 bool body=edge>.5;int gid=int(vB.x+.5);
 if(mat==0){
  float g=grain(gid,uo,0.),g2=grain(gid,uo+vec2(.012,.018),0.);
  alb*=1.-.55*g;alb+=clamp(g2-g,0.,1.)*(.02+.3*alb);
  if(gid==5)emis+=vec3(.5,.14,.8)*g*.3;
  if(gid==6)alb*=.7+.9*vn2(uo*3.);
 }
 if(body){
  float cs=vB.y;
  if(cs>.5){vec2 cu=uv+(vec2(h21(vec2(sd,1.)),h21(vec2(sd,2.)))-.5)*.2;float e=voroE(cu*4.2+sd*3.);float reach=.08+cs*.15;float ln=(1.-smoothstep(0.,.016+.01*cs,e))*(1.-smoothstep(reach-.1,reach,length(cu)));alb=mix(alb,alb*.1+vec3(.004),ln*.9);}
  float ln=1.-smoothstep(.003,.019,.5-te+(vn2(uo*11.)-.5)*.014);
  float gs=uGrid,ga=0.;if(uAim.w>0.&&length(vW-vL-uAim.xyz)<.45)ga=uAim.w;
  if(mat==0&&gid==6)gs=0.;
  float lum=dot(alb,vec3(.333));vec3 lc2=lum<.05?alb*2.2+vec3(.035):alb*.3;
  alb=mix(alb,lc2,ln*gs);alb=mix(alb,alb*1.7+vec3(.07),(1.-smoothstep(.006,.03,.5-te))*ga);
  if(mat==0){float vein=(1.-smoothstep(0.,.012,voroE(uo*2.3+3.)))*smoothstep(.45,.6,vn2(uo*1.3+8.));emis+=vE*(ln*.8+vein*.45);}
 }
 if(uStyle>0){
  float st=vn2(vO.xy*vec2(2.4,7.)+vO.z*5.),st2=vn2(vO.zy*vec2(8.,3.)+vO.x*4.+7.);
  float tone=floor((st*.65+st2*.35)*4.)/4.;
  if(uStyle==1)alb*=.82+.36*tone;else alb*=.9+.2*tone;
 }
 bool shapeOnly=uGray==2;
 if(shapeOnly){if(mat!=0){alb=vec3(.62);mat=3;gloss=0.;}else alb=vec3(dot(alb,vec3(.333)));emis=vec3(0.);}
 vec3 L,lc,amb;float att=1.;
 if(uLight==0){vec3 d=uLamp-vW;float dl=length(d);L=d/dl;att=pow(clamp(1.-dl/9.,0.,1.),2.2);lc=vec3(1.,.84,.62)*3.4;amb=vec3(.03,.035,.05);}
 else if(uLight==1){L=normalize(vec3(.3,.85,.42));lc=vec3(1.,.96,.88)*2.2;amb=mix(vec3(.32,.3,.27),vec3(.42,.55,.7),N.y*.5+.5);}
 else{L=uLdir;lc=vec3(1.,.98,.95)*1.9;amb=mix(vec3(.14,.14,.15),vec3(.4,.42,.48),N.y*.5+.5);}
 lc*=uInt;amb*=uInt;
 float ndl=dot(N,L),dif=max(ndl,0.);vec3 H=normalize(L+V);float ndh=max(dot(N,H),0.),ndv=max(dot(N,V),0.);
 float aoD=mix(.05,1.,ao*ao),aoA=mix(.1,1.,ao);
 vec3 c;float ga=0.;
 if(mat==0){if(uStyle==1)dif=smoothstep(0.,.85,dif);c=alb*(amb*aoA+lc*att*dif*aoD)+lc*att*pow(ndh,40.)*gloss*.5*aoD;if(gloss>.8){vec3 R=reflect(-V,N);c+=vec3(.5,.55,.65)*smoothstep(-.2,.9,R.y)*uEnv*.12;}}
 else if(mat==1){vec3 R=reflect(-V,N);float env=smoothstep(-.3,.8,R.y)*.8+.2*vn2(R.xz*3.);float sp=pow(ndh,mix(10.,120.,gloss));
  c=alb*(amb*aoA+lc*att*dif*aoD*mix(.9,.45,gloss))+alb*lc*att*sp*(.6+2.4*gloss)*aoD+alb*env*uEnv*(.25+.9*gloss)*aoA;ga=sp*gloss*att*.3;}
 else if(mat==2||mat==4){vec3 a2=mix(alb*.62,alb*1.05+.04,hh);float wrap=clamp((ndl+.7)/1.7,0.,1.),fr=pow(1.-ndv,2.5),back=max(-ndl,0.);float sp=pow(ndh,180.)*gloss;
  c=a2*(amb*1.4*aoA+lc*att*(wrap*.7+back*.35)*aoD)+a2*lc*att*fr*.5+lc*att*sp*.4;ga=sp*att*.35;
  if(mat==4)emis+=vE*(.5+.5*hh)*(.85+.15*sin(uTime*2.+sd*40.));}
 else if(mat==3){c=alb*(amb*aoA+lc*att*dif*aoD)+lc*att*pow(ndh,24.)*gloss*.6;}
 else{float fk=step(.986,h31(floor(vL*60.)+floor(sd*7.)));float tw=pow(ndh,3.);
  c=alb*(amb*aoA+lc*att*dif*aoD)+lc*att*pow(ndh,60.)*gloss*1.3+vE*fk*lc*att*(.25+tw*1.3);
  if(gloss>.6){emis+=vE*fk*.9;c+=vE*lc*att*pow(1.-ndv,3.)*.12;}}
 if(shapeOnly)emis=vec3(0.);
 c+=alb*.7*uHit.w*step(length(vW-vL-uHit.xyz),.4);
 c+=emis;
 c=1.-exp(-c*1.25);c=pow(c,vec3(1./2.2));
 if(uGray>0)c=vec3(dot(c,vec3(.299,.587,.114)));
 o=vec4(c,clamp(ga+dot(emis,vec3(.45)),0.,1.));
}`;
const PVS=`#version 300 es
out vec2 uv;void main(){vec2 p=vec2(float((gl_VertexID<<1)&2),float(gl_VertexID&2));uv=p;gl_Position=vec4(p*2.-1.,0.,1.);}`;
const PFS=`#version 300 es
precision highp float;in vec2 uv;uniform sampler2D uT,uB;uniform int uMode;uniform vec2 uDir;uniform float uBloom;out vec4 o;
void main(){
 if(uMode==0){vec4 t=texture(uT,uv);o=vec4(t.rgb*t.a,1.);}
 else if(uMode==1){vec3 s=texture(uT,uv).rgb*.227;s+=(texture(uT,uv+uDir*1.385).rgb+texture(uT,uv-uDir*1.385).rgb)*.316;s+=(texture(uT,uv+uDir*3.231).rgb+texture(uT,uv-uDir*3.231).rgb)*.07;o=vec4(s,1.);}
 else{vec3 c=texture(uT,uv).rgb+texture(uB,uv).rgb*uBloom;vec2 q=uv-.5;c*=1.-dot(q,q)*.35;o=vec4(c,1.);}
}`;

function persp(fovy,asp,n,f){const t=1/Math.tan(fovy/2);return new Float32Array([t/asp,0,0,0,0,t,0,0,0,0,(f+n)/(n-f),-1,0,0,2*f*n/(n-f),0])}
function ortho(w,h,n,f){return new Float32Array([2/w,0,0,0,0,2/h,0,0,0,0,2/(n-f),0,0,0,(f+n)/(n-f),1])}
function look(eye,fwd,up){const f=norm(fwd),s=norm(cross(f,up)),u=cross(s,f);return new Float32Array([s[0],u[0],-f[0],0,s[1],u[1],-f[1],0,s[2],u[2],-f[2],0,-dot(s,eye),-dot(u,eye),dot(f,eye),1])}
function mmul(a,b){const o=new Float32Array(16);for(let c=0;c<4;c++)for(let r=0;r<4;r++){let s=0;for(let k=0;k<4;k++)s+=a[k*4+r]*b[c*4+k];o[c*4+r]=s}return o}
function model(pos,yaw,pitch,sc){const cy=Math.cos(yaw),sy=Math.sin(yaw),cp=Math.cos(pitch),sp=Math.sin(pitch),s=sc||1;
 return new Float32Array([cy*s,sp*sy*s,-cp*sy*s,0,0,cp*s,sp*s,0,sy*s,-sp*cy*s,cp*cy*s,0,pos[0],pos[1],pos[2],1])}
const IDENT=new Float32Array([1,0,0,0,0,1,0,0,0,0,1,0,0,0,0,1]);

class View{
 constructor(canvas){
  this.cv=canvas;const gl=this.gl=canvas.getContext('webgl2',{antialias:false,alpha:false});if(!gl)throw new Error('webgl2');
  this.prog=this.mk(VS,FS);this.post=this.mk(PVS,PFS);this.items=[];this.w=0;this.h=0;
  this.U={};for(const n of['uVP','uM','uCam','uLamp','uLdir','uLight','uStyle','uGray','uTime','uEnv','uInt','uHit','uGrid','uAim'])this.U[n]=gl.getUniformLocation(this.prog,n);
  this.PU={};for(const n of['uT','uB','uMode','uDir','uBloom'])this.PU[n]=gl.getUniformLocation(this.post,n);
  this.evao=gl.createVertexArray();
 }
 mk(vs,fs){const gl=this.gl,p=gl.createProgram();for(const[t,s]of[[gl.VERTEX_SHADER,vs],[gl.FRAGMENT_SHADER,fs]]){const sh=gl.createShader(t);gl.shaderSource(sh,s);gl.compileShader(sh);if(!gl.getShaderParameter(sh,gl.COMPILE_STATUS))throw new Error(gl.getShaderInfoLog(sh));gl.attachShader(p,sh)}
  gl.linkProgram(p);if(!gl.getProgramParameter(p,gl.LINK_STATUS))throw new Error(gl.getProgramInfoLog(p));return p}
 item(data,dyn){const gl=this.gl,vao=gl.createVertexArray(),buf=gl.createBuffer();gl.bindVertexArray(vao);gl.bindBuffer(gl.ARRAY_BUFFER,buf);
  const sz=[3,3,3,3,4,4,3];let off=0;for(let i=0;i<7;i++){gl.enableVertexAttribArray(i);gl.vertexAttribPointer(i,sz[i],gl.FLOAT,false,STRIDE*4,off*4);off+=sz[i]}
  const it={vao,buf,count:0,model:IDENT,style:0,dyn};this.upload(it,data);gl.bindVertexArray(null);return it}
 upload(it,data){const gl=this.gl;gl.bindBuffer(gl.ARRAY_BUFFER,it.buf);gl.bufferData(gl.ARRAY_BUFFER,data,it.dyn?gl.DYNAMIC_DRAW:gl.STATIC_DRAW);it.count=data.length/STRIDE}
 free(){const gl=this.gl;for(const it of this.items){gl.deleteBuffer(it.buf);gl.deleteVertexArray(it.vao)}this.items=[]}
 tex(w,h){const gl=this.gl,t=gl.createTexture();gl.bindTexture(gl.TEXTURE_2D,t);gl.texStorage2D(gl.TEXTURE_2D,1,gl.RGBA8,w,h);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
  const f=gl.createFramebuffer();gl.bindFramebuffer(gl.FRAMEBUFFER,f);gl.framebufferTexture2D(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.TEXTURE_2D,t,0);return{t,f,w,h}}
 resize(){const cv=this.cv,dpr=Math.min(window.devicePixelRatio||1,2);let w=Math.round(cv.clientWidth*dpr),h=Math.round(cv.clientHeight*dpr);if(w>1800){h=Math.round(h*1800/w);w=1800}
  if(w<2||h<2)return false;if(w===this.w&&h===this.h)return true;const gl=this.gl;
  if(this.ms){gl.deleteFramebuffer(this.ms.f);gl.deleteRenderbuffer(this.ms.c);gl.deleteRenderbuffer(this.ms.d);for(const x of[this.full,this.b1,this.b2]){gl.deleteTexture(x.t);gl.deleteFramebuffer(x.f)}}
  cv.width=this.w=w;cv.height=this.h=h;
  const f=gl.createFramebuffer(),c=gl.createRenderbuffer(),d=gl.createRenderbuffer(),smp=Math.min(4,gl.getParameter(gl.MAX_SAMPLES));
  gl.bindFramebuffer(gl.FRAMEBUFFER,f);gl.bindRenderbuffer(gl.RENDERBUFFER,c);gl.renderbufferStorageMultisample(gl.RENDERBUFFER,smp,gl.RGBA8,w,h);gl.framebufferRenderbuffer(gl.FRAMEBUFFER,gl.COLOR_ATTACHMENT0,gl.RENDERBUFFER,c);
  gl.bindRenderbuffer(gl.RENDERBUFFER,d);gl.renderbufferStorageMultisample(gl.RENDERBUFFER,smp,gl.DEPTH_COMPONENT24,w,h);gl.framebufferRenderbuffer(gl.FRAMEBUFFER,gl.DEPTH_ATTACHMENT,gl.RENDERBUFFER,d);
  this.ms={f,c,d};this.full=this.tex(w,h);const bw=Math.max(2,w>>2),bh=Math.max(2,h>>2);this.b1=this.tex(bw,bh);this.b2=this.tex(bw,bh);return true}
 draw(o){
  if(!this.resize())return;const gl=this.gl,U=this.U;
  gl.bindFramebuffer(gl.FRAMEBUFFER,this.ms.f);gl.viewport(0,0,this.w,this.h);gl.clearColor(o.bg[0],o.bg[1],o.bg[2],0);gl.clear(gl.COLOR_BUFFER_BIT|gl.DEPTH_BUFFER_BIT);gl.enable(gl.DEPTH_TEST);gl.disable(gl.CULL_FACE);
  gl.useProgram(this.prog);gl.uniformMatrix4fv(U.uVP,false,o.vp);gl.uniform3fv(U.uCam,o.cam);gl.uniform3fv(U.uLamp,o.lamp||o.cam);gl.uniform3fv(U.uLdir,o.ldir||[0,1,0]);
  gl.uniform1i(U.uLight,o.light);gl.uniform1i(U.uGray,o.gray||0);gl.uniform1f(U.uTime,o.time);gl.uniform1f(U.uEnv,o.env);gl.uniform1f(U.uInt,o.int||1);gl.uniform4fv(U.uHit,o.hit||[0,0,0,0]);gl.uniform1f(U.uGrid,GRID[state.grid]);gl.uniform4fv(U.uAim,o.aim||[0,0,0,0]);
  for(const it of this.items.filter(i=>!i.overlay).concat(this.items.filter(i=>i.overlay))){if(!it.count)continue;if(it.overlay)gl.disable(gl.DEPTH_TEST);gl.uniformMatrix4fv(U.uM,false,it.model);gl.uniform1i(U.uStyle,it.style);gl.bindVertexArray(it.vao);gl.drawArrays(gl.TRIANGLES,0,it.count)}
  gl.bindFramebuffer(gl.READ_FRAMEBUFFER,this.ms.f);gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER,this.full.f);gl.blitFramebuffer(0,0,this.w,this.h,0,0,this.w,this.h,gl.COLOR_BUFFER_BIT,gl.NEAREST);
  gl.disable(gl.DEPTH_TEST);gl.useProgram(this.post);gl.bindVertexArray(this.evao);const P=this.PU;gl.uniform1i(P.uT,0);gl.uniform1i(P.uB,1);
  const pass=(dst,src,mode,dx,dy)=>{gl.bindFramebuffer(gl.FRAMEBUFFER,dst?dst.f:null);gl.viewport(0,0,dst?dst.w:this.w,dst?dst.h:this.h);gl.activeTexture(gl.TEXTURE0);gl.bindTexture(gl.TEXTURE_2D,src.t);gl.uniform1i(P.uMode,mode);gl.uniform2f(P.uDir,dx||0,dy||0);gl.drawArrays(gl.TRIANGLES,0,3)};
  const b1=this.b1,b2=this.b2;pass(b1,this.full,0);
  for(const k of[1,2.2]){pass(b2,b1,1,k/b1.w,0);pass(b1,b2,1,0,k/b1.h)}
  gl.activeTexture(gl.TEXTURE1);gl.bindTexture(gl.TEXTURE_2D,b1.t);gl.uniform1f(P.uBloom,o.bloom==null?1.1:o.bloom);pass(null,this.full,2);gl.activeTexture(gl.TEXTURE1);gl.bindTexture(gl.TEXTURE_2D,null);gl.activeTexture(gl.TEXTURE0);
 }
}

const state={v:'A',light:0,grid:2,aim:true};
const GRID=[0,.22,.45,.8];
const views=[];
const SHOT=(location.hash.match(/^#shot-(.+)$/)||[])[1];
const shot=SHOT?SHOT.split('-'):null;

const CODE={r:['rock'],h:['hardrock'],b:['blackrock'],i:['ironrock'],g:['gate'],G:['gate2'],X:['bedrock'],cu:['rock','copper'],sn:['rock','tin'],fe:['blackrock','iron'],qz:['hardrock','quartz'],co:['rock','coal'],sa:['rock','salt'],pb:['hardrock','lead'],ag:['rock','silver'],au:['rock','gold'],jd:['ironrock','jade'],am:['rock','amethyst'],tp:['rock','topaz'],ob:['ironrock','obsidian']};
const FRONT=[['co','co','r','qz','h'],['cu','cu','r','sn','qz'],['r','cu','sa','sn','sn']];
const LEFT=[['h','pb','b','b'],['pb','pb','fe','b'],['h','sa','fe','fe']];
const RIGHT=[['ag','r','am','i'],['ag','au','am','ob'],['au','au','tp','ob']];
const FLOOR=[['r','tp','tp','r','jd'],['co','r','r','r','jd'],['r','r','r','cu','r'],['r','qz','r','r','r']];
const CEIL=[['r','am','r','ob','i'],['qz','r','r','ob','i'],['r','r','ag','r','r'],['r','r','r','sn','r']];
const BACK=[['r','r','r','g','G'],['r','r','r','g','G'],['r','r','h','g','X']];

class Wall{
 constructor(stage){
  this.stage=stage;this.cv=stage.querySelector('canvas');this.view=new View(this.cv);this.id='wall';
  this.yaw=0;this.pitch=-.02;this.pos=[0,1.1,.9];this.hit=[0,0,0,0];this.shake=0;this.debris=[];this.pieceCache=new Map();this.dirtyV=true;this.vis=false;
  this.msg=stage.querySelector('.msg');
  let down=null;const cv=this.cv;
  cv.addEventListener('pointerdown',e=>{down={x:e.clientX,y:e.clientY,yaw:this.yaw,pitch:this.pitch,moved:false};cv.setPointerCapture(e.pointerId)});
  cv.addEventListener('pointermove',e=>{const r0=cv.getBoundingClientRect();this.ptr=[(e.clientX-r0.left)/r0.width,(e.clientY-r0.top)/r0.height];if(!down)return;const dx=e.clientX-down.x,dy=e.clientY-down.y;if(Math.abs(dx)+Math.abs(dy)>6)down.moved=true;if(down.moved){this.yaw=down.yaw-dx*.005;this.pitch=clamp(down.pitch+dy*.005,-1.35,1.35)}});
  cv.addEventListener('pointerup',e=>{if(down&&!down.moved){const r=cv.getBoundingClientRect();this.click((e.clientX-r.left)/r.width,(e.clientY-r.top)/r.height)}down=null});
  cv.addEventListener('pointercancel',()=>{down=null});cv.addEventListener('pointerleave',()=>{this.ptr=null});
  this.reset();
 }
 reset(){
  const g=this.grid=new Grid((x,y,z)=>x<-5||x>5||y<-3||y>5||z<-4||z>5);
  for(let x=-5;x<=5;x++)for(let y=-3;y<=5;y++)for(let z=-4;z<=5;z++){
   if(x>=-2&&x<=2&&y>=0&&y<=2&&z>=-1&&z<=2)continue;
   const cx=clamp(x,-3,3),cy=clamp(y,-1,3),cz=clamp(z,-2,3);let code='r';
   const inX=cx>-3&&cx<3,inY=cy>-1&&cy<3,inZ=cz>-2&&cz<3;
   if(cz===-2&&inX&&inY)code=FRONT[2-cy][cx+2];else if(cx===-3&&inY&&inZ)code=LEFT[2-cy][cz+1];else if(cx===3&&inY&&inZ)code=RIGHT[2-cy][cz+1];
   else if(cy===-1&&inX&&inZ)code=FLOOR[cz+1][cx+2];else if(cy===3&&inX&&inZ)code=CEIL[cz+1][cx+2];else if(cz===3&&inX&&inY)code=BACK[2-cy][cx+2];
   const deep=(cx!==x||cy!==y||cz!==z);let c=CODE[code],cell={rock:c[0],ore:c[1]||null,dmg:0,crack:0,leak:0};
   if(deep&&h3(x,y,z)>.55)cell.ore=null;
   if(z===3&&inX&&inY&&x<=0)cell.leak=.45;
   if(z>=4&&inX&&inY&&x<=0){cell.rock='gate';cell.ore=null;cell.leak=1}
   if(y<=-3)cell={rock:'bedrock',ore:null,dmg:0,crack:0,leak:0};
   g.set(x,y,z,cell)}
  this.cellGeo=new Map();this.debris=[];this.dirtyV=true;
 }
 visibleCell(x,y,z){const g=this.grid;for(let a=-1;a<=1;a++)for(let b=-1;b<=1;b++)for(let c=-1;c<=1;c++)if((a||b||c)&&!g.solid(x+a,y+b,z+c))return true;return false}
 rebuildCell(x,y,z){const k=this.grid.k(x,y,z);if(!this.grid.get(x,y,z)||!this.visibleCell(x,y,z)){this.cellGeo.delete(k);return}
  const g=new Geo();buildCell(g,this.grid,x,y,z,state.v);this.cellGeo.set(k,new Float32Array(g.a))}
 concat(){let n=0;for(const a of this.cellGeo.values())n+=a.length;const out=new Float32Array(n);let o=0;for(const a of this.cellGeo.values()){out.set(a,o);o+=a.length}
  if(!this.sItem){this.sItem=this.view.item(out,false);this.dItem=this.view.item(new Float32Array(0),true);this.view.items=[this.sItem,this.dItem]}else this.view.upload(this.sItem,out);
  this.sItem.style=this.dItem.style=VAR[state.v].style}
 rebuildAll(){this.cellGeo.clear();this.pieceCache.clear();for(const k of this.grid.m.keys()){const p=k.split(',').map(Number);this.rebuildCell(p[0],p[1],p[2])}this.concat();this.dirtyV=false}
 fwd(){return[Math.sin(this.yaw)*Math.cos(this.pitch),Math.sin(this.pitch),-Math.cos(this.yaw)*Math.cos(this.pitch)]}
 ray(o,d,max){const p=[o[0]+.5,o[1]+.5,o[2]+.5],c=p.map(Math.floor),st=d.map(x=>x>0?1:-1),tD=d.map(x=>Math.abs(1/(x||1e-9))),tM=[0,1,2].map(i=>(d[i]>0?c[i]+1-p[i]:p[i]-c[i])*tD[i]);
  for(let n=0;n<40;n++){if(this.grid.get(c[0],c[1],c[2]))return c;const i=tM[0]<tM[1]?(tM[0]<tM[2]?0:2):(tM[1]<tM[2]?1:2);if(tM[i]>max)return null;c[i]+=st[i];tM[i]+=tD[i]}return null}
 pick(u,v){const asp=this.cv.clientWidth/this.cv.clientHeight,t=Math.tan(this.fov()/2),f=this.fwd(),s=norm(cross(f,[0,1,0])),up=cross(s,f);
  const d=norm(add(add(f,mul(s,(u*2-1)*t*asp)),mul(up,(1-v*2)*t)));return this.ray(this.pos,d,3.6)}
 click(u,v){const c=this.pick(u,v);if(c)this.strike(c)}
 fov(){return 62*Math.PI/180}
 piece(ore,rock){const k=(ore||rock)+(ore?'':'#')+Math.floor(Math.random()*3);let a=this.pieceCache.get(k);if(!a){a=buildPiece(state.v,ore,rock,h3(k.length*17,k.charCodeAt(0),k.charCodeAt(k.length-1)));this.pieceCache.set(k,a)}return a}
 spawn(c,mesh,keep,n,speed){const tc=sub(this.pos,c),ab=tc.map(Math.abs),ax=ab[0]>ab[1]&&ab[0]>ab[2]?0:(ab[1]>ab[2]?1:2),inside=!this.grid.get(c[0],c[1],c[2]);
  for(let i=0;i<n;i++){const toCam=norm(tc),r=()=>Math.random()-.5,sp=[c[0]+r()*.6,c[1]+r()*.6,c[2]+r()*.6];if(!inside)sp[ax]=c[ax]+Math.sign(tc[ax])*.6;
  this.debris.push({p:sp,v:[toCam[0]*speed*(.4+Math.random())+r()*1.4,1.2+Math.random()*2.2,toCam[2]*speed*(.4+Math.random())+r()*1.4],ax:norm([r(),r(),r()]),ang:Math.random()*6,w:(Math.random()-.5)*16,mesh:typeof mesh==='function'?mesh():mesh,keep,life:0,rad:.05,rest:false,sc:1})}}
 strike(c){const g=this.grid,cell=g.get(c[0],c[1],c[2]);if(!cell)return;const rock=ROCKS[cell.rock];
  this.hit=[c[0],c[1],c[2],1];this.shake=1;
  if(rock.hits===Infinity){this.say('깨지지 않는 암반임');this.spawn(c,()=>this.piece(null,'bedrock'),false,2,1);return}
  const need=cell.ore?({salt:1,coal:2}[cell.ore]||rock.hits+1):rock.hits;cell.dmg++;
  this.spawn(c,()=>this.piece(null,cell.rock),false,2,1.2);
  if(cell.dmg>=need){g.del(c[0],c[1],c[2]);this.spawn(c,()=>this.piece(null,cell.rock),false,6,1.6);
   if(cell.ore)this.spawn(c,()=>this.piece(cell.ore),true,{coal:4,copper:3,iron:3,quartz:3,topaz:3,amethyst:1}[cell.ore]||2,1.2);
   for(let a=-1;a<=1;a++)for(let b=-1;b<=1;b++)for(let d=-1;d<=1;d++)this.rebuildCell(c[0]+a,c[1]+b,c[2]+d);
   this.say((cell.ore?MIN[cell.ore].name+' ('+ROCKS[cell.rock].name+')':rock.name)+' 깨짐')}
  else{cell.crack=Math.max(1,Math.min(3,Math.ceil(3*cell.dmg/need)));this.rebuildCell(c[0],c[1],c[2]);this.say((cell.ore?MIN[cell.ore].name:rock.name)+' '+cell.dmg+'/'+need)}
  this.concat();
  const keep=this.debris.filter(d=>d.keep);if(keep.length>44)keep.slice(0,keep.length-44).forEach(d=>{d.keep=false;d.life=5.5})}
 say(t){if(this.msg){this.msg.textContent=t;this.msg.style.opacity=1;clearTimeout(this.mt);this.mt=setTimeout(()=>{this.msg.style.opacity=0},1400)}}
 step(dt){const g=this.grid;
  for(const d of this.debris){d.life+=dt;if(d.rest)continue;d.v[1]-=13*dt;const np=[d.p[0]+d.v[0]*dt,d.p[1]+d.v[1]*dt,d.p[2]+d.v[2]*dt];
   if(g.solid(Math.round(np[0]),Math.round(d.p[1]),Math.round(np[2]))){d.v[0]*=-.3;d.v[2]*=-.3;np[0]=d.p[0];np[2]=d.p[2]}
   const cy=Math.round(np[1]-d.rad);if(g.solid(Math.round(np[0]),cy,Math.round(np[2]))&&d.v[1]<=0){if(d.p[1]-d.rad<cy+.4){d.keep=false;d.life=99}np[1]=cy+.5+d.rad;if(d.v[1]>-1.2){d.rest=true;d.v=[0,0,0]}else{d.v[1]*=-.32;d.v[0]*=.55;d.v[2]*=.55;d.w*=.5}}
   else if(g.solid(Math.round(np[0]),Math.round(np[1]+d.rad),Math.round(np[2]))&&d.v[1]>0){d.v[1]*=-.3;np[1]=d.p[1]}
   d.p=np;d.ang+=d.w*dt}
  this.debris=this.debris.filter(d=>d.keep||d.life<6);
  for(const d of this.debris)d.sc=d.keep?1:clamp((6-d.life)/1.2,0,1);
  let n=0;for(const d of this.debris)n+=d.mesh.length;const out=new Float32Array(n);let o=0;
  for(const d of this.debris){const m=d.mesh,c=Math.cos(d.ang),s=Math.sin(d.ang),t=1-c,x=d.ax[0],y=d.ax[1],z=d.ax[2];
   const r=[t*x*x+c,t*x*y-s*z,t*x*z+s*y,t*x*y+s*z,t*y*y+c,t*y*z-s*x,t*x*z-s*y,t*y*z+s*x,t*z*z+c];
   out.set(m,o);for(let i=0;i<m.length;i+=STRIDE){const px=m[i]*d.sc,py=m[i+1]*d.sc,pz=m[i+2]*d.sc,nx=m[i+3],ny=m[i+4],nz=m[i+5];
    out[o+i]=d.p[0]+r[0]*px+r[1]*py+r[2]*pz;out[o+i+1]=d.p[1]+r[3]*px+r[4]*py+r[5]*pz;out[o+i+2]=d.p[2]+r[6]*px+r[7]*py+r[8]*pz;
    out[o+i+3]=r[0]*nx+r[1]*ny+r[2]*nz;out[o+i+4]=r[3]*nx+r[4]*ny+r[5]*nz;out[o+i+5]=r[6]*nx+r[7]*ny+r[8]*nz}
   o+=m.length}
  this.view.upload(this.dItem,out);
  this.hit[3]=Math.max(0,this.hit[3]-dt*6);this.shake=Math.max(0,this.shake-dt*7)}
 frame(t,dt){
  if(this.dirtyV)this.rebuildAll();this.step(dt);
  const asp=this.cv.clientWidth/this.cv.clientHeight,f=this.fwd(),s=norm(cross(f,[0,1,0])),up=cross(s,f);
  const sh=this.shake*.012,eye=[this.pos[0]+Math.sin(t*90)*sh,this.pos[1]+Math.cos(t*70)*sh,this.pos[2]];
  const vp=mmul(persp(this.fov(),asp,.05,60),look(eye,f,[0,1,0]));
  const lamp=add(add(eye,mul(s,.3)),mul(up,-.22));
  this.view.draw({vp,cam:eye,lamp,light:state.light,time:t,env:state.light?.55:.14,bg:state.light?[.5,.58,.66]:[.008,.008,.012],hit:this.hit,aim:(()=>{const c=state.aim&&this.ptr?this.pick(this.ptr[0],this.ptr[1]):null;return c?[c[0],c[1],c[2],.7]:[0,0,0,0]})(),bloom:state.light?.8:1.2})}
}

class Show{
 constructor(stage,cfg){this.stage=stage;this.cv=stage.querySelector('canvas');this.view=new View(this.cv);this.cfg=cfg;this.id=cfg.id;this.dirtyV=true;this.yaw=0;this.pitch=0;this.user=false;this.gray=0;this.rot=cfg.rot||'sway';this.vis=false;
  this.labels=document.createElement('div');this.labels.className='labels';stage.appendChild(this.labels);
  let down=null;const cv=this.cv;
  cv.addEventListener('pointerdown',e=>{down={x:e.clientX,y:e.clientY,yaw:this.yaw,pitch:this.pitch};this.user=true;cv.setPointerCapture(e.pointerId)});
  cv.addEventListener('pointermove',e=>{if(!down)return;this.yaw=down.yaw+(e.clientX-down.x)*.01;this.pitch=clamp(down.pitch+(e.clientY-down.y)*.01,-1.57,1.57)});
  cv.addEventListener('pointerup',()=>{down=null});cv.addEventListener('pointercancel',()=>{down=null});
  this.cols=0;const n0=cfg.items(state.v).length,c0=typeof cfg.cols==='function'?cfg.cols(stage.clientWidth):cfg.cols;stage.style.aspectRatio=((c0*cfg.sx)/(Math.ceil(n0/c0)*cfg.sy)).toFixed(4)}
 layout(){const cfg=this.cfg,w=this.stage.clientWidth,cols=typeof cfg.cols==='function'?cfg.cols(w):cfg.cols;if(cols===this.cols&&!this.dirtyV)return;
  this.cols=cols;const n=this.defs.length,rows=Math.ceil(n/cols),sx=cfg.sx,sy=cfg.sy;this.W=cols*sx;this.H=rows*sy;this.stage.style.aspectRatio=(this.W/this.H).toFixed(4);
  this.labels.innerHTML='';
  this.defs.forEach((d,i)=>{const c=i%cols,r=Math.floor(i/cols);d.pos=[(c-(cols-1)/2)*sx,((rows-1)/2-r)*sy+sy*.09,0];
   const el=document.createElement('div');el.className='lb';el.style.left=((c+.5)/cols*100)+'%';el.style.top=((r+1)/rows*100)+'%';el.style.width=(100/cols)+'%';el.innerHTML='<b>'+d.label+'</b>'+(d.sub?'<span>'+d.sub+'</span>':'');this.labels.appendChild(el)})}
 build(){this.view.free();this.defs=this.cfg.items(state.v);
  for(const d of this.defs){const vk=d.variant||state.v;let data;
   if(d.piece)data=buildPiece(vk,d.piece==='pebble'?null:d.piece,'rock',.37);
   else{const grid=new Grid(),g=new Geo();let cx=0,cy=0,cz=0;for(const c of d.cells){cx+=c[0];cy+=c[1];cz+=c[2]}const n=d.cells.length;
    for(const c of d.cells)grid.set(c[0],c[1],c[2],{rock:c[3],ore:c[4]||null,crack:c[5]||0,leak:c[6]||0,trace:true});
    for(const c of d.cells)buildCell(g,grid,c[0],c[1],c[2],vk);if(d.wire){const g2=new Geo();for(const c of d.cells)addWire(g2,c[0],c[1],c[2]);const b=g2.a;for(let i=0;i<b.length;i+=STRIDE){b[i]-=cx/n;b[i+1]-=cy/n;b[i+2]-=cz/n}d.it2=this.view.item(new Float32Array(b),false);d.it2.overlay=true;this.view.items.push(d.it2)}
    const a=g.a;for(let i=0;i<a.length;i+=STRIDE){a[i]-=cx/n;a[i+1]-=cy/n;a[i+2]-=cz/n}data=new Float32Array(a)}
   d.it=this.view.item(data,false);d.it.style=VAR[vk].style;this.view.items.push(d.it)}
  this.cols=0;this.layout();this.dirtyV=false}
 frame(t){if(this.dirtyV)this.build();this.layout();const cfg=this.cfg;
  let yaw,pitch;
  if(this.rot==='top'){yaw=.0;pitch=1.5708}else if(this.rot==='bottom'){yaw=0;pitch=-1.5708}else if(this.rot==='front'){yaw=0;pitch=0}
  else if(this.user){yaw=this.yaw;pitch=this.pitch}
  else if(this.rot==='spin'){yaw=t*.45;pitch=.38+.25*Math.sin(t*.31)}
  else{yaw=-.5+.42*Math.sin(t*.5);pitch=.36+.1*Math.sin(t*.37)}
  if(!this.user){this.yaw=yaw;this.pitch=pitch}
  for(const d of this.defs){d.it.model=model(d.pos,yaw,pitch,cfg.scale||1);if(d.it2)d.it2.model=d.it.model}
  const vp=mmul(ortho(this.W,this.H,.1,100),look([0,0,50],[0,0,-1],[0,1,0]));
  this.view.draw({vp,cam:[0,0,60],ldir:norm([-.45,.75,.55]),light:2,gray:this.gray,time:t,env:.5,int:cfg.int||1,bg:cfg.bg||[.07,.075,.09],bloom:cfg.bloom==null?1:cfg.bloom})}
}

const colsOf=(a,b,c)=>w=>w<520?a:w<860?b:c;
const SHOWS=[
 {id:'compare',cols:w=>w<700?1:3,sx:3.9,sy:3.1,rot:'sway',items:()=>['A','B','C'].map(v=>({variant:v,label:v+' · '+VAR[v].name,cells:[[0,0,0,'rock'],[1,0,0,'rock','copper'],[2,0,0,'hardrock'],[0,1,0,'rock','amethyst'],[1,1,0,'rock'],[2,1,0,'hardrock','quartz']]}))},
 {id:'spec',cols:colsOf(3,5,7),sx:1.85,sy:2.15,rot:'spin',items:()=>ORE_ORDER.map(id=>({label:MIN[id].name,sub:MIN[id].form,cells:[[0,0,0,MIN[id].host,id]]}))},
 {id:'grades',cols:colsOf(2,4,7),sx:2.95,sy:3.6,rot:'sway',items:()=>ROCK_ORDER.map(r=>({label:ROCKS[r].name,sub:ROCKS[r].note,cells:[[0,0,0,r],[1,0,0,r],[0,1,0,r],[1,1,0,r]]}))},
 {id:'cracks',cols:colsOf(2,4,4),sx:1.9,sy:2.1,rot:'sway',items:()=>[0,1,2,3].map(s=>({label:'일반 돌 · '+['멀쩡함','금 1단계','금 2단계','금 3단계'][s],cells:[[0,0,0,'rock',null,s]]})).concat([0,1,2,3].map(s=>({label:'구리 · '+['멀쩡함','금 1단계','금 2단계','금 3단계'][s],cells:[[0,0,0,'rock','copper',s]]})))},
 {id:'traces',cols:colsOf(1,2,4),sx:3.9,sy:2.8,rot:'sway',items:()=>['copper','quartz','amethyst','gold'].map(o=>({label:MIN[o].name+' 광맥 흔적',sub:'양옆 돌에 같은 형상의 작은 조각',cells:[[0,0,0,MIN[o].host],[1,0,0,MIN[o].host,o],[2,0,0,MIN[o].host]]}))},
 {id:'pieces',cols:colsOf(4,7,7),sx:.5,sy:.52,rot:'spin',items:()=>ORE_ORDER.map(o=>({label:MIN[o].name,piece:o})).concat([{label:'돌조각',piece:'pebble'}])},
 {id:'issues',cols:w=>w<700?1:3,sx:4.4,sy:4.3,rot:'sway',items:()=>[
  {label:'덩어리 하나가 빠진 자리',sub:'이웃 덩어리의 옆면이 그대로 단면이 됨',cells:[0,1,2].flatMap(x=>[0,1,2].flatMap(y=>[[x,y,0,'rock',x===2&&y===1?'copper':null]].concat(x===1&&y===1?[]:[[x,y,1,x===0?'hardrock':'rock',x===2&&y===1?'copper':(x===1&&y===2?'tin':null)]])))},
  {label:'떨어져 나온 덩어리',sub:'무너질 때 덩어리 하나의 모양',cells:[[0,0,0,'rock'],[2,0,0,'rock','copper'],[0,2,0,'hardrock'],[2,2,0,'rock','quartz']]},
  {label:'판정 칸과 보이는 모양',sub:'하늘색 선이 채굴 판정(1m 칸)',wire:true,cells:[[0,0,0,'rock'],[1,0,0,'rock','copper'],[0,1,0,'rock'],[1,1,0,'hardrock']]}]},
 {id:'leak',cols:w=>w<700?1:3,sx:3.9,sy:3.1,rot:'sway',int:.3,bg:[.015,.015,.02],bloom:1.5,items:()=>[[0,'빛 없음 (먼 곳)'],[.45,'벽 8m 앞'],[1,'벽 바로 앞']].map(l=>({label:l[1],cells:[0,1,2].flatMap(x=>[0,1].map(y=>[x,y,0,x===2&&l[0]===1?'gate':'rock',null,0,l[0]]))}))}
];

function stats(){
 const tb=document.getElementById('stats');if(!tb)return;const rows=[];
 const one=(vk,rock,ore)=>{const grid=new Grid(),g=new Geo(),st={};grid.set(0,0,0,{rock,ore});buildCell(g,grid,0,0,0,vk,st);return st};
 const ch={},orn={};for(const vk of['A','B','C']){ch[vk]=one(vk,'rock',null).chunk;orn[vk]={};let s=0,mx=0;for(const o of ORE_ORDER){const n=one(vk,MIN[o].host,o).orn;orn[vk][o]=n;s+=n;mx=Math.max(mx,n)}orn[vk].avg=Math.round(s/13);orn[vk].max=mx}
 let h='<tr><th>항목</th><th>A 깎인 암벽</th><th>B 둥근 바위벽</th><th>C 층진 암벽</th></tr>';
 h+='<tr><td>바위 삼각형 수(드러난 면 하나)</td>'+['A','B','C'].map(v=>'<td>'+Math.round(ch[v]/6)+'</td>').join('')+'</tr>';
 h+='<tr><td>드러난 면 6,000개가 보일 때 바위 삼각형</td>'+['A','B','C'].map(v=>'<td>약 '+Math.round(ch[v])+'천</td>').join('')+'</tr>';
 h+='<tr><td>광물 형상 삼각형 수(한 면, 13종 평균 / 최대)</td><td colspan="3">'+orn.A.avg+' / '+orn.A.max+' (세 시안 공통. 주석·은·자수정이 많아 본 제작 때 줄일 여지 있음)</td></tr>';
 h+='<tr><td>바위 형상 만드는 방식</td><td>면 조각 1종 + 정점 셰이더가 월드 좌표로 굴곡을 줌</td><td>덩어리 변형 4~6종 × 24방향</td><td>면 조각 1종 + 정점 셰이더(굴곡 + 층 턱)</td></tr>';
 h+='<tr><td>보이는 모양과 판정의 어긋남(최대)</td><td>약 17cm</td><td>약 13cm</td><td>약 25cm</td></tr>';
 tb.innerHTML=h;
 const ot=document.getElementById('oretris');if(ot)ot.innerHTML='<tr><th>광물</th><th>형상</th><th>재질</th><th>shape 값(제안)</th><th>한 면 삼각형 수</th></tr>'+ORE_ORDER.map(o=>'<tr><td><i class="chip" style="background:rgb('+MIN[o].col.map(x=>Math.round(x*255)).join(',')+')"></i>'+MIN[o].name+'</td><td>'+MIN[o].form+'</td><td>'+MIN[o].cls+'</td><td><code>'+MIN[o].shape+'</code></td><td>'+orn.A[o]+'</td></tr>').join('');
}

function boot(){
 const fail=(st,e)=>{const d=document.createElement('div');d.className='glfail';d.textContent='이 브라우저에서는 WebGL2 장면을 띄울 수 없음 ('+e.message+')';st.appendChild(d)};
 let wall=null;
 const ws=document.querySelector('[data-scene="wall"]');
 if(ws&&(!shot||shot[0]==='wall')){try{wall=new Wall(ws);views.push(wall)}catch(e){fail(ws,e)}}
 for(const cfg of SHOWS){const st=document.querySelector('[data-scene="'+cfg.id+'"]');if(!st||(shot&&shot[0]!==cfg.id))continue;try{views.push(new Show(st,cfg))}catch(e){fail(st,e)}}
 const press=(sel,attr,val)=>document.querySelectorAll(sel).forEach(b=>b.setAttribute('aria-pressed',b.getAttribute(attr)===String(val)?'true':'false'));
 const setV=v=>{state.v=v;for(const x of views)x.dirtyV=true;press('[data-var]','data-var',v);document.body.dataset.v=v};
 const setL=l=>{state.light=l;press('[data-light]','data-light',l)};
 const setG=g=>{state.grid=g;press('[data-grid]','data-grid',g)},setA=a=>{state.aim=a;press('[data-aim]','data-aim',a?1:0)};
 document.querySelectorAll('[data-grid]').forEach(b=>b.addEventListener('click',()=>setG(+b.dataset.grid)));
 document.querySelectorAll('[data-aim]').forEach(b=>b.addEventListener('click',()=>setA(b.dataset.aim==='1')));
 document.querySelectorAll('[data-var]').forEach(b=>b.addEventListener('click',()=>setV(b.dataset.var)));
 document.querySelectorAll('[data-light]').forEach(b=>b.addEventListener('click',()=>setL(+b.dataset.light)));
 const spec=views.find(v=>v.id==='spec');
 document.querySelectorAll('[data-gray]').forEach(b=>b.addEventListener('click',()=>{if(spec)spec.gray=+b.dataset.gray;press('[data-gray]','data-gray',b.dataset.gray)}));
 document.querySelectorAll('[data-rot]').forEach(b=>b.addEventListener('click',()=>{if(spec){spec.rot=b.dataset.rot;spec.user=false}press('[data-rot]','data-rot',b.dataset.rot)}));
 const rs=document.getElementById('reset');if(rs)rs.addEventListener('click',()=>{if(wall)wall.reset()});
 setV('A');setL(0);setG(2);setA(true);press('[data-gray]','data-gray',0);press('[data-rot]','data-rot','spin');
 if(shot){document.body.classList.add('shot');const v=views[0];if(v){v.stage.classList.add('shot-on');v.vis=true}
  for(const o of shot.slice(1)){if(VAR[o])setV(o);if(o==='cavern')setL(1);if(/^g[0-3]$/.test(o))setG(+o[1]);if(o==='aim'&&wall)wall.ptr=[.5,.5];if(v&&v.gray!=null){if(o==='gray')v.gray=1;if(o==='shape')v.gray=2;if(['top','bottom','front'].includes(o))v.rot=o}
   if(wall){if(o==='left')wall.yaw=-1.5;if(o==='right')wall.yaw=1.5;if(o==='back')wall.yaw=3.14;if(o==='up')wall.pitch=1.2;if(o==='down')wall.pitch=-1.1;
    if(o==='hit'){wall.rebuildAll();for(const c of[[-1,1,-2],[-1,1,-2],[-1,1,-2],[1,1,-2],[1,1,-2],[0,1,-2],[2,0,-2],[-2,1,-2]])wall.strike(c);for(let i=0;i<200;i++)wall.step(1/60)}}}}
 else if(location.hash==='#all'){for(const v of views)v.vis=true}
 else{const io=new IntersectionObserver(es=>{for(const e of es){const v=views.find(x=>x.stage===e.target);if(v)v.vis=e.isIntersecting}},{rootMargin:'120px'});for(const v of views)io.observe(v.stage)}
 try{stats()}catch(e){console.error(e)}
 let last=performance.now();
 const loop=now=>{const dt=Math.min(.05,(now-last)/1000);last=now;for(const v of views)if(v.vis){try{v.frame(now/1000,dt)}catch(e){console.error(e);v.vis=false;fail(v.stage,e)}}requestAnimationFrame(loop)};
 requestAnimationFrame(loop);
}
if(document.readyState==='loading')document.addEventListener('DOMContentLoaded',boot);else boot();
})();
