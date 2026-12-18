# Dibuja las marcas de desgaste del cuaderno (cercos de taza, gotas, humedad, roturas, esquinas) en una sola imagen: marcas.png
import numpy as np
from PIL import Image
import cv2
R=np.random.RandomState(1717)
def ruido(h,w,esc,oct=4):
    s=np.zeros((h,w),np.float32); t=0
    for o in range(oct):
        e=max(2,esc/2**o); a=.55**o
        g=R.rand(int(h/e)+3,int(w/e)+3).astype(np.float32)
        s+=a*cv2.resize(g,None,fx=e,fy=e,interpolation=cv2.INTER_CUBIC)[:h,:w]; t+=a
    return s/t-.5
def polar(h,w,cx,cy):
    y,x=np.mgrid[0:h,0:w].astype(np.float32); return np.hypot(x-cx,y-cy),np.arctan2(y-cy,x-cx)
def onda(a,n=7,amp=1.):   # vuelta irregular que cierra bien
    s=0
    for k in range(1,n): s=s+amp/k*R.randn()*np.cos(k*a+R.rand()*6.28)
    return s
def suave(x,a,b): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def gota(al,cx,cy,r,f):
    d,a=polar(*al.shape,cx,cy); q=r*(1+.05*onda(a,5)); m=suave(-(d-q),-.8,.8)
    al[:]=np.maximum(al,m*f*(.55+.45*suave(d,q-max(2.5,r*.3),q)))
CAFE=(104,62,26); AGUA=(128,94,52); TINTA=(38,30,30)
A=np.zeros((1024,1024,4),np.uint8); A[...,:3]=CAFE
def pon(x,y,al,col):
    h,w=al.shape; A[y:y+h,x:x+w,:3]=col; A[y:y+h,x:x+w,3]=np.clip(al*255,0,255).astype(np.uint8)
def cerco(n,r,falta,doble):
    al=np.zeros((n,n),np.float32); d,a=polar(n,n,n/2,n/2); nn=ruido(n,n,26)
    for k in range(2 if doble else 1):
        ox=(R.rand()*8+5)*k; d2,a2=polar(n,n,n/2+ox,n/2-ox*.6); q=r+onda(a2,6,1.2)+nn*5
        g=3.2+2.4*onda(a2,4,.6); g=np.clip(g,1.6,7)
        borde=np.exp(-np.abs(d2-q)/g)*.55+np.exp(-((d2-q-2)/1.5)**2)*.35
        hueco=suave(np.cos(a2-falta-k)+nn*.9,-1.,.1) if k==0 else suave(np.cos(a2-falta-2.4)+nn,.2,.9)*.6
        al=np.maximum(al,borde*hueco)
    al=np.maximum(al,suave(-(d-r),0,4)*(.05+.07*np.clip(nn+.2,0,1)))
    return al*(.8+.6*nn)
pon(0,0,cerco(300,122,.7,False),CAFE); a=cerco(300,112,3.6,True)
for i in range(7):
    t=R.rand()*6.28; gota(a,150+np.cos(t)*R.uniform(124,142),150+np.sin(t)*R.uniform(124,142),R.uniform(1.5,5),.45)
pon(304,0,a,CAFE)
# humedad: mancha grande con el borde marcado, en dos mareas
h,w=300,380; al=np.zeros((h,w),np.float32); nn=ruido(h,w,60,5); y,x=np.mgrid[0:h,0:w].astype(np.float32)
for f,k in ((1,.34),(.68,.2)):
    q=1-np.hypot((x-w/2)/(w*.43*f),(y-h/2)/(h*.41*f))+nn*.75
    al+=suave(q,0,.03)*k*(.3+.9*np.exp(-np.clip(q,0,9)/.035))
borde=np.minimum.reduce([x,y,w-1-x,h-1-y]); pon(608,0,al*suave(borde,0,14),AGUA)
# salpicadura
n=240; al=np.zeros((n,n),np.float32); gota(al,110,120,17,.6); gota(al,127,108,9,.6)
for i in range(22):
    t=R.normal(-.6,.9); d=R.gamma(2.2,22)+18; r=np.clip(9*np.exp(-d/55)+R.rand()*1.6,1,8)
    px,py=110+np.cos(t)*d,120+np.sin(t)*d
    if 8<px<n-8 and 8<py<n-8: gota(al,px,py,r,.55)
