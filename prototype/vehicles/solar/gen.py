# Design D3 in detail: takes the shader of ../styles and replaces the shape of the craft
import os,subprocess,sys
h=os.path.dirname(os.path.abspath(__file__)); subprocess.check_call([sys.executable,h+'/../styles/gen.py'])
s=open(h+'/../styles/d.txt').read()
def r(a,b):
    global s
    assert s.count(a)==1,(a[:60],s.count(a)); s=s.replace(a,b)
r('CONCEPT_N','0'); r('STYLE_N','2')
r('#define SIZE SIZE_N','#define SIZE SIZE_N\n#define LEGS LEGS_N // 0 skids, 1 legs folded in flight, 2 legs out for landing')
r('INSIDE=20.0;','INSIDE=20.0,BEAM=21.0,DISH=22.0,SEAT=23.0;')
r('R1=vec3(0.15,0.12,-0.02),R2=vec3(0.14,0.11,0.13)','R1=vec3(0.115,0.205,-0.03),R2=vec3(0.115,0.205,0.15)')
r('(i==0?0.36:0.32),c;','(i==0?0.44:0.39),c;')
r('c=(i==0?0.095:0.125)*(','c=(SIZE==1?1.12:1.0)*(i==0?0.095:0.125)*(')
a=s.index('vec2 map(vec3 p){'); b=s.index('vec3 pw(vec3 c)')
s=s[:a]+'''
// headlights: the lamp looks along -z of its own frame, slightly outwards and down
const float LR=SIZE==0?0.060:0.066;
const vec3 LP=SIZE==0?vec3(0.076,0.002,-0.362):vec3(0.122,-0.078,-0.475);
vec3 lamp(vec3 m){vec3 q=m-LP;q.xz=rot(SIZE==0?-0.30:-0.32)*q.xz;q.yz=rot(0.08)*q.yz;return q;}
float oval(vec2 q,float k){return length(q/vec2(0.94,1.10))-LR*k;}
float recess(vec3 m){vec3 q=lamp(m);return min(ell(q,vec3(LR*0.92,LR*1.07,LR*0.97)),max(oval(q.xy,1.0),abs(q.z+0.06)-0.061));}
void headlight(inout vec2 r,vec3 m){vec3 q=lamp(m);if(length(q)>0.35){add(r,length(q)-0.2,HULL);return;}
 float shell=max(ell(q-vec3(0,0,0.0),vec3(LR*1.06,LR*1.22,LR*2.5)),-q.z);float bowl=ell(q,vec3(LR*0.90,LR*1.05,LR*0.95));
 add(r,max(shell,-bowl)*0.85,bowl<0.003&&q.z>0.001?DISH:HULL);
 add(r,(length(vec2(oval(q.xy,1.05),q.z+0.001))-0.0075)*0.85,TRIM);
 add(r,max(length(q-vec3(0,0,LR*0.45))-LR*0.30,-1.0),BEAM);
 add(r,(length(vec2(oval(q.xy,0.80),q.z-LR*0.16))-0.0042)*0.85,BEAM);
 add(r,cylz(q-vec3(0,0,LR*0.75),LR*0.16,LR*0.25),DARK);}
void leg(inout vec2 r,vec3 m,vec3 hip,vec3 knee,vec3 foot,float w){
 add(r,length(m-hip)-w*1.35,TRIM);add(r,cap(m,hip,knee,w*1.05,w*0.72),HULL);add(r,length(m-knee)-w*0.98,TRIM);
 vec3 an=mix(knee,foot,0.86);add(r,cap(m,knee,an,w*0.62,w*0.40),FRAME);
#if LEGS==2
 add(r,cap(m,an,foot,w*0.45,w*0.40),DARK);add(r,ell(m-foot,vec3(w*1.25,w*0.45,w*1.7)),DARK);
#else
 add(r,cap(m,an,foot,w*0.50,w*0.35),DARK);
#endif
}
void legs(inout vec2 r,vec3 m){
#if SIZE==0
 const float w=0.0125;
#if LEGS==2
 leg(r,m,vec3(0.080,-0.070,-0.200),vec3(0.185,-0.040,-0.285),vec3(0.240,-0.235,-0.350),w);leg(r,m,vec3(0.088,-0.072,-0.110),vec3(0.215,-0.035,-0.105),vec3(0.285,-0.235,-0.100),w);leg(r,m,vec3(0.080,-0.070,-0.020),vec3(0.190,-0.040,0.075),vec3(0.250,-0.235,0.160),w);
#else
 leg(r,m,vec3(0.080,-0.070,-0.200),vec3(0.108,-0.128,-0.105),vec3(0.045,-0.158,0.020),w);leg(r,m,vec3(0.088,-0.072,-0.110),vec3(0.118,-0.125,-0.010),vec3(0.060,-0.150,0.125),w);leg(r,m,vec3(0.080,-0.070,-0.020),vec3(0.105,-0.110,0.085),vec3(0.055,-0.130,0.235),w);
#endif
#else
 const float w=0.020;
#if LEGS==2
 leg(r,m,vec3(0.135,-0.135,-0.290),vec3(0.285,-0.080,-0.400),vec3(0.345,-0.335,-0.490),w);leg(r,m,vec3(0.148,-0.130,-0.150),vec3(0.325,-0.070,-0.185),vec3(0.410,-0.335,-0.205),w);leg(r,m,vec3(0.135,-0.120,0.200),vec3(0.290,-0.075,0.320),vec3(0.355,-0.335,0.430),w);
#else
 leg(r,m,vec3(0.135,-0.135,-0.290),vec3(0.160,-0.215,-0.150),vec3(0.060,-0.255,0.050),w);leg(r,m,vec3(0.148,-0.130,-0.150),vec3(0.172,-0.208,-0.005),vec3(0.085,-0.245,0.205),w);leg(r,m,vec3(0.135,-0.120,0.200),vec3(0.155,-0.175,0.340),vec3(0.075,-0.175,0.560),w);
#endif
#endif
}
void leaftail(inout vec2 r,vec3 e,float k){e/=k;vec2 t=vec2(1e3,0.0);vec3 q=e-vec3(0,0,0.085);
 add(t,max(length(vec2(abs(q.x)+0.060,q.z))-0.135,abs(q.y-0.5*q.x*q.x)-0.004)*0.8,CRYS);add(t,cap(q,vec3(0,0,-0.12),vec3(0,0,0.115),0.007,0.004),TRIM);
 add(t,(length(vec2(length(vec2(abs(q.x)+0.060,q.z))-0.135,q.y-0.5*q.x*q.x))-0.0055)*0.8,TRIM);
 q=e-vec3(0,0.055,0.065);float f=length(vec2(abs(q.y)+0.055,q.z-0.3*q.y))-0.115;add(t,max(f,abs(q.x)-0.004)*0.8,CRYS);add(t,(length(vec2(f,q.x))-0.0055)*0.8,TRIM);
 add(r,t.x*k,t.y);}
#if SIZE==1
const float ZM=-0.12;
float hullD(vec3 p){vec3 q=p-vec3(0,0.03,0);if(p.z<ZM){float u=(ZM-p.z)/0.43;q.y+=0.085*u*u;q.z-=ZM;return ell(q,vec3(0.195,0.225,0.43))*0.9;}
 float k=smoothstep(0.14,0.70,p.z),c=mix(1.0,0.15,k);q.y-=0.10*k;vec2 b=vec2(0.195,0.225)*c;return max((length(q.xy/b)-1.0)*b.x,p.z-0.72)*0.85;}
float rbox(vec2 q,vec2 b,float c){q=abs(q)-b+c;return length(max(q,0.0))+min(max(q.x,q.y),0.0)-c;}
float openF(vec3 p){float d=smax(-0.015-p.y-0.10*(p.z+0.15),p.z+0.135-0.25*(p.y-0.1),0.05);return d;} // cockpit glass
float openW(vec3 p){vec2 q=vec2(p.z,p.y);float d=rbox(q-vec2(0.015,0.075),vec2(0.098,0.080),0.045);d=min(d,rbox(q-vec2(0.222,0.085),vec2(0.080,0.070),0.042));return max(d,0.06-abs(p.x));}
void seat(inout vec2 r,vec3 p){add(r,box(p-vec3(0,0.035,0.062),vec3(0.055,0.090,0.012),0.012),SEAT);add(r,box(p-vec3(0,-0.085,-0.005),vec3(0.055,0.016,0.065),0.012),SEAT);}
#endif
vec2 map(vec3 p){vec2 r=vec2(1e3,0.0);vec3 m=vec3(abs(p.x),p.yz);
 ribs(r,m);headlight(r,m);
 // tail boom
#if SIZE==0
 float z0=0.06,z1=0.78,a0=0.050,a1=0.022;float tz=max(p.z-z0,0.0);vec3 q=p;q.y+=0.22*tz*tz;
#else
 float z0=0.56,z1=1.10,a0=0.046,a1=0.026;float tz=max(p.z-z0,0.0);vec3 q=p;q.y-=0.124+0.06*tz;
#endif
 float u=clamp((p.z-z0)/(z1-z0),0.0,1.0),rad=mix(a0,a1,pow(u,0.75)),n=(z1-z0)/6.0,zz=mod(p.z-z0,n)-n*0.5;
 add(r,max(length(q.xy)-rad*(1.0+0.08*cos(zz/n*PI)),max(z0-p.z,p.z-z1))*0.85,HULL);
 add(r,max(abs(length(q.xy)-rad-0.003)-0.005,max(n*0.5-abs(zz)-0.009,max(z0-p.z,p.z-z1)))*0.8,TRIM);
 leaftail(r,q-vec3(0,0,z1),SIZE==0?1.0:1.25);
#if SIZE==0
 float b=smin(ell(p-vec3(0,0,-0.10),vec3(0.118,0.118,0.22)),ell(p-vec3(0,0.005,-0.29),vec3(0.088,0.070,0.085)),0.05);add(r,smax(b,-recess(m),0.006)*0.9,HULL);
 add(r,max(b-0.006,min(abs(p.z+0.02),abs(p.z+0.19))-0.011),TRIM);add(r,max(b-0.007,max(abs(p.x)-0.010,max(-p.y,max(-0.19-p.z,p.z+0.02)))),TRIM);
 add(r,length(m-R1)-0.019,TRIM);add(r,length(m-R2)-0.017,TRIM);
#if LEGS==0
 add(r,cap(m,vec3(0.06,-0.08,-0.20),vec3(0.13,-0.19,-0.22),0.010,0.008),FRAME);add(r,cap(m,vec3(0.06,-0.09,0.0),vec3(0.13,-0.19,0.02),0.010,0.008),FRAME);add(r,cap(m,vec3(0.13,-0.19,-0.30),vec3(0.13,-0.19,0.10),0.011,0.011),FRAME);
#else
 legs(r,m);
#endif
#else
 float b=hullD(p);
 if(b<0.06){float of=openF(p),ow=openW(p),o=min(of,ow);
  float sh=max(b,-(b+0.014));add(r,smax(smax(sh,-o,0.004),-recess(m),0.006)*0.9,b<-0.006?INSIDE:HULL);
  add(r,max(abs(o)-0.010,abs(b)-0.008)*0.85,TRIM);
  add(r,max(max(abs(p.x)-0.008,abs(b)-0.007),of)*0.9,TRIM); // spine of the cockpit glass
  add(r,max(b-0.004,max(abs(p.x)-0.010,max(0.1-p.y,p.z-0.60)))*0.9,TRIM);
  // floor, people and luggage
  add(r,max(b+0.012,abs(p.y+0.130)-0.008)*0.9,FRAME);
  if(b<0.0){vec3 a=p-vec3(0,0.015,-0.235);person(r,a);seat(r,a);add(r,box(p-vec3(0,-0.035,-0.405),vec3(0.085,0.035,0.022),0.012),FRAME);
   a=m-vec3(0.082,0.015,0.035);person(r,vec3(a.x,a.yz));seat(r,a);
   a=p-vec3(-0.070,0.015,0.225);person(r,a);a=m-vec3(0.070,0.015,0.225);seat(r,a);
   add(r,min(box(p-vec3(0.066,-0.030,0.205),vec3(0.040,0.032,0.040),0.005),box(p-vec3(0.066,0.030,0.210),vec3(0.032,0.024,0.034),0.005)),CRATE);}
 }else add(r,b*0.9,HULL);
 add(r,length(m-R1)-0.024,TRIM);add(r,length(m-R2)-0.022,TRIM);
#if LEGS==0
 add(r,cap(m,vec3(0.10,-0.13,-0.24),vec3(0.18,-0.285,-0.26),0.012,0.010),FRAME);add(r,cap(m,vec3(0.10,-0.13,0.14),vec3(0.18,-0.285,0.16),0.012,0.010),FRAME);add(r,cap(m,vec3(0.18,-0.285,-0.42),vec3(0.18,-0.285,0.30),0.014,0.014),FRAME);add(r,cap(m,vec3(0.18,-0.285,-0.42),vec3(0.18,-0.255,-0.47),0.014,0.011),FRAME);
#else
 legs(r,m);
#endif
 add(r,cap(m,vec3(0.155,-0.175,-0.06),vec3(0.155,-0.175,0.09),0.012,0.012),FRAME); // step to the door
#endif
 return r;}
vec2 mapT(vec3 p){vec3 m=vec3(abs(p.x),p.yz);vec2 r=vec2(1e3,0);
 for(int i=0;i<2;i++){vec3 q=wing(m,i);add(r,max(shape(q.xz,i),abs(q.y)-0.0025)*0.65,1.0);}
 vec3 q=lamp(m);add(r,max(abs(ell(q,vec3(LR*0.94,LR*1.10,LR*0.55)))-0.0015,q.z)*0.85,2.0);
#if SIZE==1
 float b=hullD(p);add(r,max(abs(b+0.006)-0.002,min(openF(p),openW(p)))*0.85,2.0);
#endif
 return r;}
'''+s[b:]
r('}else if(mt==DARK){','''}else if(mt==BEAM){c=vec3(0.9);em=vec3(1.0,0.90,0.68)*(view==3?4.0:1.7);
 }else if(mt==DISH){c=vec3(0.92,0.92,0.90);me=1.0;ro=0.16;em=vec3(1.0,0.88,0.62)*(view==3?0.9:0.22);
 }else if(mt==SEAT){c=vec3(0.16,0.34,0.30);ro=0.9;
 }else if(mt==DARK){''')
