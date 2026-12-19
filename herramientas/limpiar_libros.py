import zipfile,re,sys,os,io,posixpath
from PIL import Image
Image.MAX_IMAGE_PIXELS=None
TITULOS={'103':'Around the World in Eighty Days','1074':'The Sea-Wolf','1142':'Typhoon','11703':'The Swiss Family Robinson',
'1184':'The Count of Monte Cristo','1268':'The Mysterious Island','151':'The Rime of the Ancient Mariner','15411':'A Voyage to the South Sea',
'16':'Peter Pan','164':'Twenty Thousand Leagues Under the Sea','1727':'The Odyssey','1965':'Captain Blood','2055':'Two Years Before the Mast',
'2186':'Captains Courageous','2199':'The Iliad','2701':'Moby-Dick','308':'Three Men in a Boat','32338':'Toilers of the Sea','421':'Kidnapped',
'51060':'The Narrative of Arthur Gordon Pym','521':'Robinson Crusoe','525':'Youth','5658':'Lord Jim','6317':'Sailing Alone Around the World',
'646':'The Coral Island','6629':'Mr. Midshipman Easy','8106':"Captain Cook's Journal",'829':"Gulliver's Travels",'944':'The Voyage of the Beagle','996':'Don Quixote'}
PORTADA_BUENA={'103','1074','1184','16','2055','2701','308','421','6317','646','829','996'}
LADO=int(os.environ.get('LADO','900')); CAL=int(os.environ.get('CAL','70'))
src,dst=sys.argv[1],sys.argv[2]
num=re.search(r'pg(\d+)',os.path.basename(src)).group(1)
z=zipfile.ZipFile(src); files={n:z.read(n) for n in z.namelist()}
opfn=[n for n in files if n.endswith('.opf')][0]; base=posixpath.dirname(opfn)
opf=files[opfn].decode('utf8')
# titulo
opf=re.sub(r'<dc:title[^>]*>[^<]*</dc:title>','<dc:title>'+TITULOS[num].replace("&","&amp;")+'</dc:title>',opf,count=1)
quitar=set()
# portada generica fuera
if num not in PORTADA_BUENA:
    m=re.search(r'<item [^>]*properties="cover-image"[^>]*/>',opf)
    if m:
        href=re.search(r'href="([^"]+)"',m.group(0)).group(1); quitar.add(posixpath.join(base,href)); opf=opf.replace(m.group(0),'')
    m=re.search(r'<item [^>]*id="coverpage-wrapper"[^>]*/>',opf)
    if m:
        href=re.search(r'href="([^"]+)"',m.group(0)).group(1); quitar.add(posixpath.join(base,href)); opf=opf.replace(m.group(0),'')
    opf=re.sub(r'<itemref idref="coverpage-wrapper"[^>]*/>','',opf); opf=re.sub(r'<meta name="cover"[^>]*/>','',opf)
# cabecera y licencia de Project Gutenberg fuera
for n in list(files):
    if n.endswith('.xhtml') and 'toc' not in n and n not in quitar:
        h=files[n].decode('utf8')
        h2=re.sub(r'<header class="pg-boilerplate.*?</header>','',h,flags=re.S)
        h2=re.sub(r'<footer class="pg-boilerplate.*?</footer>','',h2,flags=re.S)
        h2=re.sub(r'<section class="pg-boilerplate.*?</section>','',h2,flags=re.S)
        h2=re.sub(r'<div[^>]*id="pg-(start|end)-separator".*?</div>','',h2,flags=re.S)
        if h2!=h:
            files[n]=h2.encode('utf8')
            body=re.sub(r'<[^>]+>','',re.search(r'<body.*?</body>',h2,re.S).group(0) if '<body' in h2 else h2).strip()
            if len(body)<20 and not re.search(r'<img|<image',h2):   # pagina que queda vacia: fuera
                quitar.add(n); href=posixpath.relpath(n,base)
                m=re.search(r'<item [^>]*href="'+re.escape(href)+'"[^>]*/>',opf)
                if m:
                    iid=re.search(r'id="([^"]+)"',m.group(0)).group(1); opf=opf.replace(m.group(0),'')
                    opf=re.sub(r'<itemref idref="'+re.escape(iid)+'"[^>]*/>','',opf)
# libros enormes: solo texto (y su portada)
if os.environ.get('SIN_IMAGENES')=='1':
    cov=re.search(r'<item [^>]*properties="cover-image"[^>]*/>',opf); covh=re.search(r'href="([^"]+)"',cov.group(0)).group(1) if cov else None
    for n in list(files):
        if re.search(r'\.(xhtml|html|htm)$',n) and n not in quitar and 'wrap0000' not in n:
            t=files[n].decode('utf8'); t2=re.sub(r'<img\b[^>]*>','',t)
            if t2!=t: files[n]=t2.encode('utf8')
        if re.search(r'\.(jpe?g|png|gif)$',n,re.I) and (covh is None or not n.endswith(covh)):
            quitar.add(n); href=posixpath.relpath(n,base)
            opf=re.sub(r'<item [^>]*href="'+re.escape(href)+'"[^>]*/>','',opf)
