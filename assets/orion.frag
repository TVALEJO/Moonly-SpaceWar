// Pelea: una nave que sube por la nebulosa. En calma es azul y morada; al encender el bot (uMood) arde en carmesí y la nave esquiva, dispara y gana.
// uFocus.xy es el centro del carril, uFocus.z el tamaño de la nave y uSize medio ancho del carril.
float brusco(float t){float n=floor(t),f=fract(t);return mix(hash(vec2(n,7.)),hash(vec2(n+1.,7.)),smoothstep(.45,.95,f))*2.-1.;}
// Por dónde va la nave en cada instante. Las balas miran aquí para fallar siempre por poco.
float ruta(float t){return (.62*brusco(t*.62)+.16*sin(t*.9))*uMood+.10*sin(t*.45)*(1.-uMood);}
// Pintura Orion: tinta que se pliega sobre sí misma y corre hacia abajo. Devuelve manchas, vetas y hueco.
vec3 tinta(vec2 p,float t){
  vec2 q=vec2(fbm(p*1.35+vec2(0.,t)),fbm(p*1.35+vec2(5.2,t*.8+1.3)));
  vec2 r=vec2(fbm(p*1.7+3.1*q+vec2(1.7,t*.7)),fbm(p*1.7+3.1*q+vec2(8.3,t*.55)));
  float f=fbm(p*1.5+2.7*r+vec2(0.,t*.6));
  float veta=1.-abs(2.*noise(p*2.4+4.2*r+vec2(0.,t*.9))-1.);
  return vec3(f,veta,r.x);
}
// Enemigo: dos guadañas de obsidiana que se cierran sobre un ojo encendido.
vec3 bicho(vec2 d,float r,float h,float t,out float tapa){
  vec2 p=d/r;p.x=abs(p.x);float ab=.05*sin(t*4.+h*9.);
  // Guadaña exterior e interior: lunas menguantes que abrazan el ojo.
  float g1=max(length(p-vec2(.30+ab,.10))-.74,.64-length(p-vec2(.10+ab,-.20))),g2=max(length(p-vec2(.14,.06))-.44,.36-length(p-vec2(.02,-.10)));
  float cu=abs(p.x)*1.5+abs(p.y-.06)*.75-.30,s=min(min(g1,g2),cu);tapa=smoothstep(.022,-.010,s);
  vec3 c=vec3(.045,.036,.075)+vec3(.62,.30,.44)*smoothstep(-.050,-.004,s)*(.35+.65*smoothstep(-.6,.7,p.y))+vec3(.16,.05,.10)*smoothstep(.1,-.5,p.y);
  float oj=length((p-vec2(0.,.02))*vec2(1.5,1.));
  c+=uTint*(1.5*exp(-oj*oj*46.)+.35*exp(-oj*4.))+vec3(1.,.80,.62)*exp(-oj*oj*190.)*1.2;
  return c;
}
// La nave, en 3D: proa partida en garra que sujeta un núcleo vivo y alas de cuchillas en abanico, plegadas en calma y abiertas al pelear.
// Devuelve distancia y material: 0 blindaje, 1 a 1,4 cuchilla, 2 núcleo, 3 cristal, 4 motor.
vec2 mejor(vec2 a,vec2 b){return a.x<b.x?a:b;}
vec2 nave3(vec3 p,float M){
  vec3 q=vec3(abs(p.x),p.yz);
  // Quilla en punta de lanza, con lomo escalonado y espina.
  float w=.150*smoothstep(-.98,-.20,q.y)*smoothstep(.30,-.10,q.y);
  float k=max(q.x*.50+abs(q.z)*.86-w*.62,max(-.98-q.y,q.y-.28));
  float lw=.082*smoothstep(-.92,-.30,q.y)*smoothstep(.10,-.16,q.y);
  k=min(k,max(q.x*.74+abs(q.z-.070)*.67-lw*.80,abs(q.y+.41)-.50));
  // Garra: dos colmillos que se abren y vuelven a cerrarse.
  float s=clamp((q.y+.34)/1.38,0.,1.),cx=.055+.205*(1.-sqrt(pow(min(s-.40,0.)/.40,2.)+pow(max(s-.40,0.)/.60,2.)+.010))+.020*(1.-s)+.035*M*s*(1.-s)*2.;
  float gw=.108*smoothstep(0.,.30,s)*pow(1.-s,.70);
  float g=max((abs(q.x-cx-.02*(1.-s))*.62+abs(q.z-.015)*.78-gw*.62)*.78,max(-.34-q.y,q.y-1.03));
  // Segunda lama de la garra, montada encima.
  float g2=max((abs(q.x-cx-.034)*.80+abs(q.z-.052)*.60-gw*.46)*.78,abs(q.y-.16)-.34+.6*abs(q.x-cx));
  vec2 r=vec2(min(k,min(g,g2)),0.);
  // Cuchillas: nacen todas del hombro y se solapan como las plumas de un ala.
  for(int i=0;i<4;i++){
    float n=float(i),L=mix(1.,1.04,M)-.15*n;
    float an=mix(-1.04-.115*n,-.17-.200*n,M);
    vec2 d=q.xy-vec2(.150-.012*n,.055-.120*n),e=vec2(cos(an),sin(an));
    float u=dot(d,e),v=dot(d,vec2(-e.y,e.x))-mix(-.10,-.34,M)*u*u+mix(-.06,-.20,M)*u;
    float f=clamp(u/L,0.,1.),bw=(mix(.128,.172,M)-.012*n)*smoothstep(-.10,.34,f)*pow(1.-f,.62);
    float z=q.z+.012+.030*n-.13*u*u;
    float b=max((abs(v+bw*.34)*mix(.34,.80,step(0.,v+bw*.34))+abs(z)*.90-bw*.40)*.80,max(.04-u,u-L*.992));
    r=mejor(r,vec2(b,1.+.4*clamp((v+bw*.34)/max(bw*.50,.004),0.,1.)));   // el pico dice a qué distancia está el filo
  }
  // Motores embutidos y su boca.
  vec2 m=vec2(max(abs(q.x-.128)*.86+abs(q.z+.02)*.5,abs(q.z+.02))-.060*mix(1.,.76,smoothstep(-.50,-.72,q.y)),abs(q.y+.50)-.22);
  r=mejor(r,vec2(max(max(m.x,m.y),-max(length(vec2(q.x-.128,q.z+.02))-.036,q.y+.62)),4.));
  // Cristal de la cabina.
  r=mejor(r,vec2((length((q-vec3(0.,-.02,.085))*vec3(2.1,.50,1.7))-.080)*.50,3.));
  // Núcleo.
  r=mejor(r,vec2(length(q-vec3(0.,.38,.02))-.080,2.));
  return r;
}
vec3 wall(vec2 uv,vec2 m,float s,float t){
  float M=uMood,R=uFocus.z,A=uSize-R*.92;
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
      vec2 e=o-vec2(ex,ey);float r=R*.60;
      if(f<.55&&dot(e,e)<r*r*1.6){float tp;vec3 bi=bicho(e,r,h,t,tp);col=mix(col,bi,tp*M);}
      else if(f>=.55&&f<.88){
        float b=(f-.55)/.33,l=length(e)/R;vec2 de=e/max(length(e),1e-4);
        float chi=pow(noise(de*2.6+vec2(n*7.,l*1.2-b*2.)),3.)*3.4;
        float on=exp(-pow((l-1.9*sqrt(b))*5.,2.));
        col+=(mix(vec3(1.,.70,.38),uTint,b)*(on*(.22+chi)+.95*exp(-l*l*5.)*(1.-b)*(1.-b)))*(1.-b)*M;
      }
    }
    // Disparos de la nave: dos cañones, rayos cortos azul hielo.
    float yy=o.y-nave.y-R*.92;
    if(yy>0.&&M>.02){
      float fr=6.5,ve=1.7,fase=fract(yy*fr/ve-t*fr),sal=t-yy/ve,x0=uFocus.x+ruta(sal)*A;
      float bx=min(abs(o.x-x0-R*.105),abs(o.x-x0+R*.105));
      float lar=smoothstep(.0,.10,fase)*smoothstep(.40,.26,fase),rafa=smoothstep(.10,.30,sin(sal*1.75)+.65);
      col+=(vec3(.62,.86,1.)*exp(-bx*bx*160000.)*1.25+vec3(.16,.46,1.)*exp(-bx*150.)*.55)*lar*rafa*M*smoothstep(0.,.05,yy)*smoothstep(.62,.40,yy);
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
    // Estelas: siguen el camino que hizo la nave, así que se curvan al esquivar.
    float ro=clamp(dx*.50,-.62,.62);vec2 p=d/R;
    float fy=-.62-p.y;
    if(fy>-.2&&fy<4.2){
      float ff=max(fy,0.),lg=mix(.70,2.1,M)*(1.+.08*sin(t*31.)+.10*noise(vec2(t*13.,2.)));
      float cur=(ruta(t-ff*.09)-rx)*A/R,ax=abs(p.x-cur)-.128*cos(ro);
      float an=.062*(1.-.60*min(ff/lg,1.))+.010*(noise(vec2(p.x*8.,ff*4.+t*9.))-.5);
      float cono=exp(-ax*ax/(an*an))*smoothstep(lg,0.,ff)*smoothstep(-.14,.0,fy);
      col+=mix(vec3(.10,.34,1.),vec3(.84,.95,1.),cono*cono*.85)*cono*(.74+.26*sin(ff*17.-t*24.))*mix(.95,1.45,M);
      col+=vec3(.10,.28,1.)*.36*exp(-abs(ax)*6.)*exp(-ff*1.5)*smoothstep(-.2,.1,fy)*mix(.7,1.,M);
    }
    // Cintas de luz en las puntas de las cuchillas.
    float cy=-.42-p.y;
    if(M>.05&&cy>0.&&cy<3.4){
      float cur=(ruta(t-cy*.09)-rx)*A/R,ax=abs(p.x-cur)-.90;
      col+=a3*exp(-ax*ax*2600.)*exp(-cy*1.25)*smoothstep(0.,.25,cy)*.85*M;
    }
    // La nave: rayos contra el volumen, sólo en su recuadro.
    if(abs(p.x)<1.14&&p.y<1.08&&p.y>-1.12){
      float aa=.7/(uRes.y*R),cr=cos(ro),sr=sin(ro),ti2=.50+.05*sin(t*.8),ca=cos(ti2),sa=sin(ti2);
      vec2 nu=p-vec2(.02*sr,.38*ca+.02*sa);float lat=.85+.15*sin(t*mix(1.6,5.,M));
      vec3 frio=mix(vec3(.30,.52,1.),vec3(.46,.86,1.),M);
      // Resplandor del núcleo detrás y alrededor.
      col+=frio*exp(-dot(nu,nu)*16.)*.55*lat;
      vec3 fon=col,sum=vec3(0.);
      for(int j=0;j<4;j++){
      vec2 pj=p+(j==0?vec2(.125,.375):j==1?vec2(-.375,.125):j==2?vec2(.375,-.125):vec2(-.125,-.375))/(uRes.y*R);col=fon;
      vec3 ob=vec3(pj.x,pj.y*ca,pj.y*sa),di=vec3(0.,sa,-ca);
      ob-=di*.85;
      ob.xz=vec2(ob.x*cr-ob.z*sr,ob.z*cr+ob.x*sr);di.xz=vec2(di.x*cr-di.z*sr,di.z*cr+di.x*sr);
      float z=0.,zm=0.,mi=1.;vec2 h=vec2(1.,0.);
      for(int i=0;i<64;i++){h=nave3(ob+di*z,M);if(h.x<mi){mi=h.x;zm=z;}if(h.x<.0012||z>1.9)break;z+=h.x*.92;}
      float tapa=smoothstep(aa,aa*.15,mi);
      if(tapa>0.){
        vec3 P=ob+di*zm;h=nave3(P,M);vec2 e=vec2(.0035,-.0035);
        vec3 n=normalize(e.xyy*nave3(P+e.xyy,M).x+e.yyx*nave3(P+e.yyx,M).x+e.yxy*nave3(P+e.yxy,M).x+e.xxx*nave3(P+e.xxx,M).x);
        vec3 q=vec3(abs(P.x),P.yz),re=reflect(di,n),l=normalize(vec3(-.55,.35,.78));
        float df=max(dot(n,l),0.),fz=pow(1.-max(dot(n,-di),0.),3.),es=pow(max(dot(re,l),0.),42.);
        float oc=clamp(.35+nave3(P+n*.07,M).x/.07*.65,0.,1.);
        // Reflejo: banda de cielo clara arriba, nebulosa a los lados.
        vec3 ci=mix(a1*1.4,a3*.75,smoothstep(-.3,.6,re.x+.4*noise(re.xy*5.+t*.12)))*.55+vec3(.92,.94,1.05)*smoothstep(.62,.86,re.z+.22*re.y)*.75;
        vec3 me;
        if(h.y<.5){   // blindaje de nácar con juntas
          float ju=min(abs(q.y+.06-.50*q.x),min(abs(q.y+.40+.45*q.x),abs(q.y-.56+.3*q.x)));
          float pl=hash(floor(vec2(q.x*10.,q.y*5.+q.x*4.)));
          float claro=smoothstep(.50,.56,n.x*sign(P.x)*.7+n.z*.55+.10*n.y)*step(.052,q.x);   // caras de nácar y caras de grafito
          vec3 ba=mix(vec3(.060,.056,.110)+.035*pl,vec3(1.02,.98,1.04)*(.86+.14*pl),claro);
          me=ba*(.14+1.45*df*df+.12*df)*mix(.25,1.,smoothstep(.003,.009,ju))+ci*mix(.55,.28,claro)+es*1.2;
          float pu=smoothstep(.690,.700,q.y+.3*q.x);   // puntas de la garra: la misma pintura viva
          if(pu>0.){vec3 tg=tinta(P.xy*3.+9.,t*.16);me=mix(me,(mix(vec3(.05,.03,.12),a2*1.5,smoothstep(.36,.60,tg.x))+a3*1.1*smoothstep(.70,.96,tg.y))*(.35+1.1*df)+ci*.35+es,pu);}
          me+=a3*1.5*exp(-pow((q.y-.60+.3*q.x)*70.,2.));
          float ne=exp(-pow((q.x-.022)*150.,2.))*step(q.y,-.16)*step(-.86,q.y);
          me+=frio*ne*(.35+1.5*pow(.5+.5*sin(q.y*9.+t*mix(2.5,9.,M)),6.));
        }else if(h.y<1.5){   // cuchillas: pintura Orion viva bajo barniz
          vec3 tn=tinta(P.xy*2.1+vec2(4.+3.*step(0.,P.x),0.),t*.16);
          float man2=smoothstep(mix(.26,.34,M),mix(.48,.56,M),tn.x),ve=smoothstep(.72,.98,tn.y);
          me=mix(vec3(.030,.026,.075),a2*mix(1.6,1.25,M),man2)+a3*ve*1.05*smoothstep(.36,.56,tn.x);
          me=me*(.42+1.0*df)+ci*.22+es*.30;
          float bo=(h.y-1.)*2.5;   // filo de plata y raíz de grafito
          vec3 pl=vec3(.90,.90,1.05)*(.22+.95*df)+ci*.4;
          me=mix(me,pl,smoothstep(.74,.80,bo));me*=1.-.75*exp(-pow((bo-.72)*26.,2.));
          me=mix(me,vec3(.055,.05,.10)*(.5+df)+ci*.35,smoothstep(.30,.27,q.x+.10*q.y)*(1.-smoothstep(.74,.80,bo)));
        }else if(h.y<2.5){   // núcleo: una estrella contenida
          float gr=noise(P.xy*16.+vec2(0.,-t*2.2))*.6+noise(P.xy*34.+vec2(t*1.7,0.))*.4;
          float bo=max(dot(n,-di),0.);me=mix(vec3(.06,.20,.95),mix(frio,vec3(1.),smoothstep(.45,.95,bo+.55*(gr-.5))),smoothstep(.05,.75,bo+.7*(gr-.5)))*1.5*lat;
        }else if(h.y<3.5){
          me=vec3(.012,.018,.050)+ci*.85+es*1.6+frio*fz*.7;
        }else{
          me=vec3(.17,.17,.25)*(.25+df)*(.7+.3*step(.5,fract(q.y*22.)))+ci*.35+es*.6;
          me+=vec3(.42,.72,1.)*1.7*smoothstep(-.60,-.68,q.y)*smoothstep(.052,.030,length(vec2(q.x-.128,q.z+.02)));
        }
        if(h.y<1.5||h.y>2.5){
          // El núcleo baña lo que tiene cerca; canto encendido con la nebulosa.
          vec3 ln=vec3(0.,.38,.02)-q;float dl=dot(ln,ln);
          me=me*mix(.45,1.,oc)+frio*(.25+max(dot(n,normalize(vec3(ln.x*sign(P.x),ln.yz))),0.))*.085/(dl+.045)*lat*.55;
          me+=mix(a3,vec3(1.,.72,.62),M*.5)*fz*.34;
        }
        col=mix(col,me,tapa);
      }
      sum+=col*.25;
      if(mi>.06&&j==0){sum=col;break;}   // lejos del casco basta un rayo
      }
      col=sum;
      // Destello del núcleo por encima.
      col+=frio*(exp(-dot(nu,nu)*70.)*.30+.20*exp(-abs(nu.y)*52.)*exp(-abs(nu.x)*5.))*lat;
    }
  }
  return col/(1.+.66*dot(col,vec3(.3,.5,.2)));
}
