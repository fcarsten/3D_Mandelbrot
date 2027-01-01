# Large dragonfly whose head is the cockpit: takes the shader of ../solar and replaces the shape of the craft
import os,subprocess,sys
h=os.path.dirname(os.path.abspath(__file__)); subprocess.check_call([sys.executable,h+'/../solar/gen.py'])
s=open(h+'/../solar/d.txt').read()
def r(a,b):
    global s
    assert s.count(a)==1,(a[:60],s.count(a)); s=s.replace(a,b)
r('#define SIZE SIZE_N','#define SIZE 1')
r('const float LR=SIZE==0?0.060:0.066;','const float LR=0.040;')
r('vec3(0.108,-0.080,-0.475)','vec3(0.060,-0.118,-0.402)') if s.count('vec3(0.108,-0.080,-0.475)') else None
import re
s,n=re.subn(r'const vec3 LP=[^\n]*;','const vec3 LP=vec3(0.062,-0.118,-0.405);',s); assert n==1
s,n=re.subn(r'q\.xz=rot\(SIZE==0\?-0\.30:-0\.32\)\*q\.xz','q.xz=rot(-0.16)*q.xz',s); assert n==1
r('R1=vec3(0.115,0.205,-0.03),R2=vec3(0.115,0.205,0.15)','R1=vec3(0.115,0.225,0.18),R2=vec3(0.120,0.215,0.35)')
r('(i==0?0.44:0.39),c;','(i==0?0.53:0.49),c;')
r('c=(SIZE==1?1.12:1.0)*','c=1.22*')
a=s.index('#if SIZE==1\nconst float ZM'); b=s.index('vec3 pw(vec3 c)')
s=s[:a]+'''
float rbox(vec2 q,vec2 b,float c){q=abs(q)-b+c;return length(max(q,0.0))+min(max(q.x,q.y),0.0)-c;}
// head: two compound eyes of glass that meet at the top, and the face with the headlights below them
const vec3 EC=vec3(0.108,0.030,-0.225),ER=vec3(0.168,0.190,0.185);
float eyeD(vec3 m){return ell(m-EC,ER);}
float face(vec3 m){return smin(ell(m-vec3(0,-0.100,-0.290),vec3(0.135,0.090,0.135)),ell(m-vec3(0,-0.055,-0.345),vec3(0.055,0.060,0.070)),0.03);}
float headD(vec3 m){return smin(smin(eyeD(m),ell(m-vec3(0,0,-0.165),vec3(0.205,0.200,0.165)),0.012),face(m),0.018);}
vec3 facet(vec3 m){ // position on the eye, flattened, and the angle from its middle
 vec3 q=normalize((m-EC)/ER),a=normalize(vec3(0.60,0.30,-0.74)),x=normalize(cross(a,vec3(0,1,0))),y=cross(x,a);float t=acos(clamp(dot(q,a),-1.0,1.0));vec2 v=vec2(dot(q,x),dot(q,y));return vec3(v/max(length(v),1e-4)*t,t);}
float openE(vec3 m){vec3 f=facet(m);return smax((f.z-1.30)*0.17,0.022-face(m),0.02);}
float hexEdge(vec2 p){const vec2 k=vec2(1.0,1.7320508);vec2 a=mod(p,k)-k*0.5,b=mod(p-k*0.5,k)-k*0.5,g=dot(a,a)<dot(b,b)?a:b;g=abs(g);return 0.5-max(g.x,dot(g,vec2(0.5,0.8660254)));}
float thorax(vec3 p){return smin(ell(p-vec3(0,0.005,0.20),vec3(0.205,0.225,0.245)),ell(p-vec3(0,0.060,0.29),vec3(0.165,0.180,0.245)),0.07);}
float hullD(vec3 p){return min(headD(vec3(abs(p.x),p.yz)),thorax(p));}
vec2 side(vec3 p){return vec2(p.z-0.185-0.30*p.y,p.y);} // plates of the thorax lean backwards
float door(vec3 p){return rbox(side(p)-vec2(0.0,-0.005),vec2(0.095,0.110),0.035);}
const float S0=0.47,S1=1.46;
float tailR(float s){return 0.049+0.062*exp(-s*9.0)+0.013*exp(-pow((s-0.77)/0.09,2.0))-0.018*smoothstep(0.88,1.0,s);}
void seat(inout vec2 r,vec3 p){add(r,box(p-vec3(0,0.035,0.062),vec3(0.055,0.090,0.012),0.012),SEAT);add(r,box(p-vec3(0,-0.085,-0.005),vec3(0.055,0.016,0.065),0.012),SEAT);}
void leg3(inout vec2 r,vec3 m,vec3 a,vec3 b,vec3 c,vec3 d){const float w=0.0205;add(r,length(m-a)-w*1.45,TRIM);add(r,cap(m,a,b,w*1.15,w*0.80),HULL);add(r,length(m-b)-w*1.05,TRIM);add(r,cap(m,b,c,w*0.70,w*0.48),FRAME);add(r,cap(m,c,d,w*0.55,w*0.40),DARK);add(r,ell(m-d,vec3(w*0.9,w*0.45,w*1.2)),DARK);}
vec2 map(vec3 p){vec2 r=vec2(1e3,0.0);vec3 m=vec3(abs(p.x),p.yz);
 ribs(r,m);headlight(r,m);
 // head
 float hd=headD(m);
 if(hd<0.05){float o=openE(m),e=eyeD(m),f=face(m);
  float sh=max(hd,-(hd+0.012));add(r,smax(smax(sh,-o,0.004),-recess(m),0.005)*0.8,hd<-0.005?INSIDE:HULL);
  add(r,max(abs(o)-0.0095,abs(hd)-0.0085)*0.75,TRIM);
  vec3 fa=facet(m);add(r,max(max(hexEdge(fa.xy*0.175/0.092+vec2(0.5,0.0))*0.092-0.0019,abs(hd+0.003)-0.005),o)*0.65,TRIM); // facets
  add(r,max(max(abs(p.x)-0.0095,abs(hd)-0.009),max(o,-0.03-p.y))*0.8,TRIM);
  add(r,max(hd+0.010,abs(p.y+0.118)-0.008)*0.8,FRAME);
  if(hd<0.0){vec3 a=m-vec3(0.083,0.006,-0.165);person(r,a);seat(r,a);add(r,box(p-vec3(0,-0.055,-0.318),vec3(0.13,0.028,0.022),0.012),FRAME);}
 }else add(r,hd*0.85,HULL);
 for(int i=0;i<3;i++){float k=float(i-1);vec3 c=vec3(0.026*k,0.168-0.012*abs(k),-0.345+0.012*abs(k));add(r,length(p-c)-0.0085,BEAM);} // the three small eyes
 add(r,cap(m,vec3(0.050,-0.010,-0.398),vec3(0.085,0.035,-0.500),0.0055,0.0022),DARK); // feelers
 add(r,cylz(p-vec3(0,-0.005,-0.02),0.125,0.05),DARK);add(r,torz(p-vec3(0,-0.005,-0.005),0.135,0.013),TRIM);
 // chest with the cargo
 float th=thorax(p);
 if(th<0.05){float dr=max(door(p),0.05-m.x);
#if LEGS==2
  dr=max(dr,0.05-p.x);
  float sh=max(th,-(th+0.013));add(r,smax(sh,-dr,0.004)*0.85,th<-0.005?INSIDE:HULL);add(r,max(abs(dr)-0.009,abs(th)-0.009)*0.8,TRIM);
  add(r,max(th+0.012,abs(p.y+0.118)-0.008)*0.9,FRAME);
  if(th<0.0){add(r,box(p-vec3(0.085,-0.055,0.135),vec3(0.050,0.052,0.042),0.005),CRATE);add(r,box(p-vec3(0.090,-0.068,0.235),vec3(0.046,0.040,0.045),0.005),CRATE);add(r,box(p-vec3(0.080,0.022,0.150),vec3(0.040,0.026,0.040),0.005),CRATE);add(r,box(p-vec3(-0.04,-0.04,0.19),vec3(0.05,0.07,0.09),0.005),CRATE);add(r,cap(p,vec3(0.085,0.0,0.235),vec3(0.085,0.018,0.235),0.032,0.028),CLOTH);}
#else
  add(r,th*0.9,HULL);
#endif
  add(r,max(th-0.004,max(abs(p.x)-0.0105,0.05-p.y))*0.9,TRIM);
 }else add(r,th*0.9,HULL);
#if LEGS==2
 {vec3 q=p-vec3(0.215,0.118,0.222);q.xy=rot(-0.42)*q.xy;add(r,box(q-vec3(0.105,0.0,0.0),vec3(0.105,0.006,0.092),0.006),HULL);add(r,box(q-vec3(0.105,-0.007,0.0),vec3(0.108,0.004,0.096),0.004),TRIM);add(r,cap(p,vec3(0.212,0.02,0.120),vec3(0.345,0.165,0.140),0.005,0.005),DARK);}
#endif
 add(r,length(m-R1)-0.030,TRIM);add(r,length(m-R2)-0.028,TRIM);
 add(r,ell(p-vec3(0,-0.150,0.115),vec3(0.135,0.085,0.145)),FRAME); // carries the legs
 // tail of ten parts, as in nature
 {vec3 q=p;float tz=max(p.z-S0,0.0);q.y-=0.045-0.02*tz;float s=clamp((p.z-S0)/(S1-S0),0.0,1.0),ra=tailR(s),l=length(q.xy);
  float d=max(l-ra,max(S0-0.03-p.z,p.z-S1));if(d<0.06){float at[9]={0.06,0.14,0.28,0.42,0.55,0.68,0.80,0.89,0.95};float k=1e3;for(int i=0;i<9;i++)k=min(k,abs(s-at[i]));k*=S1-S0;add(r,max(l-ra*(1.0+0.05*smoothstep(0.0,0.05,k)),max(S0-0.03-p.z,p.z-S1))*0.85,HULL);add(r,max(abs(l-ra-0.003)-0.006,k-0.0085)*0.8,TRIM);}else add(r,d*0.85,HULL);
  leaftail(r,q-vec3(0,0,S1),1.35);}
#if LEGS==2
 leg3(r,m,vec3(0.105,-0.190,0.030),vec3(0.325,-0.120,-0.120),vec3(0.375,-0.415,-0.330),vec3(0.380,-0.437,-0.425));
 leg3(r,m,vec3(0.125,-0.190,0.100),vec3(0.395,-0.085,0.120),vec3(0.520,-0.415,0.085),vec3(0.605,-0.437,0.060));
 leg3(r,m,vec3(0.120,-0.190,0.175),vec3(0.360,-0.060,0.500),vec3(0.460,-0.415,0.700),vec3(0.500,-0.437,0.795));
#else
 leg3(r,m,vec3(0.095,-0.195,0.030),vec3(0.130,-0.285,0.300),vec3(0.080,-0.325,0.030),vec3(0.080,-0.352,-0.055));
 leg3(r,m,vec3(0.120,-0.190,0.100),vec3(0.165,-0.262,0.400),vec3(0.120,-0.318,0.090),vec3(0.120,-0.345,-0.005));
 leg3(r,m,vec3(0.125,-0.185,0.175),vec3(0.185,-0.220,0.545),vec3(0.160,-0.300,0.160),vec3(0.160,-0.330,0.060));
#endif
 return r;}
vec2 mapT(vec3 p){vec3 m=vec3(abs(p.x),p.yz);vec2 r=vec2(1e3,0);
 for(int i=0;i<2;i++){vec3 q=wing(m,i);add(r,max(shape(q.xz,i),abs(q.y)-0.0025)*0.65,1.0);}
 vec3 q=lamp(m);add(r,max(abs(ell(q,vec3(LR*0.94,LR*1.10,LR*0.55)))-0.0015,q.z)*0.85,2.0);
 float hd=headD(m);if(hd<0.04)add(r,max(abs(hd+0.004)-0.002,openE(m))*0.75,3.0);else add(r,hd*0.8,3.0);
 return r;}
'''+s[b:]
# plates of the chest and a stripe instead of the old door
a=s.index('#if SIZE==1\n  float door='); b=s.index('#endif',a)
s=s[:a]+'''#if SIZE==1
  if(p.z>0.0&&p.z<0.47&&abs(p.x)>0.05&&thorax(p)<0.006&&p.y>-0.185){vec2 q=side(p);float l=LEGS==2&&p.x>0.0?1.0:abs(door(p));l=min(l,min(abs(q.x+0.135),abs(q.x-0.135)));c*=mix(0.25,1.0,smoothstep(0.0014,0.0034,l));
   c=mix(vec3(0.16,0.40,0.34),c,smoothstep(0.0,0.003,abs(q.x-0.158)-0.009));}
  if(p.z<-0.27&&p.y<-0.02){float l=min(abs(p.y+0.062),abs(p.y+0.172));c*=mix(0.35,1.0,smoothstep(0.0012,0.003,l));}
'''+s[b:]
# tinted glass of the eyes, and the dark cell near the tip of each wing
r('}else{k=0.05+0.55*fr;','}else if(q.y>2.5){vec3 t=mix(vec3(0.10,0.42,0.36),vec3(0.42,0.46,0.12),clamp(0.5+p.y*3.0,0.0,1.0))+0.10*pal(2.5*fr+p.y*2.0);k=0.12+0.50*fr;c=mix(t*(light*0.20+sky*0.35),bg(transpose(R)*reflect(dd,n),2.0)*1.1,0.35+0.5*fr);if(view==3)c*=0.35;float sp=pow(max(dot(n,normalize(sun-dd)),0.0),500.0);c+=light*sp*1.5;}else{k=0.05+0.55*fr;')
r('k=mix(0.80,0.55,cell);','k=mix(0.80,0.55,cell);float tip=i0==0?0.90:0.83;if(abs(w.x-tip)<0.045&&shape(w.xz,i0)>-0.030&&w.z<0.0){c=vec3(0.05,0.16,0.13)*li;k=0.95;}') if s.count('k=mix(0.80,0.55,cell);')==1 else None
a=s.index(' vec3 eye=view==1?'); b=s.index(' vec3 f=normalize(at-eye)')
s=s[:a]+''' vec3 eye=vec3(1.95,0.85,-2.15),at=vec3(0.02,0.0,0.25);
 if(view==1){eye=vec3(0.0,1.45,4.10);at=vec3(0,0.05,0.30);}
 if(view==2){eye=vec3(3.40,0.30,0.45);at=vec3(0,0.0,0.45);}
 if(view==3){eye=vec3(1.45,0.42,-2.60);at=vec3(0.05,0.0,0.25);}
 if(view==4){eye=vec3(1.00,0.42,-1.50);at=vec3(0.02,-0.02,-0.10);}
 if(view==6){eye=vec3(0.083,0.128,-0.232);at=vec3(0.075,0.075,-0.60);}
 if(view==7){eye=vec3(0.0,0.28,-2.75);at=vec3(0,-0.07,0.0);}
 if(view==5){eye=vec3(2.55,0.50,-0.85);at=vec3(0,-0.06,0.35);}
'''+s[b:]
r('view==1||view==2?0.0:-0.10','view==0||view==3?-0.10:0.0')
r('STYLE==2?(p.z<-0.1?vec3(0.75,0.45,0.08):p.z>0.14?vec3(0.50,0.14,0.10):p.x>0.0?vec3(0.14,0.25,0.45):vec3(0.55,0.50,0.38))','STYLE==2?(p.z>0.0?vec3(0.50,0.14,0.10):p.x>0.0?vec3(0.75,0.45,0.08):vec3(0.14,0.25,0.45))')
# from the seat of the pilot, the rays start right at the eye
r('float t=0.9,mt','float t=view==6?0.02:0.9,mt'); r('float u=0.9,a=1.0;','float u=view==6?0.02:0.9,a=1.0;')
r('view==1?1.72:1.66','view==6?0.95:1.66') if s.count('view==1?1.72:1.66')==1 else r('normalize(f*(CONCEPT==1?(view==1?1.66:1.46):1.72)','normalize(f*(view==6?0.85:1.72)')
r('behind=pw(textureLod(back,buv,view==1?1.6:3.0).rgb)','behind=pw(textureLod(back,buv,view==6?0.5:view==1?1.6:3.0).rgb)')
open(h+'/d.txt','w').write(s)
