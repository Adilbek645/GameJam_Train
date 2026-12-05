
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageColor
import math,random,zipfile,json,hashlib

W,H=320,180
N,MS=192,80
OUT=Path("outputs")
ROOT=Path("work/train-hell-cinematic")
NATIVE=Image.Resampling.NEAREST
PALETTES=(
 ["3d646c","538486","80a6a0","d6ad88","f7d7a0","729284","486c60","274b45","324a44","678376","aebcaa","18292a","383738","49403d","765044","a9674c","d5955c","e5b875","ffde9a","fff2cc","7d9a84","304350","b9ddd3","899d91","7e5544","566868","465740","89be9d","d2e6b8","aaa186","2d3b3b"],
 ["3b5366","506a7d","6a8192","a29493","c3aa97","56677b","435b63","2f4853","2f414a","536a73","829296","172331","262d38","413b43","624851","82515a","ac6e68","c19079","c7b68e","ead6b1","658187","30424e","a7d0ca","6d8284","65525d","4a5e70","465741","71b89b","b8d8a3","a59995","26333f"],
 ["20283f","263249","35405a","5a5b73","81819b","3e4c67","323d59","252e46","222943","414e60","66717e","111728","1c2033","31283d","52374d","764a57","9f676e","b38182","b19991","deceba","526777","2a3451","a0a9cf","647288","4a394e","3a4561","3d4c46","7aa882","e5d6ac","8f8191","22283a"],
 ["101a30","142440","1c3352","344556","566a77","243851","222f46","18283b","162536","323e53","45566d","0b1423","141b2a","242a41","39354b","534151","6c5268","88768a","a1b299","d2e0cd","485d71","23334e","8aaecb","526379","37283c","2e3d5c","274740","5db88d","d1ffb9","728295","171e32"],
)
# Indices carry the same material across the four lighting palettes.
SKY,SKY2,SKY3,HORIZON,SUN,RIDGE,WOODS,TREE,EARTH,GRASS,SNOW,INK,BLACK,IRON,DARK,RED,COPPER,BRASS,GLASS,LIGHT,HAZE,STEEL,STAR,SMOKE,SLEEPER,SLATE,VINE,GLOW,CORE,CLOUD,SHADOW=range(31)

def rgb(s):return tuple(bytes.fromhex(s))
PALETTES=tuple(tuple(rgb(k) for k in p) for p in PALETTES)
KEYS=((0,0),(.19,0),(.28,1),(.45,2),(.58,2),(.72,3),(.86,3),(1,0))
def shade(t):
    for (a,i),(b,j) in zip(KEYS,KEYS[1:]):
        if t<=b:
            q=round((t-a)/(b-a)*7)/7
            return [tuple(round(c+(d-c)*q) for c,d in zip(x,y)) for x,y in zip(PALETTES[i],PALETTES[j])]
    raise ValueError(t)

class Frame:
    def __init__(self,p):
        self.im=Image.new("RGB",(W,H),p[SKY]);self.draw=ImageDraw.Draw(self.im);self.p=p
    def poly(self,v,c):self.draw.polygon(v,fill=self.p[c])
    def line(self,v,c,w=1):self.draw.line(v,fill=self.p[c],width=w)
    def box(self,b,c):self.draw.rectangle(b,fill=self.p[c])
    def oval(self,b,c):self.draw.ellipse(b,fill=self.p[c])
    def dot(self,x,y,c):self.draw.point((x,y),fill=self.p[c])

# Rail, wheel hubs and body share this projection. Positive lateral position is the camera-facing side.
def projection(t,q,h):
    k=.50+.00235*t
    return round(16+1.075*t-q*.74*k),round(111+.154*t+q*.38*k-h*k)

