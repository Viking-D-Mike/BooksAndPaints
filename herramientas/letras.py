# Dibuja todas las letras de La Belle Aurore en dos imagenes (42 y 72 puntos) y apunta donde esta cada una (.txt)
from PIL import Image, ImageDraw, ImageFont
from fontTools.ttLib import TTFont
import math, unicodedata
import numpy as np
def trazo(d,p,g0,g1,k):
    # un trazo de pluma: curva de 4 puntos, con el grosor cambiando de g0 a g1 y las puntas redondas
    n=160
    for i in range(n+1):
        u=i/n; a,b,c,e=(1-u)**3,3*u*(1-u)**2,3*u*u*(1-u),u**3
        x=sum(w*q[0] for w,q in zip((a,b,c,e),p))*k; y=sum(w*q[1] for w,q in zip((a,b,c,e),p))*k; r=(g0+(g1-g0)*u)/2*k
        d.ellipse([x-r,y-r,x+r,y+r],fill=255)
# Mayusculas redibujadas: las de la fuente llevan lazos que no se reconocen o se enredan al ponerlas seguidas.
# Cada trazo: 4 puntos de la curva (letra derecha, 110 puntos de alto; luego se inclina) y el grosor al empezar y al acabar.
def recta(a,b,c=0):   # casi recta, con una pizca de curva
    dx,dy=b[0]-a[0],b[1]-a[1]; return (a,(a[0]+dx*.33-dy*c,a[1]+dy*.33+dx*c),(a[0]+dx*.67-dy*c,a[1]+dy*.67+dx*c),b)
MAYUS={
 'A':([(recta((0,1),(28,-71),.03),5.2,6.2),(recta((28,-71),(47,1),-.03),6.4,6.6),(recta((8,-24),(45,-28),.03),5.4,4.4)],62),
 'D':([(recta((9,-68),(6,-1),.02),6.4,6.6),(((0,-66),(50,-82),(66,-6),(0,0)),5.0,6.2)],64),
 'F':([(recta((9,-67),(5,1),.02),6.4,6.6),(recta((2,-66),(47,-73),.05),5.0,6.2),(recta((7,-36),(36,-40),.04),5.0,4.6)],50),
 'G':([(((49,-60),(40,-80),(2,-72),(3,-31)),6.2,6.0),(((3,-31),(4,9),(45,6),(47,-27)),6.0,6.4),(recta((27,-27),(55,-30),.03),5.0,4.8)],66),
 'H':([(recta((6,-70),(3,1),.02),6.2,6.6),(recta((45,-72),(42,1),-.02),6.4,6.4),(recta((4,-34),(45,-38),.03),5.2,5.0)],62),
 'I':([(recta((18,-69),(18,-3),.02),6.4,6.8),(((0,-63),(8,-69),(22,-70),(36,-73)),4.6,6.2),(((1,-1),(9,-5),(22,-2),(36,-5)),6.0,4.2)],56),
 'L':([(recta((9,-71),(5,-3),.03),6.2,6.6),(((5,-3),(18,-1),(30,2),(44,-6)),6.6,4.6)],52),
 'M':([(recta((1,1),(8,-69),-.02),5.6,6.2),(recta((8,-69),(28,-17),.02),6.4,6.0),(recta((28,-17),(52,-71),.02),5.6,6.2),(recta((52,-71),(53,1),-.02),6.4,6.6)],72),
 'O':([(((30,-72),(-8,-72),(-6,2),(26,1)),5.8,6.4),(((26,1),(62,0),(62,-76),(28,-71)),6.4,5.4)],62),
 'P':([(recta((9,-68),(5,1),.02),6.4,6.6),(((1,-66),(56,-84),(58,-28),(8,-31)),5.0,5.4)],52),
 'Y':([(((3,-71),(6,-52),(12,-38),(25,-33)),5.8,5.6),(((50,-73),(40,-45),(26,-28),(21,2)),5.8,6.8)],54),
 'J':([(((37,-71),(38,-30),(38,4),(17,2)),6.2,6.6),(((17,2),(8,1),(3,-6),(2,-15)),6.4,4.6),(recta((19,-68),(54,-72),.04),4.8,5.8)],62),
 'U':([(((4,-70),(-1,-22),(-2,2),(21,1)),6.2,6.6),(((21,1),(44,0),(46,-34),(47,-72)),6.4,5.8)],69),
 'V':([(recta((3,-71),(21,0),.04),6.0,6.6),(recta((21,0),(50,-73),.05),6.4,5.2)],62),
 'W':([(recta((3,-71),(13,0),.03),6.0,6.6),(recta((13,0),(35,-52),.03),6.2,5.4),(recta((35,-52),(43,0),.03),5.8,6.6),(recta((43,0),(71,-73),.04),6.4,5.2)],82),
 'X':([(recta((5,-70),(44,1),.04),6.0,6.6),(recta((50,-72),(0,1),.03),5.4,6.2)],62),
 'Z':([(recta((5,-66),(47,-70),.04),5.0,6.2),(recta((47,-70),(2,-2),.02),6.2,6.4),(recta((2,-2),(47,-4),-.04),6.4,4.8)],58),
 'N':([(recta((3,1),(7,-69),-.02),5.6,6.2),(recta((7,-69),(40,0),.03),6.4,6.4),(recta((40,0),(45,-73),.02),5.8,5.6)],60)}