r('STYLE==2?0.28:STYLE==3','STYLE==2?0.05:STYLE==3')
r("  float sh=1.0,tt=0.02;","#if SIZE==1\n  if(view==3&&hullD(p)<-0.005)em+=c*vec3(1.0,0.72,0.42)*0.42;\n#endif\n  float sh=1.0,tt=0.02;")
r('c+=light*sp*6.0;k=max(k,min(sp,1.0));','c+=light*sp*1.5;k=max(k,min(sp*0.5,1.0));')
# colours of clothes by seat, cabin light, door
r('STYLE==2?vec3(0.75,0.45,0.08)','STYLE==2?(p.z<-0.1?vec3(0.75,0.45,0.08):p.z>0.14?vec3(0.50,0.14,0.10):p.x>0.0?vec3(0.14,0.25,0.45):vec3(0.55,0.50,0.38))')
r('em=c*(STYLE==4?0.28:0.10)*vec3(1.0,0.75,0.45);','em=c*(view==3?0.55:0.16)*vec3(1.0,0.80,0.52);')
r('  c=vec3(0.80,0.80,0.74);ro=0.3;','''  c=vec3(0.80,0.80,0.74);ro=0.3;
#if SIZE==1
  float door=abs(rbox(vec2(p.z,p.y)-vec2(0.015,0.025),vec2(0.122,0.155),0.05));c*=mix(0.25,1.0,smoothstep(0.0015,0.0035,door));
  c=mix(vec3(0.16,0.40,0.34),c,smoothstep(-0.002,0.002,abs(p.y+0.075-0.18*max(p.z-0.1,0.0))-0.010*step(p.z,0.6)));
#endif''')
a=s.index(' vec3 eye=view==0?'); b=s.index(' vec3 f=normalize(at-eye)')
s=s[:a]+''' vec3 eye=view==1?vec3(0.0,1.05,2.75):view==2?vec3(2.55,0.28,0.12):view==3?vec3(1.30,0.34,-1.95):vec3(1.40,0.62,-1.72);
 vec3 at=view==1?vec3(0,0.05,0):view==2?vec3(0,0.0,0.16):vec3(0,-0.01,0.05);
#if SIZE==1
 eye=view==1?vec3(0.0,1.28,3.35):view==2?vec3(2.95,0.34,0.20):view==3?vec3(1.62,0.44,-2.30):vec3(1.72,0.78,-2.02);at=view==1?vec3(0,0.06,0.1):view==2?vec3(0,0.0,0.28):vec3(0,0.0,0.14);
#endif
'''+s[b:]
r('float bank=view==1?0.0:-0.10','float bank=view==1||view==2?0.0:-0.10')
s=s.replace('t<4.2;','t<6.0;'); r('else t=4.2;','else t=6.0;')
r(' vec2 buv=',''' if(view==3){light=vec3(0.45,0.58,0.90)*0.55;sky=vec3(0.10,0.14,0.24);low=vec3(0.04,0.05,0.07);}
 vec2 buv=''')
r(' float u=0.9,a=1.0;vec3 over',''' // beams of the headlights
 vec3 glow=vec3(0);{float dt=min(t,5.0)/90.0,j=hash(UV*917.0);for(int i=0;i<90;i++){vec3 p=o+dd*dt*(float(i)+j);for(int k=0;k<2;k++){vec3 m=vec3(k==0?p.x:-p.x,p.yz);vec3 q=lamp(m);if(q.z>0.0)continue;float z=-q.z,w=LR*0.9+z*0.15,e=length(q.xy)/w;glow+=exp(-e*e*2.2)*dt/(1.0+z*2.2)/(1.0+z*z*0.8);}}}
 glow*=vec3(1.0,0.88,0.64)*(view==3?1.15:0.05);
 float u=0.9,a=1.0;vec3 over''')
r('COLOR=vec4(pow(clamp(col,0.0,1.0)','col=1.0-(1.0-clamp(col,0.0,1.0))*exp(-glow);COLOR=vec4(pow(clamp(col,0.0,1.0)')
open(h+'/d.txt','w').write(s)