class Train:
    def __init__(self,frame):
        self.f=frame
    def poly(self,xyz,c): self.f.poly([projection(*p) for p in xyz],c)
    def line(self,xyz,c,w=1): self.f.line([projection(*p) for p in xyz],c,w)
    def face(self,t,center_y,center_z,ry,rz,c):
        self.poly([(t,center_y+ry*math.cos(i*math.tau/20),center_z+rz*math.sin(i*math.tau/20)) for i in range(20)],c)
    def body(self,a,b,w,z0,z1,colors):
        side,roof,front=colors
        self.poly([(a,-w,z1),(b,-w,z1),(b,w,z1),(a,w,z1)],roof)
        self.poly([(a,w,z0),(b,w,z0),(b,w,z1),(a,w,z1)],side)
        self.poly([(b,-w,z0),(b,w,z0),(b,w,z1),(b,-w,z1)],front)
        self.line([(a,-w,z1),(b,-w,z1)],BRASS)
    def panel(self,t0,t1,w,h0,h1,c):
        self.poly([(t0,w,h0),(t1,w,h0),(t1,w,h1),(t0,w,h1)],c)
    def wheel(self,x,r,t):
        y=14.5
        z=r
        def rim(R,col):
            self.poly([(x+R*math.cos(i*math.tau/18),y,z+R*math.sin(i*math.tau/18)) for i in range(18)],col)
        rim(r,INK);rim(r-.9,IRON);rim(r-2,BLACK)
        # Train moves right, so wheels turn clockwise on screen (angle decreases).
        theta=-t*math.tau*(7 if r<8 else 5)
        for j in range(8 if r>=8 else 5):
            a=theta+j*math.tau/(8 if r>=8 else 5)
            self.line([(x,y,z),(x+(r-1.5)*math.cos(a),y,z+(r-1.5)*math.sin(a))],COPPER if r>=8 else SMOKE)
        rim(1.5,BRASS)
        return (x+math.cos(theta)*r*.45,y,z+math.sin(theta)*r*.45)
    def coach(self,a,b,t,decay):
        self.body(a,b,12,7,28,(RED,IRON,DARK))
        self.body(a+1,b-1,11,28,32,(DARK,SLATE,IRON))
        self.line([(a,12.1,11),(b,12.1,11)],BRASS)
        self.line([(a,12.1,26),(b,12.1,26)],COPPER)
        for n,x in enumerate(range(a+9,b-10,13)):
            self.panel(x,x+9,12.2,15,24,INK)
            self.panel(x+1,x+8,12.3,16,23,VINE if decay and n%3!=1 else GLASS)
            self.line([(x+2,12.4,23),(x+7,12.4,23)],GLOW if decay and n%3!=1 else LIGHT)
            self.line([(x+4,12.4,16),(x+4,12.4,23)],IRON)
        for x in (a+11,b-11):self.wheel(x,6,t)
    def draw(self,t,decay):
        self.coach(-2,61,t,decay)
        self.coach(67,132,t,decay)
        self.body(135,171,11,9,25,(RED,IRON,DARK))
        self.panel(136,170,11.2,19,23,COPPER)
        self.panel(137,169,11.2,11,12,BRASS)
        self.poly([(137,-10,25),(145,-8,29),(158,-4,32),(168,7,26),(166,11,25),(137,10,25)],BLACK)
        for x in (144,164):self.wheel(x,6,t)
        self.body(173,211,14,8,37,(RED,IRON,DARK))
        self.body(171,212,15,37,43,(IRON,SLATE,IRON))
        self.panel(178,200,14.1,19,33,INK)
        self.panel(180,198,14.3,21,31,GLASS if decay<.5 else VINE)
        self.line([(181,14.4,31),(197,14.4,31)],LIGHT if decay<.5 else CORE)
        self.line([(189,14.5,21),(189,14.5,31)],IRON)
        self.line([(174,14.4,15),(208,14.4,15)],BRASS)
        self.body(199,261,13,6,13,(DARK,IRON,BLACK))
        for top,bot,c in [(35,29,COPPER),(29,20,RED),(20,14,DARK)]:
            r1=math.sqrt(max(0,11*11-(top-24)**2))*.94
            r2=math.sqrt(max(0,11*11-(bot-24)**2))*.94
            self.poly([(204,r1,top),(259,r1,top),(259,r2,bot),(204,r2,bot)],c)
        for x in (215,233,251):
            pts=[(x,10.5*math.sin(i*.2),24+11*math.cos(i*.2)) for i in range(15)]
            self.line(pts,IRON,2)
            self.line([(x+1,q,h) for _,q,h in pts[:7]],BRASS)
        self.face(260,0,24,12.5,13,INK)
        self.face(261,0,24,11,11,IRON)
        self.face(261.8,0,24,8,8,BLACK)
        self.face(262,0,25,5,5,GLOW if decay>=.68 else BRASS)
        self.face(262.4,0,25,3,3,CORE if decay>=.68 else LIGHT)
        self.body(239,249,4,34,44,(IRON,SLATE,BLACK))
        self.body(237,251,5.5,44,47,(BLACK,SMOKE,IRON))
        self.body(222,229,4,34,39,(BRASS,COPPER,DARK))
        self.poly([(260,-10,9),(260,13,9),(275,15,2),(275,-13,2)],RED)
        self.line([(260,13,9),(275,15,2),(275,-13,2)],COPPER)
        for q in range(-10,13,5):
            self.line([(261,q,8),(274,q,2)],DARK)
        wheels=[self.wheel(x,9,t) for x in (201,221,241)]
        self.line([wheels[0],wheels[-1]],INK,3)
        self.line([wheels[0],wheels[-1]],BRASS)
        for x,q,h in wheels:self.face(x,q,h,.9,.9,COPPER)
        self.wheel(255,6,t)
        if decay>.22:
            branches=[
                [(246,11,38),(242,10,31),(247,11,26),(239,13,22),(243,13,14)],
                [(241,11,29),(233,12,27),(231,12,24),(224,12,23)],
                [(207,15,41),(203,15,35),(205,15,28),(198,15,24),(201,15,16)],
                [(196,15,26),(191,15,22),(188,15,23),(182,15,17)],
                [(133,12,24),(126,13,20),(115,13,22),(110,13,15)],
                [(167,11,27),(161,12,24),(157,12,17),(151,12,13)],
                [(255,16,8),(259,18,10),(262,20,9),(265,21,11)]
            ]
            for i,branch in enumerate(branches):
                if i/len(branches)>decay: break
                self.line(branch,VINE,3)
                self.line(branch,GLOW,1)
                if decay>.7:
                    x,y=projection(*branch[(int(t*42)+i)%len(branch)])
                    self.f.dot(x,y,CORE)
            if decay>.65:
                for patch in [[(253,8,33),(251,9,40),(246,9,37),(247,9,33)],[(220,12,34),(218,12,40),(214,12,41),(215,12,34)],[(207,15,40),(207,14,46),(199,14,44),(201,15,40)]]:
                    self.poly(patch,VINE);self.line(patch[:3],GLOW)
                for v in [(214,12,33),(224,13,32),(246,12,26)]:
                    x,y=projection(*v)
                    self.f.line([(x-2,y),(x+1,y-1)],CORE)

