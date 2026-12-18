# Atlas de 1024x1024 para cada libro: tapa, contratapa, lomo, cantos de las hojas, cuero liso, papel
import math, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops
G='/usr/share/texmf/fonts/opentype/public/tex-gyre/'
BOLD=G+'texgyrebonum-bold.otf'; ITAL=G+'texgyrepagella-italic.otf'; REG=G+'texgyrepagella-regular.otf'
ORO=(214,178,96); M=255; ORO2=(150,112,48)
R={'front':(0,0,384,576),'back':(384,0,768,576),'spine':(768,0,896,576),'fore':(896,0,1024,576),
   'top':(0,576,384,704),'cuero':(384,576,512,704),'papel':(512,576,768,960),'guarda':(768,576,1024,960)}
def cuero(w,h,base,seed):
    random.seed(seed)
    im=Image.new('RGB',(w,h),base)
    n=Image.effect_noise((w,h),40).convert('L').filter(ImageFilter.GaussianBlur(2.2))
    n2=Image.effect_noise((w//8+1,h//8+1),60).convert('L').resize((w,h),Image.BICUBIC)
    m=ImageChops.add(n,n2,2.0,-128)
    osc=Image.new('RGB',(w,h),tuple(int(c*0.72) for c in base)); cla=Image.new('RGB',(w,h),tuple(min(255,int(c*1.12)) for c in base))
    im=Image.composite(cla,osc,m)
    # bordes gastados (mas oscuros)
    v=Image.new('L',(w,h),0); d=ImageDraw.Draw(v)
    for i in range(14): d.rectangle([i,i,w-1-i,h-1-i],outline=int(150*(1-i/14)))
    im=Image.composite(Image.new('RGB',(w,h),tuple(int(c*0.5) for c in base)),im,v.filter(ImageFilter.GaussianBlur(3)))
    return im
def texto(d,xy,t,f,ancla='mm',sombra=True):
    if sombra: d.text((xy[0]+2,xy[1]+2),t,font=f,fill=(30,18,10),anchor=ancla)
    d.text(xy,t,font=f,fill=ORO,anchor=ancla)
def ajusta(d,t,fuente,maxw,tam):
    while tam>10:
        f=ImageFont.truetype(fuente,tam)
        if d.textlength(t,font=f)<=maxw: return f
        tam-=2
    return ImageFont.truetype(fuente,tam)
def marco(d,w,h):
    for a,g in ((22,3),(32,1)):
        d.rectangle([a,a,w-1-a,h-1-a],outline=ORO,width=g)
    for x,y in ((22,22),(w-23,22),(22,h-23),(w-23,h-23)):
        d.ellipse([x-6,y-6,x+6,y+6],outline=ORO,width=2); d.ellipse([x-2,y-2,x+2,y+2],fill=ORO)
def ancla(d,cx,cy,s):
    L=M; g=max(3,int(s*0.06))
    d.ellipse([cx-s*.12,cy-s*.62,cx+s*.12,cy-s*.38],outline=L,width=g)
    d.line([cx,cy-s*.38,cx,cy+s*.5],fill=L,width=g); d.line([cx-s*.3,cy-s*.22,cx+s*.3,cy-s*.22],fill=L,width=g)
    d.arc([cx-s*.5,cy-s*.05,cx+s*.5,cy+s*.55],20,160,fill=L,width=g)
    for sx in (-1,1):
        x=cx+sx*s*.47; y=cy+s*.32
        d.polygon([(x,y-s*.16),(x-sx*s*.02,y+s*.04),(x+sx*s*.14,y+s*.02)],fill=L)
def media_luna(d,cx,cy,s,fondo=0):
    d.ellipse([cx-s*.45,cy-s*.45,cx+s*.45,cy+s*.45],fill=M)
    d.ellipse([cx-s*.28,cy-s*.52,cx+s*.56,cy+s*.32],fill=0)
    px,py,r=cx+s*.2,cy-s*.05,s*.13; pts=[]
    for i in range(10):
        a=-math.pi/2+i*math.pi/5; rr=r if i%2==0 else r*.42
        pts.append((px+rr*math.cos(a),py+rr*math.sin(a)))
    d.polygon(pts,fill=M)
def tinaja(d,cx,cy,s):
    # tinaja de aceite grande (donde se esconden los ladrones): silueta llena, boca ancha con borde, sin asas
    perfil=[(.20,-.50),(.20,-.44),(.15,-.41),(.17,-.36),(.30,-.27),(.37,-.12),(.37,.06),(.31,.24),(.21,.38),(.13,.46),(.14,.50)]
    for _ in range(3):   # suavizar (Chaikin), dejando fijos los extremos
        nuevo=[perfil[0]]
        for (x0,y0),(x1,y1) in zip(perfil,perfil[1:]): nuevo+= [(x0*.75+x1*.25,y0*.75+y1*.25),(x0*.25+x1*.75,y0*.25+y1*.75)]
        perfil=nuevo+[perfil[-1]]
    pts=[(cx+x*s,cy+y*s) for x,y in perfil]+[(cx-x*s,cy+y*s) for x,y in reversed(perfil)]
    d.polygon(pts,fill=M)
    g=max(3,int(s*0.035))
    for k,a in ((-.14,.34),(.12,.355)):   # bandas grabadas
        d.line([cx-a*s,cy+k*s,cx+a*s,cy+k*s],fill=0,width=g)
    d.line([cx-.15*s,cy-.43*s,cx+.15*s,cy-.43*s],fill=0,width=2)   # el borde de la boca
def sello(d,cx,cy,s,fondo=0):
    a=s*.42; b=a*.8; g=max(3,int(s*.05))
    d.rectangle([cx-a,cy-a,cx+a,cy+a],fill=M); d.rectangle([cx-b,cy-b,cx+b,cy+b],fill=0)
    for k in (-.45,0,.45):
        d.line([cx-b,cy+k*b,cx+b,cy+k*b],fill=M,width=g); d.line([cx+k*b,cy-b,cx+k*b,cy+b],fill=M,width=g)
    d.rectangle([cx-b*.22,cy-b*.22,cx+b*.22,cy+b*.22],fill=0,outline=M,width=g)
def hojas(w,h,vertical):
    im=Image.new('RGB',(w,h),(232,222,196)); d=ImageDraw.Draw(im); random.seed(w*h)
    n=w if vertical else h
    for i in range(0,n,2):
        c=random.randint(190,225); col=(c,int(c*.95),int(c*.82))
        if vertical: d.line([i,0,i,h],fill=col)
        else: d.line([0,i,w,i],fill=col)
    return im.filter(ImageFilter.GaussianBlur(0.6))
def papel(w,h,tinte=(238,228,204)):
    im=Image.new('RGB',(w,h),tinte)
    n=Image.effect_noise((w,h),18).convert('L').filter(ImageFilter.GaussianBlur(1.2))
    return Image.composite(Image.new('RGB',(w,h),tuple(c-14 for c in tinte)),im,n.point(lambda v:max(0,v-120)))
def atlas(clave,titulo,autor,anio,corto,base,emblema):
    A=Image.new('RGB',(1024,1024),base)
    def caja(k): x0,y0,x1,y1=R[k]; return x0,y0,x1-x0,y1-y0
    # tapa
    x,y,w,h=caja('front'); t=cuero(w,h,base,1); d=ImageDraw.Draw(t); marco(d,w,h)
    if not titulo:
        yy=h-72; d.line([w/2-40,yy,w/2-12,yy],fill=ORO,width=2); d.line([w/2+12,yy,w/2+40,yy],fill=ORO,width=2)
        d.polygon([(w/2,yy-6),(w/2+6,yy),(w/2,yy+6),(w/2-6,yy)],fill=ORO)
        A.paste(t,(x,y)); return atlas_resto(A,clave,titulo,corto,base)
    lin=titulo.split('\n'); f=None
    for l in lin:
        ff=ajusta(d,l,BOLD,w-90,54); f=ff if f is None or ff.size<f.size else f
    y0=150-(len(lin)-1)*f.size*0.55
    for i,l in enumerate(lin): texto(d,(w/2,y0+i*f.size*1.08),l,f)
    yl=y0+(len(lin)-1)*f.size*1.08+f.size*0.8; d.line([w/2-60,yl,w/2+60,yl],fill=ORO,width=2)
    mk=Image.new('L',(w,h),0); emblema(ImageDraw.Draw(mk),w/2,h*0.6,150)
    t.paste(Image.new('RGB',(w,h),(30,18,10)),(2,2),mk); t.paste(Image.new('RGB',(w,h),ORO),(0,0),mk)
    fa=ajusta(d,autor,BOLD,w-90,22); texto(d,(w/2,h-108),autor,fa)
    # sin fecha (en Sailwind no hay anos reales): un rombo pequeno de adorno
    yy=h-72; d.line([w/2-40,yy,w/2-12,yy],fill=ORO,width=2); d.line([w/2+12,yy,w/2+40,yy],fill=ORO,width=2)
    d.polygon([(w/2,yy-6),(w/2+6,yy),(w/2,yy+6),(w/2-6,yy)],fill=ORO)
    A.paste(t,(x,y))
    return atlas_resto(A,clave,titulo,corto,base)
def atlas_resto(A,clave,titulo,corto,base):
    def caja(k): x0,y0,x1,y1=R[k]; return x0,y0,x1-x0,y1-y0
    # contratapa: solo marco y un adorno pequeno
    x,y,w,h=caja('back'); t=cuero(w,h,base,2); d=ImageDraw.Draw(t); marco(d,w,h)
    d.ellipse([w/2-8,h/2-8,w/2+8,h/2+8],outline=ORO,width=2); A.paste(t,(x,y))
    # lomo (texto de abajo arriba, como los libros ingleses es de arriba abajo)
    x,y,w,h=caja('spine'); t=cuero(w,h,base,3); d=ImageDraw.Draw(t)
    for yy in (34,46,h-47,h-35): d.line([10,yy,w-10,yy],fill=ORO,width=3)
    if not titulo:
        A.paste(t,(x,y)); return atlas_fin(A,clave,base)
    tit=titulo.replace('\n',' ')
    tmp=Image.new('RGBA',(h-150,w),(0,0,0,0)); dt=ImageDraw.Draw(tmp)
    ft=ajusta(dt,tit,BOLD,h-170,int(w*0.42))
    dt.text((tmp.width/2+2,w/2+2),tit,font=ft,fill=(30,18,10),anchor='mm'); dt.text((tmp.width/2,w/2),tit,font=ft,fill=ORO,anchor='mm')
    tmp=tmp.rotate(-90,expand=True); t.paste(tmp,(0,70),tmp)
    texto(d,(w/2,h-80),corto,ImageFont.truetype(BOLD,18))
    A.paste(t,(x,y))
    return atlas_fin(A,clave,base)
def metal(w,h):
    # laton gastado: degradado suave, rayitas y manchas
    im=Image.new('RGB',(w,h)); d=ImageDraw.Draw(im)
    for y in range(h):
        k=.80+.20*math.sin(math.pi*(y/h*1.2+.1)); d.line([0,y,w,y],fill=(int(206*k),int(162*k),int(84*k)))
    n=Image.effect_noise((w,h),46).convert('L').filter(ImageFilter.GaussianBlur(1.4))
    return Image.composite(Image.new('RGB',(w,h),(112,78,34)),im,n.point(lambda v:max(0,min(150,(v-128)*5))))
def laton(A):
    # cantoneras de laton en la tapa y la contratapa, con remaches, y un trozo liso para cierres y nervios
    A.paste(metal(128,128),(0,704))
    for k in ('front','back'):
        x0,y0,x1,y1=R[k]; w,h=x1-x0,y1-y0; t=A.crop((x0,y0,x1,y1)); m=metal(w,h); L=92
        for cx,cy,sx,sy in ((0,0,1,1),(w,0,-1,1),(0,h,1,-1),(w,h,-1,-1)):
            # triangulo con el borde de dentro en curva
            borde=[(cx+sx*(L*(1-u)+26*4*u*(1-u)*.35),cy+sy*(L*u+26*4*u*(1-u)*.35)) for u in [i/16 for i in range(17)]]
            mk=Image.new('L',(w,h),0); ImageDraw.Draw(mk).polygon([(cx,cy)]+borde,fill=255)
            som=mk.filter(ImageFilter.GaussianBlur(4)).point(lambda v:int(v*.75)); t.paste((8,8,14),(0,0),som)
            t.paste(m,(0,0),mk); d=ImageDraw.Draw(t)
            d.line(borde,fill=(96,66,28),width=4); d.line([(px-sx*3,py-sy*3) for px,py in borde],fill=(246,212,138),width=2)
            for a,b in ((17,17),(62,15),(15,62)):
                px,py=cx+sx*a,cy+sy*b
                d.ellipse([px-5,py-5,px+6,py+6],fill=(84,56,24)); d.ellipse([px-5,py-5,px+4,py+4],fill=(222,180,100)); d.ellipse([px-3,py-3,px,py],fill=(255,236,180))
        A.paste(t,(x0,y0))
def atlas_fin(A,clave,base):
    def caja(k): x0,y0,x1,y1=R[k]; return x0,y0,x1-x0,y1-y0
    x,y,w,h=caja('fore'); A.paste(hojas(w,h,True),(x,y))
    x,y,w,h=caja('top'); A.paste(hojas(w,h,False),(x,y))
    x,y,w,h=caja('cuero'); A.paste(cuero(w,h,base,4).filter(ImageFilter.GaussianBlur(1)).crop((16,16,w-16,h-16)).resize((w,h)),(x,y))
    x,y,w,h=caja('papel'); A.paste(papel(w,h),(x,y))
    x,y,w,h=caja('guarda'); g=papel(w,h,(214,196,160)); A.paste(g,(x,y))
    if clave=='logbook': laton(A)
    A.save('libro_%s.jpg'%clave,quality=88)
    return A
def rosa(d,cx,cy,s):
    # rosa de los vientos: dos anillos, cuatro puntas largas y cuatro cortas, mitad llenas y mitad huecas
    g=max(2,int(s*.02))
    for r in (.40,.36): d.ellipse([cx-s*r,cy-s*r,cx+s*r,cy+s*r],outline=M,width=g)
    for largo,ancho,giro in ((.36,.075,45),(.58,.10,0)):
        for k in range(4):
            a=math.radians(giro+90*k); c,n=math.cos(a),math.sin(a)
            punta=(cx+largo*s*c,cy+largo*s*n)
            for lado in (1,-1):
                b=a+lado*math.radians(45); lat=(cx+ancho*1.3*s*math.cos(b),cy+ancho*1.3*s*math.sin(b))
                d.polygon([punta,lat,(cx,cy)],fill=M if lado>0 else 0,outline=M)
L=[('treasure_island',"TREASURE\nISLAND","ROBERT LOUIS STEVENSON","1883","R.L.S.",(122,26,22),ancla),
   ('forty_thieves',"ALI BABA\nAND THE\nFORTY THIEVES","ANDREW LANG, ED.","1889","LANG",(70,30,78),tinaja),
   ('sindbad',"THE SEVEN\nVOYAGES OF\nSINDBAD","ANDREW LANG, ED.","1898","LANG",(18,96,98),media_luna),
   ('blank','','','','',(92,58,34),None),
   ('logbook',"SHIP'S\nLOG",'','','',(34,46,72),rosa),
   ('art_of_war',"THE ART\nOF WAR","SUN TZU · LIONEL GILES","1910","GILES",(28,72,40),sello)]
for clave,ti,au,an,co,base,em in L:
    atlas(clave,ti,au,an,co,base,em)
# hoja de muestra
m=Image.new('RGB',(5*400,600),(40,40,40))
for i,(c,*_) in enumerate([x for x in L if x[0]!='blank']):
    a=Image.open('libro_%s.jpg'%c); m.paste(a.crop((0,0,384,576)),(i*400+8,12))
m.save('muestra.png'); print('ok')
