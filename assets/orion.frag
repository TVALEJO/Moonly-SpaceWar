// Pelea: una nave que sube por la nebulosa. En calma es azul y morada; al encender el bot (uMood) arde en carmesí y la nave esquiva, dispara y gana.
// uFocus.xy es el centro del carril, uFocus.z el tamaño de la nave y uSize medio ancho del carril.
float brusco(float t){float n=floor(t),f=fract(t);return mix(hash(vec2(n,7.)),hash(vec2(n+1.,7.)),smoothstep(.45,.95,f))*2.-1.;}
// Por dónde va la nave en cada instante. Las balas miran aquí para fallar siempre por poco.
float ruta(float t){return (.62*brusco(t*.62)+.16*sin(t*.9))*uMood+.10*sin(t*.45)*(1.-uMood);}
// Altura del casco en cada punto (0 fuera). De ella salen la silueta, la luz y las juntas.
float casco(vec2 p){
  p.x=abs(p.x);float h=0.;
  float fw=.200*pow(clamp((1.02-p.y)/1.35,0.,1.),.62)*smoothstep(-1.,-.30,p.y);
  if(fw>.001)h=max(h,.30*sqrt(max(1.-p.x*p.x/(fw*fw),0.)));
  // Ala en flecha con el borde de salida quebrado.
  float ala=min(min(.40-.62*p.x-.62*p.x*p.x-p.y,p.y+.46+.62*p.x*p.x-.34*smoothstep(.26,.50,p.x)*(1.-p.x)),.94-p.x);
  if(ala>0.)h=max(h,.055+.075*smoothstep(0.,.10,ala)+.10*smoothstep(.62,.0,p.x)*smoothstep(0.,.2,ala));
  float can=.044-abs(p.x-.62);float cy=min(p.y+.52,.22-p.y);
  if(can>0.&&cy>0.)h=max(h,.10+.12*sqrt(1.-pow(1.-can/.044,2.))*smoothstep(0.,.05,cy));
  float tob=.085-abs(p.x-.215);float ty=min(p.y+.86,.02-p.y);
  if(tob>0.&&ty>0.)h=max(h,.12+.13*sqrt(1.-pow(1.-tob/.085,2.))*smoothstep(0.,.12,ty));
  return h;
}
// Pintura Orion: tinta que se pliega sobre sí misma y corre hacia abajo. Devuelve manchas, vetas y hueco.
vec3 tinta(vec2 p,float t){
  vec2 q=vec2(fbm(p*1.35+vec2(0.,t)),fbm(p*1.35+vec2(5.2,t*.8+1.3)));
  vec2 r=vec2(fbm(p*1.7+3.1*q+vec2(1.7,t*.7)),fbm(p*1.7+3.1*q+vec2(8.3,t*.55)));
  float f=fbm(p*1.5+2.7*r+vec2(0.,t*.6));
  float veta=1.-abs(2.*noise(p*2.4+4.2*r+vec2(0.,t*.9))-1.);
  return vec3(f,veta,r.x);
}
// Enemigo: insecto de metal con un ojo encendido.
vec3 bicho(vec2 d,float r,float h,float t,out float tapa){
  vec2 p=d/r;p.x=abs(p.x);
  float cu=length(p*vec2(1.,1.25))-.52,al=max(max(p.x*.8+p.y*.75-.72,-.42-p.y+.55*p.x*sin(t*5.+h*9.)*.35),.28-p.x);
  float s=min(cu,al);tapa=smoothstep(.04,-.02,s);
  vec3 c=vec3(.050,.045,.085)+vec3(.20,.10,.16)*smoothstep(-.16,0.,s);
  c+=uTint*1.1*exp(-dot(p-vec2(0.,-.12),p-vec2(0.,-.12))*22.);
  return c;
}
vec3 wall(vec2 uv,vec2 m,float s,float t){
  float M=uMood,R=uFocus.z,A=uSize-R*.8;
  vec2 o=uv-vec2(0.,s*.1);
  // Nebulosa.
  float vel=mix(.035,.13,M);vec3 ti=tinta(o*vec2(1.5,1.05)+vec2(uFocus.x*.4,0.)-m*.2,t*vel+M*3.);
  float man=smoothstep(.36,.70,ti.x),luz=smoothstep(.70,.985,ti.y)*smoothstep(.34,.60,ti.x);
  vec3 a1=mix(vec3(.030,.050,.30),vec3(.27,.012,.048),M),a2=mix(vec3(.26,.075,.62),vec3(.60,.040,.115),M),a3=mix(vec3(.16,.46,1.),vec3(1.,.34,.44),M);
  vec3 col=uBase+a1*smoothstep(.22,.58,ti.x)*.80;
  col=mix(col,a2,man*smoothstep(.36,.66,ti.z)*.66);
  float zona=smoothstep(.42,.62,fbm(o*1.1+vec2(4.,t*vel*.5)));   // dónde el rojo se vuelve rosa y morado
  col=mix(col,mix(col,vec3(.30,.045,.36)*(.35+.9*man),.75),zona*M*smoothstep(.40,.62,ti.x));
  col+=a3*luz*.42+mix(vec3(.34,.10,.55),vec3(.42,.08,.36),M)*smoothstep(.54,.74,ti.z)*man*.38;
  col*=(.26+.80*smoothstep(.26,.64,ti.x))*mix(1.35,1.,M);
  // El carril: el centro se oscurece para que la nave mande.
  float lado=abs(o.x-uFocus.x)/uSize;
  col*=mix(.50,1.,smoothstep(.25,1.35,lado));
  // Estrellas: puntos en calma, rayas a toda velocidad.
  for(int i=0;i<3;i++){
    float k=float(i),n=mix(20.,44.,k*.5),v=mix(.05,1.05,M)*(1.25-k*.36);
    vec2 g=vec2(o.x*n+k*17.,(o.y+t*v)*n*mix(1.,.16,M)),ip=floor(g),fp=fract(g)-.5;float h=hash(ip+k*31.);
    vec2 c=vec2(hash(ip+2.3)-.5,(hash(ip+6.1)-.5)*.5)*.6;vec2 dd=(fp-c)*vec2(1.,mix(1.,.42,M));
    col+=mix(uLit,a3+.25,hash(ip+9.))*step(.90,h)*exp(-dot(dd,dd)*mix(420.,190.,1.-k*.5))*(.85-.2*k);
  }
  float T=t,rx=ruta(T),dx=(ruta(T+.05)-ruta(T-.05))*10.;
  vec2 nave=uFocus.xy+vec2(rx*A,.012*sin(t*1.3)+.03*M*sin(t*.7));
  vec2 d=o-nave;
  if(lado<1.9){
    // Enemigos: bajan, la nave les acierta y se deshacen en ascuas.
    for(int i=0;i<3;i++){
      float k=float(i),cic=t/3.6+k/3.,n=floor(cic),f=fract(cic),h=hash(vec2(n,k+3.));
      float tm=(n+.55-k/3.)*3.6;               // instante en que le aciertan
      float ex=uFocus.x+clamp(ruta(tm)+.10*(h-.5),-1.,1.)*A+.05*sin(t*1.4+k*2.)*max(.55-f,0.);
      float ey=.62-min(f,.55)*mix(.40,.62,h);
      vec2 e=o-vec2(ex,ey);float r=R*.48;
      if(f<.55&&dot(e,e)<r*r*1.6){float tp;vec3 bi=bicho(e,r,h,t,tp);col=mix(col,bi,tp*M);}
      else if(f>=.55&&f<.88){
        float b=(f-.55)/.33,l=length(e)/R;vec2 de=e/max(length(e),1e-4);
        float chi=pow(noise(de*2.6+vec2(n*7.,l*1.2-b*2.)),3.)*3.4;
        float on=exp(-pow((l-1.9*sqrt(b))*5.,2.));
        col+=(mix(vec3(1.,.70,.38),uTint,b)*(on*(.22+chi)+.95*exp(-l*l*5.)*(1.-b)*(1.-b)))*(1.-b)*M;
      }
    }
    // Disparos de la nave: dos cañones, rayos cortos azul hielo.
    float yy=o.y-nave.y-R*.34;
    if(yy>0.&&M>.02){
      float fr=6.5,ve=1.7,fase=fract(yy*fr/ve-t*fr),sal=t-yy/ve,x0=uFocus.x+ruta(sal)*A;
      float bx=min(abs(o.x-x0-R*.62),abs(o.x-x0+R*.62));
      float lar=smoothstep(.0,.10,fase)*smoothstep(.40,.26,fase),rafa=smoothstep(.10,.30,sin(sal*1.75)+.65);
      col+=(vec3(.62,.86,1.)*exp(-bx*bx*160000.)*1.25+vec3(.16,.46,1.)*exp(-bx*150.)*.55)*lar*rafa*M*smoothstep(.62,.40,yy);
    }
    // Balas enemigas: siempre pasan rozando.
    for(int i=0;i<7;i++){
      float k=float(i),pe=2.1+.5*hash(vec2(k,1.)),cic=t/pe+hash(vec2(k,5.)),n=floor(cic),f=fract(cic),h=hash(vec2(n,k+11.));
      float y=mix(.66,-.70,f),fc=(.66-nave.y)/1.36,tc=t+(fc-f)*pe;   // cuándo cruza la altura de la nave
      float sg=h>.5?1.:-1.,bx=clamp(ruta(tc)*A+sg*R*(1.15+1.1*fract(h*7.)),-uSize,uSize)+(f-fc)*(h-.5)*.34;
      vec2 e=o-vec2(uFocus.x+bx,y);float q=dot(e,e)/(R*R);
      if(q<1.2){
        vec2 cola=e;cola.y=min(max(e.y,0.)*.28+min(e.y,0.),1.);float qc=dot(cola,cola)/(R*R);
        col+=(uTint*(exp(-q*85.)*.9+.26*exp(-sqrt(qc)*8.5))+vec3(1.,.82,.74)*exp(-q*260.)*.9)*M;
      }
    }
    // Toberas: conos de plasma que se alargan al acelerar.
    float ro=clamp(dx*.50,-.62,.62),cr=cos(ro);vec2 p=vec2(d.x/cr,d.y)/R;
    float fy=-.80-p.y;
    if(fy>-.12&&fy<3.4&&abs(p.x)<1.){
      float ff=max(fy,0.),lg=mix(.55,1.75,M)*(1.+.12*sin(t*31.)+.10*noise(vec2(t*13.,2.))),ax=abs(p.x)-.215;
      float an=.075*(1.-.55*ff/lg)+.012*(noise(vec2(p.x*8.,ff*4.+t*9.))-.5);
      float cono=exp(-ax*ax/(an*an))*smoothstep(lg,0.,ff)*smoothstep(-.12,.02,fy);
      float nudo=.72+.28*sin(ff*17.-t*24.);
      col+=mix(vec3(.10,.34,1.),vec3(.80,.94,1.),cono*cono*.8)*cono*nudo*mix(.8,1.35,M);
      col+=vec3(.10,.28,1.)*.34*exp(-abs(ax)*6.5)*exp(-ff*1.7)*smoothstep(-.12,.1,fy)*mix(.6,1.,M);
    }
    // La nave.
    if(abs(p.x)<.98&&p.y<1.06&&p.y>-1.){
      vec2 e=vec2(.012,0.);float h=casco(p);
      float px=.75/(uRes.y*R),tapa=0.;
      for(int i=0;i<8;i++){float an=float(i)*.7854+.39;tapa+=.125*step(.001,casco(p+px*(i-2*(i/2)==0?1.:.45)*vec2(cos(an),sin(an))));}
      if(tapa>0.){
        vec3 n=normalize(vec3(casco(p-e.xy)-casco(p+e.xy),casco(p-e.yx)-casco(p+e.yx),.055));
        n.xz=vec2(n.x*cos(ro)+n.z*sin(ro),n.z*cos(ro)-n.x*sin(ro));
        float df=max(dot(n,normalize(vec3(-.42,.62,.72))),0.),es=pow(max(dot(n,normalize(vec3(-.25,.40,.92))),0.),26.);
        vec2 ap=vec2(abs(p.x),p.y);
        // Juntas, franjas y desgaste.
        float ju=min(abs(ap.y-.02-.35*ap.x),min(abs(ap.x-.385),abs(ap.y+.40+.12*ap.x)));
        float junta=1.-.45*exp(-ju*ju*26000.)*step(.12,ap.x);
        float sucio=.88+.20*noise(p*vec2(9.,5.)+3.);
        vec3 me=mix(vec3(.30,.30,.52),vec3(.92,.92,1.04),df)*(.26+.98*df)*mix(1.,.40,smoothstep(.006,-.006,abs(ap.y+.17+.10*ap.x)-.085)*step(.30,ap.x)*step(ap.x,.55))*sucio*junta;
        float fr=smoothstep(.012,.0,abs(ap.y+.62*ap.x+.62*ap.x*ap.x-.285)-.030)*step(.19,ap.x);
        vec3 marca=mix(vec3(.27,.20,.95),vec3(.92,.12,.25),M);
        me=mix(me,marca*(.30+.85*df),fr);
        me=mix(me,marca*(.25+.8*df),smoothstep(.70,.72,ap.y));
        me+=vec3(.85,.90,1.)*es*.42;
        // Cabina.
        float ca=length((p-vec2(0.,.30))*vec2(9.2,3.7));
        vec3 vid=mix(vec3(.010,.022,.070),vec3(.12,.50,.95),smoothstep(-.10,.62,p.y-.02+p.x*1.4)*.75)+vec3(.80,.92,1.)*exp(-pow(length((p-vec2(-.028,.41))*vec2(30.,11.)),2.))*.7;
        me=mix(me,vid,smoothstep(1.04,.94,ca));me*=1.-.5*exp(-pow((ca-1.05)*9.,2.));
        // Luz de la nebulosa en los cantos y bocas encendidas.
        me+=a3*pow(1.-clamp(n.z,0.,1.),2.)*.36;
        me+=vec3(.35,.70,1.)*exp(-pow(length((ap-vec2(.62,.22))*vec2(14.,10.)),2.))*(.25+.75*M*step(.5,fract(t*6.5)));
        me+=vec3(.22,.50,1.)*exp(-pow(length((ap-vec2(.215,-.86))*vec2(9.,8.)),2.))*.9;
        col=mix(col,me*.86,tapa);
      }
    }
  }
  return col/(1.+.66*dot(col,vec3(.3,.5,.2)));
}