def mayuscula(f,T,ch,base):
    S=4; k=T/110*S; w,h=int(105*k),int(100*k); ox,oy=14*k,86*k
    trazos,av=MAYUS[base]; im=Image.new('L',(w+w%S,h+h%S),0); d=ImageDraw.Draw(im)
    for p,g0,g1 in trazos: trazo(d,[((x-y*.27)+ox/k,y+oy/k) for x,y in p],g0,g1,k)
    im=im.resize((im.width//S,im.height//S),Image.LANCZOS); x0,y0=-round(ox/S),-round(oy/S)
    bb=im.getbbox(); im=im.crop(bb); x0+=bb[0]; y0+=bb[1]
    if ch!=base:   # la tilde, del signo original: lo que hay por encima de la letra
        # (se coge de la "o" minuscula, donde queda suelta)
        c2=unicodedata.normalize('NFC','o'+unicodedata.normalize('NFD',ch)[1:]); b0='o'
        if len(c2)>1 or f.getmask(c2).getbbox() is None: c2,b0=ch,base
        a=f.getbbox(c2,anchor='ls'); aw,ah=int(a[2]-a[0])+4,int(a[3]-a[1])+4
        o=Image.new('L',(aw,ah),0); ImageDraw.Draw(o).text((2-a[0],2-a[1]),c2,font=f,fill=255,anchor='ls')
        corte=int(round(f.getbbox(b0,anchor='ls')[1]-a[1]))+1
        while corte<ah-1 and np.asarray(o)[corte].max()>0 and corte<a[3]-a[1]-f.getbbox('o',anchor='ls')[3]-T*.28: corte+=1
        tl=o.crop((0,0,aw,max(1,corte))); b2=tl.getbbox()
        if b2:
            tl=tl.crop(b2); hueco=max(2,round(5*T/110)); sube=tl.height+hueco
            cx=round((av*.42+73*.27)*T/110-x0-tl.width/2); iz=max(0,-cx); N=Image.new('L',(max(im.width+iz,cx+iz+tl.width),im.height+sube),0)
            N.paste(im,(iz,sube)); N.paste(tl,(cx+iz,0),tl); im=N; x0-=iz; y0-=sube
    N=Image.new('L',(im.width+2,im.height+2),0); N.paste(im,(1,1))
    return N,x0-1,y0-1,av*T/110
def hacer(T,nombre):
    f=ImageFont.truetype('LaBelleAurore.ttf',T); W=1024 if T<60 else 2048
    cps=sorted(c for c in TTFont('LaBelleAurore.ttf').getBestCmap() if c>=32 and c not in (0xAD,))
    def glifo(ch):
        x0,y0,x1,y1=f.getbbox(ch,anchor='ls'); w,h=int(x1-x0),int(y1-y0)
        if w<=0 or h<=0: return None,0,0
        im=Image.new('L',(w+4,h+4),0); ImageDraw.Draw(im).text((2-x0,2-y0),ch,font=f,fill=255,anchor='ls'); return im,x0-2,y0-2
    A=Image.new('L',(W,2048),0); x=y=2; fila=0; L=[]
    for c in cps:
        ch=chr(c); im,ox,oy=glifo(ch); adv=f.getlength(ch)
        if c in (0xBF,0xA1):   # el de la fuente es pequeno y raro: el ? y el ! dados la vuelta, bajados un poco
            im,ox,oy=glifo('?' if c==0xBF else '!'); im=im.rotate(180); adv=f.getlength('?' if c==0xBF else '!'); ox=int(adv-im.width)//2; oy=-int(T*.48)
        nf=unicodedata.normalize('NFD',ch)
        if nf[0] in MAYUS and all(unicodedata.combining(q)==230 for q in nf[1:]): im,ox,oy,adv=mayuscula(f,T,ch,nf[0])   # (no las de cedilla o rabillo)
        if im is None: L.append((c,0,0,0,0,0,0,adv)); continue
        if x+im.width+2>W: x=2; y+=fila+2; fila=0
        A.paste(im,(x,y)); L.append((c,x,y,im.width,im.height,ox,oy,adv)); x+=im.width+2; fila=max(fila,im.height)
    H=(y+fila+2+3)//4*4; A=A.crop((0,0,W,H))
    Image.merge('RGBA',[Image.new('L',A.size,255)]*3+[A]).save(nombre+'.png')
    open(nombre+'.txt','w',newline='\n').write('%d %d\n'%(W,H)+''.join('%d %d %d %d %d %d %d %.2f\n'%l for l in L))
    print(len(L),H)
hacer(42,'letra_diario'); hacer(72,'letra_grande')