# iconos diminutos (p. ej. la lupa "enlarge" de 18x14): en el juego salian a pagina entera y borrosos. Fuera.
for n in list(files):
    if n in quitar or not re.search(r'\.(jpe?g|png|gif)$',n,re.I): continue
    try:
        im=Image.open(io.BytesIO(files[n]))
        if max(im.size)<64:
            quitar.add(n); bn=re.escape(posixpath.basename(n))
            for m in list(files):
                if re.search(r'\.(xhtml|html|htm)$',m):
                    t=files[m].decode('utf8'); t2=re.sub(r'<img\b[^>]*'+bn+r'[^>]*>','',t)
                    if t2!=t: files[m]=t2.encode('utf8')
            opf=re.sub(r'<item [^>]*href="[^"]*'+bn+r'"[^>]*/>','',opf)
    except Exception: pass
# imagenes mas pequenas
renombres={}
for n in list(files):
    if n in quitar or not re.search(r'\.(jpe?g|png|gif)$',n,re.I): continue
    try: im=Image.open(io.BytesIO(files[n])); im.load()
    except Exception as e: print('  imagen rara',n,e); continue
    w,h=im.size; esc=min(1.0,LADO/max(w,h))
    if esc<1: im=im.resize((max(1,int(w*esc)),max(1,int(h*esc))),Image.LANCZOS)
    if im.mode not in('L','LA') and not ('transparency' in im.info or im.mode=='RGBA'):
        from PIL import ImageStat
        hsv=im.convert('RGB').resize((64,64)).convert('HSV'); sat=ImageStat.Stat(hsv).mean[1]
        if sat<40: im=im.convert('L')   # grabado casi en blanco y negro: gris (pesa mucho menos)
    trans= im.mode in('RGBA','LA','P') and ('transparency' in im.info or im.mode in('RGBA','LA'))
    out=io.BytesIO()
    if trans:
        im.convert('RGBA').save(out,'PNG'); nuevo=n if n.lower().endswith('.png') else re.sub(r'\.\w+$','.png',n)
    else:
        im.convert('RGB' if im.mode not in('L',) else 'L').save(out,'JPEG',quality=CAL,optimize=False,progressive=False); nuevo=re.sub(r'\.\w+$','.jpg',n)
    if len(out.getvalue())>=len(files[n]) and nuevo==n: continue
    del files[n]; files[nuevo]=out.getvalue()
    if nuevo!=n: renombres[posixpath.basename(n)]=posixpath.basename(nuevo)
if renombres:
    pat=re.compile('|'.join(re.escape(k) for k in sorted(renombres,key=len,reverse=True)))
    for n in list(files):
        if re.search(r'\.(xhtml|html|htm|opf|ncx|css)$',n):
            t=files[n].decode('utf8'); t2=pat.sub(lambda m:renombres[m.group(0)],t)
            if t2!=t: files[n]=t2.encode('utf8')
    opf=pat.sub(lambda m:renombres[m.group(0)],opf)
    opf=re.sub(r'(href="[^"]+\.jpg"[^>]*media-type=")image/(png|gif)"',r'\1image/jpeg"',opf)
    opf=re.sub(r'(media-type=")image/(png|gif)("[^>]*href="[^"]+\.jpg")',r'\1image/jpeg\3',opf)
for q in quitar: files.pop(q,None)
# indices sin enlaces a paginas quitadas
for q in quitar:
    b=re.escape(posixpath.basename(q))
    for n in list(files):
        if n.endswith('toc.ncx'):
            files[n]=re.sub(r'<navPoint\b(?:(?!<navPoint\b).)*?'+b+r'.*?</navPoint>','',files[n].decode('utf8'),flags=re.S).encode('utf8')
        elif n.endswith('toc.xhtml'):
            files[n]=re.sub(r'<li\b(?:(?!<li\b).)*?'+b+r'.*?</li>','',files[n].decode('utf8'),flags=re.S).encode('utf8')
files[opfn]=opf.encode('utf8')
with zipfile.ZipFile(dst,'w') as o:
    o.writestr(zipfile.ZipInfo('mimetype'),files.pop('mimetype'),compress_type=zipfile.ZIP_STORED)
    for n,d in files.items(): o.writestr(n,d,compress_type=zipfile.ZIP_DEFLATED,compresslevel=9)
print(f"{num:>6} {TITULOS[num][:38]:38} {os.path.getsize(src)/1e6:6.2f} MB -> {os.path.getsize(dst)/1e6:5.2f} MB")