# One seamless mountain tile (first and last heights match) and the snowy ridges on it.
RIDGE_TILE=200
RIDGE_SHAPE=[(0,84),(18,76),(37,66),(52,59),(66,64),(80,72),(98,77),(117,70),(134,62),(147,67),(163,79),(181,86),(200,84)]
RIDGE_CAPS=[(1,2,3,4,5),(7,8,9,10)]

def environment(f,t,storm,night):
    for y,c in ((23,SKY2),(45,SKY3),(67,HORIZON),(86,HAZE),(103,EARTH)):
        f.box((0,y,319,179),c)
    rng=random.Random(62)
    # Silhouettes leave the upper center quiet for the live menu controls.
    if night<.5:
        X=266-round(38*math.sin(math.pi*t))
        Y=68+round(19*math.sin(math.pi*t))
        f.oval((X-15,Y-15,X+15,Y+15),HORIZON)
        f.oval((X-12,Y-12,X+12,Y+12),SUN)
        if storm<.25:f.oval((X-9,Y-10,X+11,Y+10),LIGHT)
    else:
        f.oval((260,37,281,58),STAR);f.oval((266,34,284,53),SKY2)
        for _ in range(37):
            x,y=rng.randrange(320),rng.randrange(0,64)
            f.dot(x,y,HAZE if _%5 else STAR)
    # Mountains scroll left like the trees, but slower (one tile per loop: parallax).
    shift=round(t*RIDGE_TILE)
    ridge=[(k*RIDGE_TILE+x-shift,y) for k in range(-1,3) for x,y in RIDGE_SHAPE[:-1]]
    f.poly(ridge+[(ridge[-1][0],119),(ridge[0][0],119)],RIDGE)
    for k in range(-1,3):
        for group in RIDGE_CAPS:
            p=[(k*RIDGE_TILE+RIDGE_SHAPE[i][0]-shift,RIDGE_SHAPE[i][1]) for i in group]
            f.line(p,HAZE)
            x,y=min(p,key=lambda v:v[1])
            f.poly([(x-6,y+5),(x,y+1),(x+7,y+3),(x+2,y+4),(x-1,y+8)],HAZE)
    for i in range(32):
        r=random.Random(i+126)
        x=(i*11+4-round(t*352))%352-16
        y=110+(i*7)%13
        h=r.randrange(6,21)
        f.line([(x,y-h),(x,y+3)],WOODS)
        for j in (0,1,2):
            Y=y-h+j*h//4
            w=2+j
            f.poly([(x,Y),(x-w,Y+h//3+1),(x+w,Y+h//3+1)],TREE if i%5 else WOODS)
    f.poly([(-12,111),(22,110),(102,121),(191,125),(326,126),(326,179),(-12,179)],EARTH)
    f.poly([(0,125),(22,121),(62,128),(104,132),(148,138),(211,150),(251,158),(319,164),(319,179),(0,179)],GRASS)
    for i in range(41):
        r=random.Random(i+765)
        x=(r.randrange(320)-round(t*640))%320
        y=r.randrange(126,180)
        l=r.randrange(1,8)
        f.line([(x,y),(x+l,y+int(y>149))],SNOW if i%4==0 else HAZE)
    rail=Train(f)
    rail.poly([(-30,-16,-1),(278,-16,-1),(278,18,-1),(-30,18,-1)],SHADOW)
    for j in range(24):
        x=-30+(j*14-t*336)%336
        rail.poly([(x,-15,0),(x+3,-15,0),(x+3,16,0),(x,16,0)],SLEEPER)
        rail.line([(x,-13,0),(x,15,0)],IRON)
    for q in (-9,9):
        rail.line([(-35,q,0),(302,q,0)],INK,3)
        rail.line([(-35,q,1),(302,q,1)],BRASS)
    for i in range(4+round(storm*8)):
        r=random.Random(i+909)
        x=(r.randrange(320)-round(t*320))%320
        y=r.randrange(21,99)
        w=r.randrange(22,75)+(24 if storm>.52 else 0)
        for X in (x,x-320):
            f.poly([(X,y),(X+10,y-3),(X+w-9,y-4),(X+w,y),(X+w-8,y+2),(X+4,y+2)],CLOUD if storm>.28 else HORIZON)

def air(f,t,storm,night,decay):
    sx,sy=projection(244,0,47)
    for i in range(11):
        q=(i/11+t*5)%1
        x=sx-round(q*84)
        y=sy-round(q*28+4*math.sin(q*math.tau))
        r=2+round(q*9)
        top=GLOW if decay>.64 and i%3==0 else STAR if q<.18 else HAZE
        base=VINE if decay>.64 and i%3==0 else SMOKE if q<.61 else SLATE
        f.poly([(x-r,y),(x-r+1,y-2),(x-2,y-r//2),(x+r-2,y-r//2),(x+r,y),(x+r-3,y+r//2),(x-r+1,y+1)],base)
        f.line([(x-r+2,y-1),(x-2,y-r//2),(x+r-2,y-r//2)],top)
    rr=random.Random(420)
    for i in range(60):
        x,y=rr.randrange(W),rr.randrange(H)
        if storm>.35 and i<round(storm*52):
            X=(x-round(t*640))%W;Y=(y+round(t*H*8))%H
            f.line([(X,Y),(X-2,Y+3)],STAR if i%9==0 else SMOKE)
        elif i%3==0 or night>.67:
            X=(x-round(t*320))%W;Y=(y+round(t*H*2))%H
            f.dot(X,Y,LIGHT if i%7==0 else HAZE)
    if decay>.48:
        for i in range(11):
            q=(i/11+t*4)%1
            x=265-round(q*89);y=132+round(8*math.sin(q*math.pi)+i%3)
            f.dot(x,y,GLOW if i%4 else CORE)

def image(t):
    t=t%1
    storm=max(0,math.sin(math.pi*max(0,min(1,(t-.19)/.72))))
    night=max(0,math.sin(math.pi*max(0,min(1,(t-.48)/.52))))
    decay=max(storm*.85,night)
    f=Frame(shade(t))
    environment(f,t,storm,night)
    Train(f).draw(t,decay)
    air(f,t,storm,night,decay)
    # Sparse glints avoid a full-screen strobe during the thunderstorm.
    if .472<t<.482 or .545<t<.558:
        f.line([(280,54),(272,65),(281,67),(268,84)],STAR)
    return f.im





from pathlib import Path
import argparse, shutil, re

def text_mask(img,text,xy,size,color,font_path,threshold=104):
    font=ImageFont.truetype(font_path,size)
    box=font.getbbox(text)
    mask=Image.new("L",(box[2]-box[0]+6,box[3]-box[1]+6))
    ImageDraw.Draw(mask).text((3-box[0],3-box[1]),text,font=font,fill=255)
    mask=mask.point(lambda p:255 if p>=threshold else 0)
    mask=mask.crop(mask.getbbox())
    img.paste(color,xy,mask)

BRONZE=(153,111,70); PALE=(250,224,159); DARKUI=(28,23,40); PURPLE=(49,40,64); INKUI=(18,17,29)
def lockup():
    f=Image.new("RGBA",(198,41))
    serif="C:/Windows/Fonts/georgiab.ttf"
    for x,y in [(0,5),(2,5),(1,6),(2,4),(1,4)]:
        text_mask(f,"TRAIN HELL",(x,y),27,INKUI,serif)
    text_mask(f,"TRAIN HELL",(1,3),27,PALE,serif)
    # An inset copper rail with three tie marks.
    d=ImageDraw.Draw(f)
    d.line((2,30,148,30),fill=BRONZE);d.line((2,32,142,32),fill=BRONZE)
    for x in (10,54,104):d.line((x,29,x,33),fill=PALE)
    return f

def frame_button(focus=False,press=False):
    im=Image.new("RGBA",(65,18))
    d=ImageDraw.Draw(im)
    d.polygon([(3,0),(61,0),(64,3),(64,14),(61,17),(3,17),(0,14),(0,3)],fill=INKUI)
    d.polygon([(3,1),(61,1),(63,3),(63,14),(61,16),(3,16),(1,14),(1,3)],fill=BRONZE)
    d.polygon([(4,2),(60,2),(62,4),(62,13),(60,15),(4,15),(2,13),(2,4)],fill=(213,167,111) if press else PALE if focus else PURPLE)
    if focus:d.polygon([(6,5),(9,8),(6,11)],fill=(124,66,51))
    return im

TITLE_AT=(19,14)
BUTTON_SPECS=[("start","Start Run",19),("settings","Settings",89),("controls","Controls",159),("exit","Exit",229)]
BUTTON_Y=59

def interface(title, font_path):
    ui=Image.new("RGBA",(W,H))
    ui.alpha_composite(title,TITLE_AT)
    buttons=Image.new("RGBA",(W,H))
    for key,label,x in BUTTON_SPECS:
        on=key=="start"
        buttons.alpha_composite(frame_button(on),(x,BUTTON_Y))
        font=ImageFont.truetype(font_path,10)
        l,t,r,b=font.getbbox(label)
        text_mask(buttons,label,(x+33-(r-l)//2+int(on)*3,BUTTON_Y+6),10,INKUI if on else PALE,font_path)
    ui.alpha_composite(buttons)
    return ui,buttons

def create_gif(frames,path):
    frames=[f.quantize(colors=64,method=Image.Quantize.MEDIANCUT,dither=Image.Dither.NONE) for f in frames]
    frames[0].save(path,save_all=True,append_images=frames[1:],loop=0,duration=MS,optimize=False,disposal=1)

def sheets(frames,folder):
    info=[]
    for k in range(0,N,48):
        count=min(48,N-k)
        frame_w,frame_h=W+2,H+2
        atlas=Image.new("RGB",(6*frame_w,math.ceil(count/6)*frame_h))
        rects=[]
        for i in range(count):
            x=i%6*frame_w+1;y=i//6*frame_h+1
            im=frames[k+i]
            atlas.paste(im,(x,y))
            for crop,xy in [((0,0,1,H),(x-1,y)),((W-1,0,W,H),(x+W,y)),((0,0,W,1),(x,y-1)),((0,H-1,W,H),(x,y+H))]:
                atlas.paste(im.crop(crop),xy)
            rects.append([x,y,W,H])
        target=folder/f"train_weather_{k//48}.png"
        target.parent.mkdir(exist_ok=True,parents=True)
        atlas.save(target,optimize=True)
        with Image.open(target) as reloaded:
            for i,(x,y,w,h) in enumerate(rects):
                assert reloaded.crop((x,y,x+w,y+h)).tobytes()==frames[k+i].tobytes()
        info.append({"file":target.name,"start_frame":k,"rects_px":rects})
    return info

def export(output_dir,previews=True):
    root=output_dir
    root.mkdir(parents=True,exist_ok=True)
    font="C:/Windows/Fonts/segoeuib.ttf"
    title=lockup()
    ui,buttons=interface(title,font)
    for name,im in [("title",title),("buttons_preview",buttons),("button_idle",frame_button()),("button_focus",frame_button(True)),("button_pressed",frame_button(True,True))]:
        (root/"ui").mkdir(exist_ok=True)
        im.save(root/"ui"/(name+".png"))
        assert im.getchannel("A").getextrema()==(0,255)

    frames=[image(i/N) for i in range(N)]
    assert len({hashlib.sha256(im.tobytes()).digest() for im in frames})==N
    assert frames[0].tobytes()==image(1.0).tobytes()
    rects=sheets(frames,root/"atlases")
    native=root/"background.gif"
    create_gif(frames,native)
    with Image.open(native) as im:
        assert im.n_frames==N and im.info["loop"]==0 and im.size==(W,H)
        for i in (0,N//3,N//2,3*N//4,N-1):
            im.seek(i)
            assert im.info["duration"]==MS and im.convert("RGB").tobytes()==frames[i].tobytes()
    (root/"menu-layout.json").write_text(json.dumps({
       "viewport_px":[W,H],"duration_ms":N*MS,"frames":N,"frame_ms":MS,"loop":True,
       "atlas_origin":"top_left","atlases":rects,"background":"background.gif",
       "phases":[{"time_ms":0,"name":"Day"},{"time_ms":4320,"name":"Overcast"},
                 {"time_ms":7250,"name":"Storm"},{"time_ms":11250,"name":"Corrupted night"}],
       "title":{"file":"ui/title.png","xy":TITLE_AT},
       "buttons":[{"id":key,"label":label,"xy":[x,BUTTON_Y],"size":[65,18]} for key,label,x in BUTTON_SPECS],
    },indent=2)+"\n",encoding="utf-8")
    (root/"README.md").write_text("""# Train Hell — Weather loop

The train and rails use the same three-quarter projection. The background follows daylight, overcast, a rainstorm, corrupted night, and dawn. The 15.36-second animation loops at 12.5 fps.

- background.gif is the text-free preview at 320×180.
- atlases/ contains four lossless PNG atlases for engine import. Each frame has one pixel of extrusion on each edge. menu-layout.json lists content rectangles from the top left in pixels.
- ui/ contains the transparent title and idle, focus and pressed button images. Add localized labels in the engine.
- The existing Unity menu can use the atlas frames as a separate RawImage background. Use Point filtering, no mipmaps, no compression or downscaling, and integer scaling.
- Tools/UI/make_train_hell_cinematic.py regenerates the pack with Python and Pillow on Windows.
""",encoding="utf-8")

    if not previews:return
    OUT.mkdir(exist_ok=True)
    shutil.copy2(native,OUT/"train-hell-weather-background.gif")
    previews=[]
    for i,frame in enumerate(frames):
        im=frame.convert("RGBA")
        im.alpha_composite(ui)
        previews.append(im.convert("RGB"))
    path=OUT/"train-hell-weather-menu.gif"
    create_gif([f.resize((640,360),NATIVE) for f in previews],path)
    with Image.open(path) as im:
        assert im.n_frames==N and im.info["loop"]==0 and im.size==(640,360)
    gallery=Image.new("RGB",(1296,760),INKUI)
    for j,(label,i) in enumerate([("DAY",20),("OVERCAST",62),("STORM",99),("CORRUPTED NIGHT",144)]):
        x=4+648*(j%2);y=4+380*(j//2)
        text_mask(gallery,label,(x+2,y+2),12,PALE,font)
        gallery.paste(previews[i].resize((640,360),NATIVE),(x,y+16))
    gallery.save(OUT/"train-hell-weather-phases.png",optimize=True)

    tool=root/"Tools"/"UI"/"make_train_hell_cinematic.py"
    tool.parent.mkdir(exist_ok=True,parents=True)
    tool.write_text(Path("work/q_cinematic.py").read_text(encoding="utf-8-sig")+"\n"+Path("work/q_export.py").read_text(encoding="utf-8-sig"),encoding="utf-8")
    archive=OUT/"train-hell-cinematic-assets.zip"
    with zipfile.ZipFile(archive,"w",zipfile.ZIP_DEFLATED) as file:
        for p in sorted(root.rglob("*")):
            if p.is_file():file.write(p,p.relative_to(root).as_posix())
    with zipfile.ZipFile(archive) as file:
        assert file.testzip() is None and file.read("background.gif")==native.read_bytes()
    print(f"{N} frames; {N*MS/1000:.2f} seconds; {len(rects)} verified atlases")

def unity_assets(project):
    from uuid import uuid5, NAMESPACE_URL
    base = "Assets/Art/UI/Menu/Cinematic"
    folder = project / base / "Resources" / "TrainHellWeather"
    template = (project / "Assets/Art/UI/Train/bg_mountains.png.meta").read_text(encoding="utf-8-sig")
    for path in (base, base + "/Resources", base + "/Resources/TrainHellWeather"):
        guid = uuid5(NAMESPACE_URL, "train-hell-cinematic/" + path).hex
        file = project / (path + ".meta")
        file.parent.mkdir(parents=True, exist_ok=True)
        if not file.exists():
            file.write_text(f"fileFormatVersion: 2\nguid: {guid}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n", encoding="utf-8")
    for atlas in sheets([image(i/N) for i in range(N)], folder):
        name = atlas["file"]
        guid = uuid5(NAMESPACE_URL, "train-hell-cinematic/" + name).hex
        metadata = re.sub(r"(?m)^guid: .*$", "guid: " + guid, template)
        for old, new in (("wrapU: 0","wrapU: 1"),("wrapV: 0","wrapV: 1"),("wrapW: 0","wrapW: 1"),
                         ("spriteMode: 1","spriteMode: 0"),("textureType: 8","textureType: 0"),
                         ("alphaIsTransparency: 1","alphaIsTransparency: 0"),("textureCompression: 1","textureCompression: 0")):
            metadata = metadata.replace(old,new)
        (folder/(name+".meta")).write_text(metadata, encoding="utf-8")

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--out",type=Path,default=Path("cinematic-menu"))
    parser.add_argument("--workspace-previews",action="store_true")
    parser.add_argument("--unity-root",type=Path)
    args=parser.parse_args()
    if args.unity_root is not None:
        unity_assets(args.unity_root)
    else:
        export(args.out,args.workspace_previews)

