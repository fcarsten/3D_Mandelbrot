import os
h=os.path.dirname(os.path.abspath(__file__)); old=open(h+'/../first/d.txt').read()
lib=old[old.index('float smin('):old.index('vec2 map(vec3 p){')]
nor=old[old.index('vec3 nor(vec3 p)'):old.index('vec3 norT(')]
open(h+'/d.txt','w').write('''shader_type canvas_item;
#define CONCEPT CONCEPT_N
#define SIZE SIZE_N
#define STYLE STYLE_N
// concept: 0 dragonfly, 1 crystal swarm; size: 0 small, 1 with a pilot; style: 0 steampunk, 1 shinto, 2 solarpunk, 3 old european, 4 iyashikei
uniform int view; // 0 from the front, 1 as while flying
uniform bool only_light = false;
uniform sampler2D back : filter_linear_mipmap, repeat_enable;
const float HULL=1.0,TRIM=2.0,FRAME=3.0,ROOF=4.0,LENS=5.0,LAMP=6.0,REDL=7.0,GREEN=8.0,PAPERW=9.0,SKIN=10.0,CLOTH=11.0,DARK=12.0,ROPE=13.0,CRYS=14.0,WINDOW=16.0,CRATE=17.0,HAT=18.0,CORE=19.0,INSIDE=20.0;
'''+lib+'''
float hash(vec2 p){return fract(sin(dot(p,vec2(12.9898,78.233)))*43758.5453);}
float torx(vec3 p,float R,float r){return length(vec2(length(p.yz)-R,p.x))-r;}
float torz(vec3 p,float R,float r){return length(vec2(length(p.xy)-R,p.z))-r;}
float cylx(vec3 p,float r,float h){vec2 d=vec2(length(p.yz)-r,abs(p.x)-h);return min(max(d.x,d.y),0.0)+length(max(d,0.0));}
float cylz(vec3 p,float r,float h){vec2 d=vec2(length(p.xy)-r,abs(p.z)-h);return min(max(d.x,d.y),0.0)+length(max(d,0.0));}
void win(inout vec2 r,vec3 q,float R){add(r,torx(q,R,0.008),TRIM);add(r,cylx(q,R,0.004),WINDOW);}
void person(inout vec2 r,vec3 p){if(length(p)>0.3)return;vec3 m=vec3(abs(p.x),p.yz);
 add(r,cap(p,vec3(0,0.045,0),vec3(0,-0.05,0.01),0.040,0.048),CLOTH);add(r,length(p-vec3(0,0.118,-0.004))-0.038,SKIN);
#if STYLE==0
 add(r,ell(p-vec3(0,0.135,0.002),vec3(0.042,0.028,0.044)),HAT);add(r,torz(m-vec3(0.015,0.122,-0.040),0.011,0.004),TRIM);
#elif STYLE==1
 add(r,max(length(vec2(length(p.xz),0.0))-0.095*clamp((0.185-p.y)/0.05,0.0,1.0),abs(p.y-0.160)-0.025)*0.5,HAT);
#elif STYLE==3
 add(r,ell(p-vec3(0,0.142,0),vec3(0.040,0.022,0.042)),HAT);add(r,ell(p-vec3(0,0.133,-0.03),vec3(0.032,0.006,0.03)),HAT);add(r,tor(p-vec3(0,0.072,0),0.032,vec2(0.016,0.013)),REDL);
#else
 add(r,max(ell(p-vec3(0,0.126,0.006),vec3(0.044,0.042,0.045)),-(p.z+0.022)),HAT);
#endif
 add(r,cap(m,vec3(0.042,0.035,0.0),vec3(0.05,-0.01,-0.05),0.015,0.013),CLOTH);add(r,cap(m,vec3(0.05,-0.01,-0.05),vec3(0.025,0.0,-0.10),0.013,0.011),CLOTH);add(r,length(m-vec3(0.025,0.0,-0.105))-0.014,SKIN);
 add(r,cap(m,vec3(0.022,-0.06,0.0),vec3(0.03,-0.065,-0.09),0.024,0.02),HAT);}
float leafy(vec3 p,vec3 c,float R){vec3 q=p-c;float d=length(q)-R;return d>0.06?d-0.02:(d+0.016*sin(q.x*75.0)*sin(q.y*71.0+1.0)*sin(q.z*67.0))*0.55;}
float shrine(vec3 q,vec2 b,float h){float u=max(abs(q.x)/b.x,abs(q.z)/b.y),v=min(abs(q.x)/b.x,abs(q.z)/b.y);float y=h*pow(max(1.0-u,0.0),1.5)+0.20*h*pow(u,3.0)*(0.25+0.9*v*v*v);return max(abs(q.y-y)-0.013,(u-1.0)*min(b.x,b.y))*0.5;}
float gable(vec3 q,vec2 b,float h){float y=h*(1.0-abs(q.x)/b.x);return max(max(abs(q.y-y)-0.013,abs(q.z)-b.y),abs(q.x)-b.x)*0.62;}
void lantern(inout vec2 r,vec3 q,float s){
#if STYLE==1
 add(r,ell(q,vec3(0.72,0.95,0.72)*s)+0.0016*sin(q.y*6.0/s*4.0),LAMP);add(r,cyl(vec3(q.x,abs(q.y)-0.92*s,q.z),0.36*s,0.07*s),DARK);
#else
 add(r,box(q,vec3(0.48,0.62,0.48)*s,0.05*s),LAMP);vec3 a=vec3(abs(q.x),q.y,abs(q.z));add(r,box(a-vec3(0.5,0.0,0.5)*s,vec3(0.07,0.68,0.07)*s,0.01*s),FRAME);
 add(r,max(max(abs(q.x),abs(q.z))-0.72*s*clamp((1.25*s-q.y)/(0.6*s),0.0,1.0),abs(q.y-0.92*s)-0.30*s)*0.6,ROOF);add(r,box(q+vec3(0,0.68*s,0),vec3(0.58,0.07,0.58)*s,0.02*s),FRAME);
#endif
}
void gear(inout vec2 r,vec3 q,float R){float a=atan(q.z,q.y);float d=cylx(q,R+0.10*R*smoothstep(-0.3,0.3,sin(a*12.0)),0.010)*0.7;d=max(d,-(cylx(q,R*0.62,0.05)));add(r,d,TRIM);add(r,cylx(q,R*0.25,0.016),TRIM);vec3 k=q;k.yz=rot(0.3)*k.yz;add(r,min(box(k,vec3(0.006,R*0.7,0.008),0.002),box(k,vec3(0.006,0.008,R*0.7),0.002)),TRIM);}
void rope(inout vec2 r,vec3 q,float R,float t){float a=atan(q.y,q.x);vec2 k=vec2(length(q.xy)-R,q.z);add(r,(length(k)-t*(1.0+0.16*sin(a*34.0+6.0*atan(k.y,k.x))))*0.8,ROPE);}
void shide(inout vec2 r,vec3 q,float s){ // folded paper streamers
 for(int i=0;i<4;i++){float f=float(i);add(r,box(q-vec3(0.0,-0.5*s*(f+0.5),(mod(f,2.0)-0.5)*0.38*s),vec3(0.003,0.27*s,0.26*s),0.001),PAPERW);}}
void cat(inout vec2 r,vec3 q){if(length(q)>0.2){add(r,length(q)-0.1,DARK);return;}vec3 m=vec3(abs(q.x),q.yz);add(r,ell(q,vec3(0.030,0.034,0.046)),CRATE);add(r,length(q-vec3(0,0.040,-0.032))-0.026,CRATE);add(r,cap(m,vec3(0.014,0.056,-0.030),vec3(0.019,0.074,-0.028),0.008,0.001),CRATE);add(r,cap(q,vec3(0,-0.01,0.04),vec3(0.045,-0.018,0.055),0.008,0.006),CRATE);}
// ---- wings of the dragonfly: x along the wing, y up, z across
#if SIZE==0
const vec3 R1=vec3(0.06,0.09,-0.16),R2=vec3(0.06,0.085,-0.02);
#else
const vec3 R1=vec3(0.15,0.12,-0.02),R2=vec3(0.14,0.11,0.13);
#endif
vec3 wing(vec3 m,int i){vec3 q=m-(i==0?R1:R2);q.xz=rot(i==0?0.20:-0.26)*q.xz;q.xy=rot(i==0?-0.24:-0.06)*q.xy;q.y+=0.10*q.x*q.x;return q;}
float shape(vec2 q,int i){float l=SIZE==0?(i==0?0.38:0.34):(i==0?0.36:0.32),c;
#if STYLE==0
 c=(i==0?0.085:0.115)*(0.5+0.75*smoothstep(0.0,0.55,q.x));q.y-=0.03*sin(q.x*34.0)*smoothstep(0.0,0.1,q.y);
#elif STYLE==1
 c=(i==0?0.075:0.09)*(0.45+0.8*smoothstep(0.1,0.7,q.x));
#elif STYLE==2
 c=(i==0?0.095:0.125)*(0.55+0.6*smoothstep(0.0,0.5,q.x));
#elif STYLE==3
 c=(i==0?0.10:0.125)*(0.7+0.4*smoothstep(0.0,0.4,q.x));
#else
 l*=0.88;c=(i==0?0.115:0.135)*(0.5+0.7*smoothstep(0.0,0.5,q.x));
#endif
 q.y-=i==0?-0.02:0.05*smoothstep(0.0,0.4,q.x);q.x-=l;vec2 r=vec2(l,c);float a=length(q/r),b=length(q/(r*r));return b<1e-4?-c:a*(a-1.0)/b;}
void ribs(inout vec2 r,vec3 m){for(int i=0;i<2;i++){vec3 q=wing(m,i);if(q.x<-0.1)continue;float s=shape(q.xz,i);if(abs(q.y)>0.15&&r.x<0.1)continue;
 float e=length(vec2(s,q.y))-(SIZE==0?0.0075:0.0065);float mt=STYLE==0||STYLE==4?TRIM:FRAME;
 add(r,e*0.7,mt);
#if STYLE==0
 float n=0.095;float x=q.x-0.6*max(q.z,-0.1);x=abs(mod(x,n)-n*0.5);add(r,max(length(vec2(x,q.y))-0.005,s)*0.7,TRIM);
#elif STYLE==1
 float n=0.075;float x=abs(mod(q.x,n)-n*0.5);add(r,max(length(vec2(x,q.y))-0.0035,s)*0.7,FRAME);add(r,max(length(vec2(q.z-0.1*q.x*float(i),q.y))-0.005,s)*0.7,FRAME);
#elif STYLE==2
 add(r,max(length(vec2(q.z+0.01-0.08*q.x*float(i),q.y))-0.006,s)*0.7,FRAME);float x=q.x-0.8*abs(q.z+0.01-0.08*q.x*float(i));x=abs(mod(x,0.11)-0.055);add(r,max(length(vec2(x,q.y))-0.0035,s)*0.7,FRAME);
#elif STYLE==3
 add(r,max(length(vec2(q.z-0.06*q.x*float(i),q.y))-0.0065,s)*0.7,FRAME);float x=abs(mod(q.x,0.16)-0.08);add(r,max(length(vec2(x,q.y))-0.0045,s)*0.7,FRAME);
#endif
 }}
// ---- crystals
void shard(inout vec2 r,vec3 q,float L,float id){if(length(q)>L+0.15){add(r,length(q)-L-0.06,DARK);return;}float mt=CRYS+id*0.012;
#if STYLE==0
 vec2 h=abs(q.xy);float hx=max(h.x*0.866+h.y*0.5,h.y);float w=0.021*clamp((L-abs(q.z))/(0.33*L),0.0,1.0);add(r,max(hx-w,abs(q.z)-L)*0.75,mt);add(r,max(hx-0.025,abs(q.z+0.42*L)-0.016)*0.9,TRIM);
#elif STYLE==1
 q.y-=0.35*abs(q.x);float d=(abs(q.x)/0.055+abs(q.z+0.25*L)/(q.z<-0.25*L?0.75*L:1.25*L)-1.0)*0.045;add(r,max(d,abs(q.y)-0.004)*0.75,PAPERW);add(r,cap(q,vec3(0,0.004,-0.8*L),vec3(0,0.004,0.75*L),0.006,0.003),mt);
#elif STYLE==2
 q.y-=0.6*q.z*q.z;float d=length(vec2(abs(q.x)+0.11,q.z*0.155/L*1.0))-0.165;add(r,max(d,abs(q.y)-0.005)*0.55,mt);add(r,cap(q,vec3(0,0.004,-L),vec3(0,0.004,0.9*L),0.005,0.002),FRAME);
#elif STYLE==3
 float d=(abs(q.x)/0.060+abs(q.z+0.3*L)/(q.z<-0.3*L?0.7*L:1.3*L)-1.0)*0.050;add(r,max(d,abs(q.y)-0.004)*0.85,mt);add(r,max(abs(d)-0.0045,abs(q.y)-0.009)*0.85,DARK);add(r,max(abs(q.z+0.3*L)-0.004,max(d,abs(q.y)-0.008))*0.85,DARK);
#else
 add(r,ell(q,vec3(0.042+0.01*sin(id*9.0),0.020,0.62*L)),mt);
#endif
}
void swarm(inout vec2 r,vec3 p,vec3 m){float x0=SIZE==0?0.15:0.36;
 for(int i=0;i<8;i++){float k=float(i);vec3 o=vec3(x0+(SIZE==0?0.082:0.064)*k,0.035*sin(k*1.9)+0.012*k+(SIZE==0?0.0:0.02),-0.16+0.008*k*k+0.02*sin(k*3.0));vec3 q=m-o;q.xz=rot(0.15+0.075*k)*q.xz;q.xy=rot(-0.25+0.2*sin(k*2.0))*q.xy;shard(r,q-vec3(0,0,0.05),0.215-0.014*k,k);}
 for(int i=0;i<6;i++){float k=float(i);vec3 o=vec3(x0+0.045+(SIZE==0?0.082:0.066)*k,0.055+0.03*cos(k*2.3),0.06+0.016*k*k*0.7);vec3 q=m-o;q.xz=rot(0.30+0.09*k)*q.xz;q.xy=rot(0.3*sin(k*3.1))*q.xy;shard(r,q,0.145-0.010*k,k+8.0);}
 for(int i=0;i<3;i++){float k=float(i);vec3 q=vec3(i==0?p.x:m.x,p.yz)-vec3(i==0?0.0:0.055*k,-0.01*k,(SIZE==0?0.34:0.50)+0.07*k*(i==2?0.3:0.6));q.xz=rot(i==0?0.0:0.12*k)*q.xz;shard(r,q,0.18-0.02*k,k+14.0);}
#if SIZE==1
 for(int i=0;i<3;i++){float k=float(i);vec3 q=vec3(m.x,p.yz)-vec3(0.05+0.075*k,-0.30+0.03*k*k*0.6,-0.10+0.14*k*(k-1.0));q.yz=rot(1.45)*q.yz;shard(r,q,0.12,k+17.0);}
#endif
}
vec2 map(vec3 p){vec2 r=vec2(1e3,0.0);vec3 m=vec3(abs(p.x),p.yz);
#if CONCEPT==0
 ribs(r,m);
 // tail
 float z0=SIZE==0?0.06:0.24,z1=0.78,tz=max(p.z-z0,0.0);vec3 q=p;q.y+=SIZE==0?0.22*tz*tz:-0.02-0.10*tz*tz;float a0=SIZE==0?0.050:0.082,a1=SIZE==0?0.022:0.026;
 float u=clamp((p.z-z0)/(z1-z0),0.0,1.0),rad=mix(a0,a1,pow(u,0.75));float n=(z1-z0)/6.0,zz=mod(p.z-z0,n)-n*0.5;
 float tail=max(length(q.xy)-rad*(STYLE==4?1.0:1.0+0.10*cos(zz/n*PI)),max(z0-p.z,p.z-z1))*0.85;
 add(r,tail,STYLE==1?FRAME:HULL);
 add(r,max(abs(length(q.xy)-rad-0.004)-0.005,max(n*0.5-abs(zz)-(STYLE==4?0.005:0.010),max(z0-p.z,p.z-z1)))*0.8,TRIM);
 vec3 e=q-vec3(0,0,z1);
#if STYLE==0
 add(r,cylz(e,0.030,0.03),TRIM);{vec3 k=e-vec3(0,0,0.045);float an=atan(k.y,k.x),c=TAU/4.0;an=mod(an,c)-c*0.5;float l=length(k.xy);k=vec3(l*cos(an),l*sin(an),k.z);k.yz=rot(0.6)*k.yz;add(r,box(k-vec3(0.075,0,0),vec3(0.06,0.020,0.004),0.003),FRAME);}add(r,torz(e-vec3(0,0,0.045),0.145,0.007),TRIM);
#elif STYLE==1
 add(r,length(e-vec3(0,-0.055,0.0))-0.032,TRIM);add(r,length(e)-0.030,TRIM);shide(r,e-vec3(0.0,-0.085,0.0),0.07);
#elif STYLE==2
 {vec3 k=e-vec3(0,0.0,0.07);add(r,max(length(vec2(abs(k.x)+0.05,k.z))-0.115,abs(k.y-0.5*k.x*k.x)-0.004)*0.8,GREEN);k=e-vec3(0,0.05,0.05);add(r,max(length(vec2(abs(k.y)+0.05,k.z))-0.105,abs(k.x)-0.004)*0.8,GREEN);}
#elif STYLE==3
 add(r,cap(e,vec3(0,0,0),vec3(0,0.035,0.05),0.008,0.006),DARK);lantern(r,e-vec3(0,-0.03,0.055),0.055);
#else
 add(r,length(e-vec3(0,0,0.02))-0.046,LAMP);add(r,ell(vec3(m.x,e.yz)-vec3(0.06,0.02,-0.05),vec3(0.055,0.010,0.035)),TRIM);
#endif
#if SIZE==0
 // body
 float b=ell(p-vec3(0,0,-0.10),vec3(0.118,0.118,STYLE==4?0.24:0.22));add(r,b,HULL);
 add(r,max(b-0.007,min(abs(p.z+0.02),abs(p.z+0.19))-0.012),TRIM);
 float ex=STYLE==4?0.062:0.070,er=STYLE==4?0.060:0.066;
 add(r,length(p-vec3(0,0.0,-0.325))-0.070,STYLE==4?HULL:STYLE==1?HULL:FRAME);
 vec3 eye=m-vec3(ex,0.025,-0.355);
#if STYLE==1
 add(r,ell(eye,vec3(0.060,0.072,0.060))+0.0015*sin(eye.y*260.0),LAMP);add(r,cyl(vec3(eye.x,abs(eye.y)-0.066,eye.z),0.030,0.006),DARK);
#elif STYLE==4
 add(r,length(eye)-er,LENS);
#else
 add(r,length(eye)-er,LENS);vec3 k=eye;k.xz=rot(0.75)*k.xz;add(r,torz(k+vec3(0,0,0.022),er*0.97,STYLE==0?0.013:0.009),TRIM);
#endif
 add(r,cap(m,vec3(0.06,-0.08,-0.20),vec3(0.13,-0.19,-0.22),0.010,0.008),FRAME);add(r,cap(m,vec3(0.06,-0.09,0.0),vec3(0.13,-0.19,0.02),0.010,0.008),FRAME);add(r,cap(m,vec3(0.13,-0.19,-0.30),vec3(0.13,-0.19,0.10),0.011,0.011),STYLE==0?TRIM:FRAME);
#if STYLE==0
 gear(r,m-vec3(0.128,0.045,-0.09),0.062);add(r,cap(m,vec3(0.10,-0.05,-0.24),vec3(0.115,-0.05,0.02),0.014,0.014),TRIM);add(r,cap(m,vec3(0.115,-0.05,0.02),vec3(0.05,0.0,0.14),0.014,0.012),TRIM);
 add(r,cap(p,vec3(0,0.10,-0.10),vec3(0,0.20,-0.07),0.020,0.020),FRAME);add(r,tor(p-vec3(0,0.205,-0.068),0.020,vec2(0.010,0.008)),TRIM);add(r,cap(m,vec3(0.02,0.06,-0.37),vec3(0.06,0.15,-0.50),0.005,0.004),TRIM);add(r,length(m-vec3(0.06,0.15,-0.50))-0.012,LAMP);
#elif STYLE==1
 rope(r,p-vec3(0,0,-0.105),0.122,0.020);shide(r,m-vec3(0.125,-0.045,-0.105),0.085);shide(r,p-vec3(0,-0.135,-0.105),0.07);add(r,shrine(p-vec3(0,0.115,-0.10),vec2(0.105,0.15),0.065),ROOF);add(r,cap(p,vec3(0,0.19,-0.17),vec3(0,0.19,-0.03),0.009,0.009),TRIM);
#elif STYLE==2
 add(r,leafy(p,vec3(0,0.10,-0.10),0.075),GREEN);add(r,leafy(m,vec3(0.055,0.085,-0.03),0.05),GREEN);add(r,leafy(m,vec3(0.045,0.085,-0.18),0.045),GREEN);add(r,cap(p,vec3(0,0.14,-0.08),vec3(0.02,0.26,-0.06),0.006,0.004),GREEN);add(r,ell(p-vec3(0.045,0.265,-0.06),vec3(0.038,0.012,0.022)),GREEN);add(r,ell(p-vec3(-0.01,0.275,-0.05),vec3(0.032,0.012,0.020)),GREEN);
#elif STYLE==3
 add(r,gable(p-vec3(0,0.085,-0.10),vec2(0.12,0.13),0.09),ROOF);add(r,box(p-vec3(0.045,0.17,-0.04),vec3(0.018,0.045,0.018),0.003),CRATE);win(r,m-vec3(0.117,0.01,-0.10),0.032);add(r,box(m-vec3(0.135,-0.055,-0.10),vec3(0.022,0.016,0.055),0.004),FRAME);add(r,leafy(m,vec3(0.137,-0.032,-0.13),0.022),GREEN);add(r,leafy(m,vec3(0.137,-0.032,-0.075),0.022),GREEN);
#else
 add(r,ell(m-vec3(0.108,-0.035,-0.24),vec3(0.018,0.018,0.022)),REDL);win(r,m-vec3(0.116,0.01,-0.09),0.036);add(r,cap(m,vec3(0.02,0.06,-0.36),vec3(0.05,0.155,-0.42),0.006,0.005),TRIM);add(r,length(m-vec3(0.05,0.155,-0.42))-0.017,LAMP);
#endif
#else
 // hull with an open front for the pilot
 float b=smin(ell(p-vec3(0,-0.035,-0.06),vec3(0.20,0.165,0.37)),ell(p-vec3(0,0.0,0.24),vec3(0.095,0.095,0.24)),0.10);
 float hole=ell(p-vec3(0,0.10,-0.165),vec3(0.140,0.17,0.185));b=smax(b,-hole,0.02);add(r,b,hole<0.010?INSIDE:HULL);
 add(r,max(abs(hole)-0.011,abs(ell(p-vec3(0,-0.035,-0.06),vec3(0.20,0.165,0.37)))-0.011)*0.8,TRIM);
 person(r,p-vec3(0,0.045,-0.135));add(r,box(p-vec3(0,0.03,-0.065),vec3(0.06,0.085,0.014),0.012),CRATE);
 vec3 eye=m-vec3(0.105,-0.045,-0.395);
#if STYLE==1
 add(r,ell(eye,vec3(0.058,0.070,0.058))+0.0015*sin(eye.y*260.0),LAMP);add(r,cyl(vec3(eye.x,abs(eye.y)-0.064,eye.z),0.030,0.006),DARK);
#else
 add(r,length(eye)-0.066,LENS);vec3 k=eye;k.xz=rot(0.55)*k.xz;add(r,torz(k+vec3(0,0,0.018),0.066,STYLE==4?0.007:0.011),TRIM);
#endif
 win(r,m-vec3(0.187,-0.02,0.055),0.034);win(r,m-vec3(0.160,-0.015,0.145),0.026);
 add(r,cap(m,vec3(0.10,-0.16,-0.22),vec3(0.17,-0.27,-0.24),0.011,0.009),FRAME);add(r,cap(m,vec3(0.10,-0.16,0.08),vec3(0.17,-0.27,0.10),0.011,0.009),FRAME);add(r,cap(m,vec3(0.17,-0.27,-0.36),vec3(0.17,-0.27,0.20),0.013,0.013),STYLE==0?TRIM:FRAME);
 add(r,min(box(p-vec3(0.045,-0.215,-0.02),vec3(0.05,0.04,0.06),0.004),box(p-vec3(-0.055,-0.208,0.0),vec3(0.042,0.034,0.05),0.004)),CRATE);
#if STYLE==0
 add(r,cylz(p-vec3(0,0.145,0.125),0.062,0.105)-0.008,TRIM);add(r,length(p-vec3(0,0.145,0.02))-0.050,FRAME);for(int i=0;i<3;i++)add(r,cap(m,vec3(0.035,0.19,0.07+0.065*float(i)),vec3(0.05,0.275-0.02*float(i),0.09+0.07*float(i)),0.013,0.015),FRAME);gear(r,m-vec3(0.205,0.06,0.0),0.055);add(r,cap(m,vec3(0.19,-0.09,-0.20),vec3(0.17,-0.09,0.20),0.013,0.013),TRIM);
#elif STYLE==1
 add(r,shrine(p-vec3(0,0.285,-0.06),vec2(0.235,0.30),0.13),ROOF);add(r,cap(p,vec3(0,0.425,-0.14),vec3(0,0.425,0.02),0.014,0.014),TRIM);add(r,cap(m,vec3(0.145,0.0,-0.25),vec3(0.145,0.31,-0.25),0.012,0.012),HULL);add(r,cap(m,vec3(0.15,0.0,0.08),vec3(0.15,0.31,0.08),0.012,0.012),HULL);rope(r,p-vec3(0,-0.02,0.30),0.088,0.019);shide(r,m-vec3(0.095,-0.03,0.30),0.08);lantern(r,m-vec3(0.20,0.215,-0.31),0.045);
#elif STYLE==2
 add(r,leafy(p,vec3(0,0.13,0.10),0.085),GREEN);add(r,leafy(m,vec3(0.075,0.11,0.17),0.06),GREEN);add(r,leafy(m,vec3(0.10,0.10,0.04),0.055),GREEN);add(r,leafy(p,vec3(0,0.10,0.24),0.055),GREEN);add(r,cap(p,vec3(0,0.2,0.1),vec3(0.01,0.30,0.11),0.010,0.007),FRAME);add(r,leafy(p,vec3(0.01,0.34,0.11),0.070),GREEN);
#elif STYLE==3
 add(r,box(p-vec3(0,0.135,0.10),vec3(0.115,0.085,0.115),0.006),PAPERW);add(r,gable(p-vec3(0,0.215,0.10),vec2(0.165,0.145),0.115),ROOF);add(r,box(p-vec3(0.065,0.325,0.15),vec3(0.022,0.06,0.022),0.003),CRATE);win(r,m-vec3(0.117,0.15,0.10),0.032);add(r,box(m-vec3(0.135,0.10,0.10),vec3(0.018,0.014,0.06),0.003),FRAME);add(r,leafy(m,vec3(0.137,0.122,0.075),0.022),GREEN);add(r,leafy(m,vec3(0.137,0.122,0.125),0.022),GREEN);lantern(r,p-vec3(0,-0.06,-0.475),0.045);
 add(r,min(abs(box(vec3(m.x,p.yz)-vec3(0.05,0.15,-0.018),vec3(0.05,0.07,0.002),0.0))-0.004,1e3),FRAME);
#else
 add(r,ell(p-vec3(0,0.08,0.12),vec3(0.125,0.125,0.17)),HULL);add(r,cap(m,vec3(0.055,0.16,0.10),vec3(0.07,0.27,0.08),0.006,0.005),TRIM);add(r,length(m-vec3(0.07,0.27,0.08))-0.021,LAMP);cat(r,p-vec3(0,0.225,0.14));add(r,ell(m-vec3(0.180,-0.075,-0.22),vec3(0.022,0.020,0.028)),REDL);
#endif
#endif
#else
 swarm(r,p,m);
#if SIZE==0
#if STYLE==0
 gear(r,vec3(p.z,p.y,p.x)-vec3(-0.02,0,0),0.125);add(r,length(p)-0.066,CORE);add(r,tor(p,0.098,vec2(0.008,0.014)),TRIM);add(r,torx(p,0.098,0.008),TRIM);add(r,cap(p,vec3(0,0,-0.07),vec3(0,0,-0.24),0.022,0.007),TRIM);add(r,cap(p,vec3(0,0,0.06),vec3(0,0,0.18),0.022,0.012),FRAME);
#elif STYLE==1
 add(r,box(p-vec3(0,-0.01,0),vec3(0.070,0.080,0.070),0.006),LAMP);{vec3 a=vec3(abs(p.x),p.y+0.01,abs(p.z));add(r,box(a-vec3(0.072,0,0.072),vec3(0.008,0.095,0.008),0.002),HULL);add(r,box(vec3(a.x,abs(a.y),a.z)-vec3(0.036,0.085,0.036),vec3(0.05,0.007,0.05),0.002),HULL);}add(r,shrine(p-vec3(0,0.088,0),vec2(0.14,0.14),0.075),ROOF);add(r,length(p-vec3(0,0.18,0))-0.016,TRIM);shide(r,m-vec3(0.095,0.05,0.0),0.06);add(r,cap(p,vec3(0,-0.1,0),vec3(0,-0.16,0),0.005,0.005),ROPE);add(r,length(p-vec3(0,-0.175,0))-0.022,TRIM);
#elif STYLE==2
 add(r,ell(p-vec3(0,-0.045,0),vec3(0.085,0.055,0.085)),CRATE);add(r,leafy(p,vec3(0,-0.005,0),0.062),GREEN);add(r,cap(p,vec3(0,0.03,0),vec3(0.005,0.085,0),0.005,0.004),GREEN);add(r,ell(p-vec3(0.032,0.088,0),vec3(0.032,0.009,0.018)),GREEN);add(r,ell(p-vec3(-0.027,0.096,0),vec3(0.028,0.009,0.017)),GREEN);add(r,tor(p,0.132,vec2(0.011,0.014)),FRAME);add(r,length(p-vec3(0,0,-0.145))-0.018,LAMP);
#elif STYLE==3
 lantern(r,p-vec3(0,-0.02,0),0.145);add(r,tor((p-vec3(0,0.175,0)).xzy,0.022,vec2(0.005,0.005)),DARK);
#else
 add(r,ell(p,vec3(0.118,0.108,0.118)),HULL);add(r,ell(m-vec3(0.036,0.012,-0.110),vec3(0.010,0.014,0.008)),DARK);add(r,ell(m-vec3(0.066,-0.014,-0.096),vec3(0.016,0.010,0.010)),REDL);add(r,cap(p,vec3(0,0.10,0),vec3(0.012,0.155,0),0.006,0.005),GREEN);add(r,ell(p-vec3(0.042,0.160,0),vec3(0.034,0.010,0.020)),GREEN);add(r,length(p-vec3(0,-0.02,0.112))-0.030,LAMP);
#endif
#else
#if STYLE==0
 float b=ell(p-vec3(0,0.02,0.02),vec3(0.20,0.20,0.40)),in1=ell(p-vec3(0,0.03,0.02),vec3(0.18,0.18,0.375));b=max(max(b,-in1),p.y-0.0);add(r,b*0.9,in1<0.006?INSIDE:HULL);add(r,max(abs(ell(p-vec3(0,0.02,0.02),vec3(0.20,0.20,0.40)))-0.012,abs(p.y)-0.010),TRIM);add(r,max(in1,abs(p.y+0.095)-0.01),INSIDE);
 person(r,p-vec3(0,0.0,-0.06));{vec3 k=p-vec3(0,0.02,-0.20);k.yz=rot(0.4)*k.yz;add(r,torz(k,0.045,0.006),TRIM);add(r,cap(k,vec3(0,0,0),vec3(0,-0.1,0.0),0.006,0.006),TRIM);}
 add(r,torz(p-vec3(0,0.06,0.13),0.315,0.013),TRIM);add(r,torz(p-vec3(0,0.06,0.155),0.330,0.007),FRAME);add(r,cylz(p-vec3(0,0.05,0.20),0.055,0.07),TRIM);add(r,length(p-vec3(0,0.05,0.30))-0.050,CORE);add(r,cap(m,vec3(0.03,0.09,0.17),vec3(0.05,0.20,0.20),0.013,0.015),FRAME);gear(r,m-vec3(0.205,-0.06,0.05),0.058);add(r,box(p-vec3(0.06,-0.05,0.08),vec3(0.045,0.04,0.035),0.004),CRATE);lantern(r,p-vec3(0,0.045,-0.42),0.042);
#elif STYLE==1
 add(r,cyl(p-vec3(0,-0.10,0.02),0.285,0.014)-0.004,FRAME);add(r,tor(p-vec3(0,-0.10,0.02),0.290,vec2(0.012,0.020)),HULL);add(r,cyl(p-vec3(0,-0.085,0.02),0.235,0.006),ROPE);
 {vec3 a=vec3(abs(p.x),p.y,abs(p.z-0.02));add(r,cap(a,vec3(0.175,-0.1,0.175),vec3(0.175,0.20,0.175),0.013,0.013),HULL);add(r,min(box(a-vec3(0.0,0.155,0.175),vec3(0.20,0.009,0.009),0.002),box(a-vec3(0.175,0.155,0.0),vec3(0.009,0.009,0.20),0.002)),HULL);add(r,shrine(p-vec3(0,0.185,0.02),vec2(0.30,0.30),0.15),ROOF);lantern(r,a-vec3(0.245,0.125,0.245),0.040);add(r,cap(a,vec3(0.245,0.165,0.245),vec3(0.255,0.21,0.255),0.003,0.003),ROPE);}
 add(r,length(p-vec3(0,0.365,0.02))-0.024,TRIM);person(r,p-vec3(0,-0.005,-0.02));add(r,min(box(p-vec3(0.10,-0.055,0.10),vec3(0.04,0.03,0.04),0.004),box(p-vec3(-0.10,-0.06,0.11),vec3(0.035,0.025,0.045),0.004)),CRATE);
 {float a=abs(p.x);vec3 k=p-vec3(0,0.135-0.0,-0.172);k.y+=0.05-1.6*a*a;add(r,max((length(k.yz)-0.013*(1.0+0.15*sin(p.x*110.0+4.0*atan(k.z,k.y))))*0.7,a-0.175),ROPE);shide(r,vec3(p.z+0.18,p.y-0.085,a-0.07),0.05);}
#elif STYLE==2
 add(r,max(ell(p-vec3(0,0.03,0.0),vec3(0.275)),p.y+0.11)+0.0,HULL);add(r,tor(p-vec3(0,0.02,0),0.290,vec2(0.016,0.022)),FRAME);add(r,tor((p-vec3(0,0.03,0)).xzy,0.283,vec2(0.009,0.009)),FRAME);add(r,torx(p-vec3(0,0.03,0),0.283,0.009),FRAME);add(r,cyl(p-vec3(0,-0.11,0),0.225,0.01),FRAME);
 person(r,p-vec3(0,-0.005,-0.09));add(r,leafy(m,vec3(0.13,-0.06,0.08),0.07),GREEN);add(r,leafy(p,vec3(0,-0.05,0.14),0.085),GREEN);add(r,cap(p,vec3(0,-0.05,0.13),vec3(0.0,0.11,0.12),0.012,0.008),FRAME);add(r,leafy(p,vec3(0,0.155,0.12),0.085),GREEN);add(r,leafy(m,vec3(0.17,-0.075,-0.05),0.045),GREEN);add(r,leafy(p,vec3(0,0.325,0.0),0.045),GREEN);add(r,length(m-vec3(0.08,-0.03,-0.275))-0.022,LAMP);
#elif STYLE==3
 float b=ell(p-vec3(0,0.02,0.0),vec3(0.19,0.20,0.40)),in1=ell(p-vec3(0,0.03,0.0),vec3(0.172,0.182,0.38));b=max(max(b,-in1),p.y+0.01-0.35*p.z*p.z);add(r,b*0.8,in1<0.006?INSIDE:HULL);add(r,max(abs(ell(p-vec3(0,0.02,0.0),vec3(0.19,0.20,0.40)))-0.012,abs(p.y+0.01-0.35*p.z*p.z)-0.010)*0.9,TRIM);add(r,max(in1,abs(p.y+0.10)-0.01),INSIDE);
 add(r,box(p-vec3(0,0.045,0.12),vec3(0.125,0.115,0.125),0.006),PAPERW);add(r,gable(p-vec3(0,0.150,0.12),vec2(0.175,0.155),0.13),ROOF);add(r,box(p-vec3(0.07,0.275,0.17),vec3(0.024,0.06,0.024),0.003),CRATE);win(r,m-vec3(0.127,0.07,0.12),0.036);add(r,box(p-vec3(0,0.03,-0.006),vec3(0.040,0.085,0.004),0.003),FRAME);add(r,length(p-vec3(0,0.155,-0.008))-0.026,WINDOW);
 {vec3 a=vec3(m.x,p.y,abs(p.z-0.12));add(r,box(a-vec3(0.122,0.045,0.122),vec3(0.009,0.117,0.009),0.002),FRAME);}add(r,box(m-vec3(0.145,0.015,0.12),vec3(0.018,0.014,0.065),0.003),FRAME);add(r,leafy(m,vec3(0.147,0.038,0.09),0.023),GREEN);add(r,leafy(m,vec3(0.147,0.038,0.15),0.023),GREEN);person(r,p-vec3(0,0.01,-0.13));add(r,cap(p,vec3(0,0.05,-0.38),vec3(0,0.15,-0.43),0.009,0.007),FRAME);lantern(r,p-vec3(0,0.09,-0.455),0.042);
#else
 float b=ell(p,vec3(0.270,0.245,0.300)),in1=ell(p,vec3(0.250,0.225,0.280)),h=length(p-vec3(0,0.03,-0.30))-0.205;b=smax(max(b,-in1),-h,0.02);add(r,b*0.9,in1<0.010?INSIDE:HULL);add(r,max(abs(h)-0.012,abs(ell(p,vec3(0.260,0.235,0.290)))-0.018)*0.8,TRIM);add(r,max(in1,abs(p.y+0.14)-0.01),FRAME);add(r,ell(p-vec3(0,-0.115,-0.05),vec3(0.12,0.035,0.10)),REDL);
 person(r,p-vec3(0,-0.005,-0.06));add(r,cyl(p-vec3(0,0.0,-0.165),0.015,0.014),PAPERW);win(r,m-vec3(0.262,0.03,0.06),0.055);cat(r,p-vec3(0.05,0.265,0.02));add(r,cap(p,vec3(-0.1,0.22,0.05),vec3(-0.11,0.30,0.05),0.005,0.005),GREEN);add(r,ell(p-vec3(-0.085,0.305,0.05),vec3(0.032,0.010,0.02)),GREEN);add(r,ell(p-vec3(-0.135,0.312,0.05),vec3(0.028,0.010,0.02)),GREEN);add(r,length(p-vec3(0,0.165,-0.04))-0.030,LAMP);
#endif
#endif
#endif
 return r;}
// see-through: x distance, y 1 wing, 2 glass
vec2 mapT(vec3 p){vec3 m=vec3(abs(p.x),p.yz);vec2 r=vec2(1e3,0);
#if CONCEPT==0
 for(int i=0;i<2;i++){vec3 q=wing(m,i);add(r,max(shape(q.xz,i),abs(q.y)-0.0025)*0.65,1.0);}
#if SIZE==1&&STYLE!=1
 float h=ell(p-vec3(0,0.10,-0.165),vec3(0.140,0.17,0.185));add(r,max(abs(h)-0.002,-ell(p-vec3(0,-0.035,-0.06),vec3(0.20,0.165,0.37)))*0.9,2.0);
#endif
#elif STYLE==2
#if SIZE==0
 add(r,abs(length(p)-0.125)-0.0015,2.0);
#else
 add(r,max(abs(length(p-vec3(0,0.03,0))-0.277)-0.002,-p.y-0.11),2.0);
#endif
#endif
 return r;}
vec3 pw(vec3 c){return pow(c,vec3(2.2));}
vec3 bg(vec3 d,float lod){vec2 uv=vec2(0.5+atan(d.x,-d.z)/2.6,0.58-asin(clamp(d.y,-1.0,1.0))/1.5);uv=abs(mod(uv+1.0,2.0)-1.0);return pw(textureLod(back,uv,lod).rgb);}
'''+nor+'''
vec3 norT(vec3 p){vec2 e=vec2(1,-1)*0.0015;return normalize(e.xyy*mapT(p+e.xyy).x+e.yyx*mapT(p+e.yyx).x+e.yxy*mapT(p+e.yxy).x+e.xxx*mapT(p+e.xxx).x);}
vec3 pal(float t){return 0.5+0.5*cos(TAU*(t+vec3(0.0,0.33,0.67)));}
void surface(float mt,vec3 p,vec3 n,out vec3 c,out float ro,out float me,out vec3 em){
 c=vec3(0.7);ro=0.5;me=0.0;em=vec3(0);float grainy=sin(p.z*90.0+5.0*sin(p.y*40.0)+3.0*sin(p.x*55.0));float plank=smoothstep(0.02,0.10,abs(fract(atan(p.y+0.02,abs(p.x))*4.5)-0.5)*2.0);
 if(mt>=CRYS&&mt<CRYS+1.5){float id=(mt-CRYS)/0.012;ro=0.05;
  c=STYLE==0?vec3(0.62,0.17,0.012):STYLE==1?vec3(0.75,0.06,0.03):STYLE==2?mix(vec3(0.12,0.42,0.06),vec3(0.03,0.38,0.26),0.5+0.5*sin(id*2.1)):STYLE==3?(mod(id,5.0)<0.5?vec3(0.55,0.03,0.04):mod(id,5.0)<1.5?vec3(0.75,0.36,0.03):mod(id,5.0)<2.5?vec3(0.03,0.28,0.12):mod(id,5.0)<3.5?vec3(0.03,0.12,0.45):vec3(0.35,0.04,0.25)):mix(mix(vec3(0.05,0.36,0.34),vec3(0.68,0.16,0.14),0.5+0.5*sin(id*2.4)),vec3(0.80,0.45,0.10),0.35+0.35*sin(id*1.3));
  em=c*(STYLE==0?0.15+0.75*pow(1.0-abs(n.y),2.0):STYLE==1?0.3:STYLE==2?0.28:STYLE==3?0.35:0.10);if(STYLE==4)ro=0.65;if(STYLE==2)c*=1.0-0.35*smoothstep(0.75,1.0,sin(p.x*170.0+p.z*120.0));return;}
 if(mt==HULL){
#if STYLE==0
  c=vec3(0.20,0.085,0.035)*(0.85+0.15*grainy)*mix(0.35,1.0,plank);ro=0.3;
#elif STYLE==1
  c=vec3(0.66,0.045,0.018);ro=0.22;
#elif STYLE==2
  c=vec3(0.80,0.80,0.74);ro=0.3;
#elif STYLE==3
  c=vec3(0.07,0.27,0.29)*(0.9+0.1*grainy)*mix(0.45,1.0,plank);ro=0.5;
#else
  c=vec3(0.66,0.55,0.39);ro=0.75;if(p.y<-0.045)c=vec3(0.17,0.40,0.39);
#endif
 }else if(mt==TRIM){if(STYLE==0){c=vec3(0.86,0.52,0.17);me=1.0;ro=0.24;}else if(STYLE==1){c=vec3(0.95,0.66,0.22);me=1.0;ro=0.25;}else if(STYLE==2){c=vec3(0.55,0.33,0.15)*(0.9+0.1*grainy);ro=0.5;}else if(STYLE==3){c=vec3(0.82,0.72,0.52);ro=0.5;}else{c=vec3(0.62,0.25,0.20);ro=0.6;}
 }else if(mt==FRAME){if(STYLE==0){c=vec3(0.78,0.30,0.14);me=1.0;ro=0.28;}else if(STYLE==1){c=vec3(0.075,0.040,0.025);ro=0.4;}else if(STYLE==2){c=vec3(0.60,0.38,0.18)*(0.9+0.12*grainy);ro=0.5;}else if(STYLE==3){c=vec3(0.19,0.095,0.045)*(0.9+0.15*grainy);ro=0.55;}else{c=vec3(0.68,0.50,0.32);ro=0.6;}
 }else if(mt==ROOF){if(STYLE==0){c=vec3(0.86,0.52,0.17);me=1.0;ro=0.3;}else if(STYLE==1){float t=sin((abs(p.x)>abs(p.z)?p.z:p.x)*190.0);c=vec3(0.045,0.060,0.075)*(0.9+0.4*t);ro=0.45;}else if(STYLE==3){float row=floor(p.y*75.0);float t=fract(p.z*26.0+0.5*mod(row,2.0));c=mix(vec3(0.50,0.13,0.05),vec3(0.66,0.24,0.10),hash(vec2(row,floor(p.z*26.0+0.5*mod(row,2.0)))))*(0.45+0.55*smoothstep(0.0,0.3,fract(p.y*75.0)))*(0.6+0.4*smoothstep(0.0,0.15,t));ro=0.8;}else c=vec3(0.35,0.55,0.62);
 }else if(mt==LENS){ro=0.03;c=STYLE==0?vec3(0.30,0.13,0.02):STYLE==2?vec3(0.02,0.16,0.16):STYLE==3?vec3(0.28,0.18,0.04):vec3(0.05,0.07,0.10);em=STYLE==0?vec3(0.9,0.30,0.03)*0.35:STYLE==3?vec3(1.0,0.60,0.20)*0.7:STYLE==2?vec3(0.05,0.35,0.30)*0.4:vec3(0);
 }else if(mt==LAMP){c=vec3(0.9,0.7,0.4);em=vec3(1.0,0.56,0.20)*(STYLE==0||STYLE==1?2.0:1.5);if(STYLE==1)em*=0.75+0.25*sin(p.y*260.0);
 }else if(mt==CORE){em=vec3(1.0,0.45,0.10)*2.4;
 }else if(mt==REDL){if(STYLE==4){c=vec3(0.88,0.42,0.38);ro=0.8;}else if(STYLE==3){c=vec3(0.60,0.07,0.05);ro=0.9;}else em=vec3(1.0,0.08,0.05)*2.0;
 }else if(mt==GREEN){float h=hash(floor(p.xz*70.0)+floor(p.y*70.0)*7.0);c=mix(vec3(0.05,0.17,0.03),vec3(0.20,0.42,0.06),hash(floor(p.yz*40.0))+0.3*n.y);if(h>0.90&&SIZE+CONCEPT<9)c=STYLE==3?vec3(0.85,0.12,0.16):STYLE==2?vec3(0.95,0.72,0.20):vec3(0.9,0.6,0.6);ro=0.8;
 }else if(mt==PAPERW){c=vec3(0.86,0.83,0.75);ro=0.9;em=c*0.06;
 }else if(mt==SKIN){c=vec3(0.72,0.43,0.29);ro=0.7;
 }else if(mt==CLOTH){c=STYLE==0?vec3(0.30,0.10,0.05):STYLE==1?vec3(0.10,0.16,0.34):STYLE==2?vec3(0.75,0.45,0.08):STYLE==3?vec3(0.55,0.42,0.22):vec3(0.55,0.68,0.50);ro=0.9;
 }else if(mt==HAT){c=STYLE==0?vec3(0.13,0.06,0.03):STYLE==1?vec3(0.72,0.55,0.28):STYLE==3?vec3(0.25,0.17,0.10):STYLE==2?vec3(0.07,0.03,0.02):vec3(0.14,0.07,0.04);ro=0.85;
 }else if(mt==DARK){c=vec3(0.03,0.028,0.027);ro=0.5;
 }else if(mt==ROPE){c=vec3(0.68,0.53,0.28);ro=0.95;
 }else if(mt==WINDOW){c=vec3(0.3,0.2,0.1);ro=0.1;em=vec3(1.0,0.58,0.22)*(view==2?1.5:0.95);
 }else if(mt==CRATE){c=STYLE==4?vec3(0.32,0.20,0.12):vec3(0.42,0.25,0.11)*(0.85+0.2*grainy);ro=0.8;if(STYLE==3&&p.y>0.15)c=vec3(0.45,0.20,0.13);
 }else if(mt==INSIDE){c=STYLE==4?vec3(0.85,0.62,0.48):STYLE==2?vec3(0.62,0.52,0.38):vec3(0.28,0.14,0.07);ro=0.8;em=c*(STYLE==4?0.28:0.10)*vec3(1.0,0.75,0.45);}
}
void fragment(){
 vec2 s=(UV-0.5)*vec2(1.5,-1.0);
 vec3 eye=view==0?vec3(1.40,0.62,-1.72):vec3(0.0,1.05,2.75);vec3 at=view==0?vec3(0,-0.01,0.05):vec3(0,0.05,0);
#if SIZE==1
 if(view==0){eye=vec3(1.38,0.70,-1.70);at=vec3(0,0.05,0.05);}
#endif
 vec3 f=normalize(at-eye),x=normalize(cross(f,vec3(0,1,0))),y=cross(x,f);vec3 d=normalize(f*(CONCEPT==1?(view==1?1.66:1.46):1.72)+x*s.x+y*s.y);
 float bank=view==1?0.0:-0.10;mat3 R=mat3(vec3(cos(bank),sin(bank),0),vec3(-sin(bank),cos(bank),0),vec3(0,0,1));
 vec3 o=R*eye,dd=R*d;
 vec3 sun=normalize(R*(view==1?vec3(-0.55,0.80,0.55):vec3(0.85,0.80,-0.35)));
 vec3 light=STYLE==0?vec3(1.0,0.66,0.36)*2.4:STYLE==1?vec3(1.0,0.74,0.50)*2.2:STYLE==4?vec3(1.0,0.84,0.68)*1.7:vec3(1.0,0.93,0.82)*2.3;
 vec3 sky=STYLE==0?vec3(0.46,0.40,0.50):STYLE==1?vec3(0.50,0.48,0.60):STYLE==4?vec3(0.52,0.52,0.58):vec3(0.50,0.62,0.80),low=STYLE==0||STYLE==1?vec3(0.26,0.18,0.13):STYLE==4?vec3(0.40,0.32,0.32):vec3(0.24,0.25,0.18);
 vec2 buv=view==1?vec2(0.10,0.22)+UV*vec2(0.80,0.74):vec2(0.05,0.08)+UV*vec2(0.9,0.85);vec3 behind=pw(textureLod(back,buv,view==1?1.6:3.0).rgb);
 vec3 col=vec3(0);float t=0.9,mt=0.0;bool hit=false;
 for(int i=0;i<200&&t<4.2;i++){vec2 h=map(o+dd*t);if(h.x<0.0008){hit=true;mt=h.y;break;}t+=h.x*0.88;}
 if(hit){vec3 p=o+dd*t,n=nor(p),c,em;float ro,me;surface(mt,p,n,c,ro,me,em);
  if(mt==LENS||mt==INSIDE||mt==CLOTH)n=normalize(n);
  float sh=1.0,tt=0.02;for(int i=0;i<30;i++){float h=map(p+n*0.003+sun*tt).x;sh=min(sh,11.0*h/tt);tt+=clamp(h,0.012,0.09);if(h<0.0005||tt>1.3)break;}sh=clamp(sh,0.0,1.0);
  float ao=0.0;for(int i=1;i<5;i++){float h=0.028*float(i);ao+=(h-map(p+n*h).x)/h*0.25;}ao=clamp(1.0-0.75*ao,0.15,1.0);
  float nl=max(dot(n,sun),0.0);if(STYLE==4)nl=mix(nl,0.5+0.5*dot(n,sun),0.35);vec3 amb=mix(low,sky,0.5+0.5*n.y)*ao;
  vec3 h=normalize(sun-dd);float fr=pow(1.0-max(dot(n,-dd),0.0),5.0);vec3 f0=mix(vec3(0.04),c,me),F=f0+(1.0-f0)*fr*(1.0-ro);
  float pwr=2.0/max(ro*ro*ro*ro,0.0004);float sp=min(pow(max(dot(n,h),0.0),pwr)*(pwr+2.0)/8.0,30.0);
  vec3 refl=bg(transpose(R)*reflect(dd,n),2.0+ro*7.0)*(0.35+0.65*ao);if(mt==PAPERW||mt==GREEN)amb+=light*0.10*max(-dot(n,sun),0.0);
  col=c*(1.0-me)*(nl*sh*light*0.38+amb*0.9)+F*(refl*1.15+me*amb*0.35+sp*nl*sh*light*0.22)+em;if(mt>=CRYS&&mt<CRYS+1.5&&STYLE!=1){vec3 b=bg(transpose(R)*refract(dd,n,0.72),2.5);col=mix(col,(c*1.5+0.05)*(b*1.5+0.10),STYLE==2?0.35:STYLE==4?0.12:0.60)+F*refl;}
  if(only_light)col=min(em*step(0.75,max(em.r,max(em.g,em.b))),vec3(3));
 }else t=4.2;
 float u=0.9,a=1.0;vec3 over=vec3(0);int layers=0;
 for(int i=0;i<230&&u<t&&layers<5;i++){vec3 p=o+dd*u;vec2 q=mapT(p);if(q.x<0.0011){vec3 n=norT(p);if(dot(n,dd)>0.0)n=-n;float fr=pow(1.0-abs(dot(n,-dd)),2.0);vec3 c=vec3(1);float k=0.1;
   if(q.y<1.5){vec3 m=vec3(abs(p.x),p.yz);vec3 w0=wing(m,0),w1=wing(m,1);int i0=abs(w0.y)<abs(w1.y)?0:1;if(i0==0&&shape(w0.xz,0)>0.004)i0=1;if(i0==1&&shape(w1.xz,1)>0.004)i0=0;vec3 w=i0==0?w0:w1;float li=0.35+0.65*abs(dot(n,sun));
#if STYLE==0
    c=mix(vec3(0.62,0.40,0.20),vec3(0.72,0.52,0.30),0.5+0.5*sin(w.x*60.0))*li;k=0.86;c*=0.85+0.15*hash(floor(w.xz*90.0));
#elif STYLE==1
    c=vec3(0.90,0.86,0.77)*li;k=0.80;c=mix(c,vec3(0.72,0.06,0.03)*li,smoothstep(0.53,0.55,w.x));
#elif STYLE==2
    vec2 g=abs(fract(w.xz*vec2(24.0,34.0))-0.5);float cell=smoothstep(0.42,0.47,max(g.x,g.y));c=mix(mix(vec3(0.02,0.16,0.30),vec3(0.04,0.42,0.33),clamp(w.x*1.5,0.0,1.0))*(0.7+0.5*hash(floor(w.xz*vec2(24.0,34.0)))),vec3(0.55,0.70,0.60),cell)*li;k=mix(0.80,0.55,cell);
#elif STYLE==3
    vec2 id=floor(w.xz*vec2(11.0,15.0));float h=hash(id+3.0);vec3 cloth=h<0.25?vec3(0.62,0.14,0.10):h<0.45?vec3(0.78,0.56,0.20):h<0.65?vec3(0.14,0.34,0.34):h<0.85?vec3(0.80,0.72,0.55):vec3(0.34,0.40,0.18);vec2 g=abs(fract(w.xz*vec2(11.0,15.0))-0.5);cloth*=1.0-0.45*smoothstep(0.45,0.48,max(g.x,g.y));if(h>0.45&&h<0.65)cloth+=0.18*step(0.35,sin(w.x*240.0)*sin(w.z*240.0));c=cloth*cloth*1.5*li;k=0.97;
#else
    c=mix(vec3(0.85,0.48,0.36),vec3(0.22,0.58,0.56),clamp(w.x*1.7,0.0,1.0))*(0.6+0.4*li);k=0.62;
#endif
    c*=light*0.30+sky*0.55;c+=bg(transpose(R)*reflect(dd,n),3.0)*(STYLE==3||STYLE==0?0.06:0.25)*fr;k=clamp(k+0.2*fr,0.0,0.97);
   }else{k=0.05+0.55*fr;c=bg(transpose(R)*reflect(dd,n),1.5)*1.1+vec3(0.02);float sp=pow(max(dot(n,normalize(sun-dd)),0.0),400.0);c+=light*sp*6.0;k=max(k,min(sp,1.0));}
   if(only_light)c=vec3(0);over+=a*k*c;a*=1.0-k;layers++;u+=0.014;}
  else u+=max(q.x*0.9,0.0018);}
 if(only_light){COLOR=vec4(col*a*0.33*float(hit),1.0);}else{
 vec3 mine=col*a*float(hit)+over;mine*=0.85;mine=mine*(2.51*mine+0.03)/(mine*(2.43*mine+0.59)+0.14);col=mine+behind*a*(hit?0.0:1.0);COLOR=vec4(pow(clamp(col,0.0,1.0),vec3(1.0/2.2)),1.0);}
}
''')
