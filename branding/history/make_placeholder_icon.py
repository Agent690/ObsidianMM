from pathlib import Path

from PIL import Image, ImageDraw
def mark(size):
    s=size*4  # supersample
    img=Image.new('RGBA',(s,s),(0,0,0,0))
    d=ImageDraw.Draw(img)
    r=int(s*0.22)
    d.rounded_rectangle([0,0,s-1,s-1],radius=r,fill=(11,17,23,255))
    d.rounded_rectangle([int(s*0.02),int(s*0.02),s-1-int(s*0.02),s-1-int(s*0.02)],radius=int(r*0.92),outline=(28,232,234,70),width=max(1,int(s*0.012)))
    # cyan ring
    m=s*0.17; w=int(s*0.105)
    d.ellipse([m,m,s-m,s-m],outline=(28,232,234,255),width=w)
    # faceted obsidian diamond in the centre
    c=s/2; h=s*0.17
    d.polygon([(c,c-h),(c+h*0.72,c),(c,c+h),(c-h*0.72,c)],fill=(234,247,247,255))
    d.polygon([(c,c-h),(c+h*0.72,c),(c,c)],fill=(28,232,234,255))
    d.polygon([(c,c),(c,c+h),(c-h*0.72,c)],fill=(20,28,36,255))
    return img.resize((size,size),Image.LANCZOS)
src = mark(1024)
src.save(Path(__file__).with_name('obsidianmm-placeholder-1024.png'))
sizes=[16,20,24,32,40,48,64,128,256]
mark(256).save('/tmp/obsidianmm-placeholder.ico',sizes=[(x,x) for x in sizes])
mark(256).save('/tmp/icon-preview-256.png')
# preview sheet
sheet=Image.new('RGBA',(sum(sizes)+20*len(sizes)+20,276),(40,40,40,255))
x=20
for z in sizes:
    sheet.paste(mark(z),(x,10),mark(z)); x+=z+20
sheet.save('/tmp/icon-sizes.png')
print(open('/tmp/obsidianmm-placeholder.ico','rb').read()[:6])
im=Image.open('/tmp/obsidianmm-placeholder.ico'); print(im.info.get('sizes'))