pon(0,304,al*(.85+.5*ruido(n,n,14)),CAFE)
# gotitas de tinta
n=110; al=np.zeros((n,n),np.float32); gota(al,48,56,6.5,.85)
for i in range(6): gota(al,R.uniform(15,95),R.uniform(15,95),R.uniform(.9,2.4),.8)
pon(244,304,al,TINTA)
# mugre de los bordes (hoja entera, en pequeno)
h,w=280,190; y,x=np.mgrid[0:h,0:w].astype(np.float32); nn=ruido(h,w,34,5)
b=np.minimum.reduce([x*1.0,y,w-1-x,h-1-y]); al=np.exp(-np.clip(b+nn*16,0,99)/7.)*.42+np.clip(nn-.06,0,1)*.22
pon(360,304,al,(112,76,36))
# Roturas: dibujadas para el borde DERECHO. Por el roto se ve la hoja de debajo, en sombra, y queda un hilo claro de fibra
def roto(dist,nn):   # dist>0 = falta papel
    h,w=dist.shape; falta=suave(dist,-.7,.7)
    sombra=.17+.42*np.exp(-np.clip(dist,0,99)/4.5); fibra=suave(dist,-4.2-nn*5,-1.2)*(1-falta)
    al=falta*sombra+fibra*.62; col=np.zeros((h,w,3),np.float32); m=(fibra*.62/np.maximum(al,1e-4))[...,None]
    col=np.array([58,40,22],np.float32)*(1-m)+np.array([252,246,228],np.float32)*m
    return al,col
def rotura(h,prof,semilla):
    w=64; y=np.arange(h,dtype=np.float32); p=np.zeros(h,np.float32)
    for c,f,an in semilla:
        u=(y-c*h)/(an*h); p=np.maximum(p,f*prof*np.clip(1-np.abs(u)**1.4,0,1))
    r=ruido(h,8,18,5)[:,3]*13; pf=p+r*np.clip(p/9,0,1); x=np.mgrid[0:h,0:w][1].astype(np.float32)
    g=pf[:,None]; nn=ruido(h,w,7,3)
    al,col=roto(x-(w-g)+nn*3*np.clip(g/8,0,1),nn); al=al*suave(g,0.4,2.5); return al,col
def ponc(x,y,al,col):
    h,w=al.shape; A[y:y+h,x:x+w,:3]=np.clip(col,0,255); A[y:y+h,x:x+w,3]=np.clip(al*255,0,255)
ponc(560,304,*rotura(260,40,[(.3,.8,.2),(.55,1,.22),(.78,.4,.14)]))
ponc(630,304,*rotura(150,46,[(.5,1,.3),(.35,.5,.3)]))
ponc(700,304,*rotura(380,24,[(.15,.6,.12),(.4,1,.2),(.62,.5,.15),(.85,.8,.12)]))
# esquinas (la de ABAJO A LA DERECHA): que falta, y doblada
n=110; y,x=np.mgrid[0:n,0:n].astype(np.float32); nn=ruido(n,n,16,5)
ponc(770,304,*roto((x+y-(2*n-62))/1.414+nn*15,nn))
c=2*n-66; d=(x+y-c)/1.414; al,col=roto(d,nn*0)   # el hueco recto que deja el doblez
al=suave(d,-.7,.7)*(.2+.3*np.exp(-np.clip(d,0,99)/7)); col=np.full((n,n,3),(58,40,22),np.float32)
ponc(770,420,al,col)   # doblada, vista por detras (solo el hueco)
# por delante: el triangulo de papel doblado, algo mas claro, con su sombra
q=n-66.; dentro=np.minimum.reduce([-d,x-q,y-q]); t=suave(dentro,-.7,.7); som=np.exp(-np.clip(np.maximum(q-x,q-y),0,99)/5)*.34*(d<0)*suave(np.minimum(x,y),q-16,q-2)
luz=236-26*np.exp(-np.clip(-d,0,99)/5)+nn*14
al2=np.where(t>0.02,t*.9+(1-t)*som,np.where(d>=0,al,som)); col2=np.where((t>.5)[...,None],np.stack([luz,luz*.955,luz*.85],-1),col)
ponc(884,420,al2,col2)
Image.fromarray(A[:704]).save('marcas.png',optimize=True)
