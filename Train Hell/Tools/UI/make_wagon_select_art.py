
"""Create Train Hell's wagon-selection art from the supplied project art pack."""
import argparse
from pathlib import Path
import io
import json
import math
import re
from uuid import uuid5, NAMESPACE_URL
from zipfile import ZipFile
from PIL import Image, ImageDraw

P = {c: "#" + v for c, v in zip(
    "Kjdbsnu vfp mrRqAGWH zxCctiIlLeJTB".replace(" ", ""),
    "18171f 211d28 2b2631 382e36 463842 644a4b 866257 45394a 574755 6d5462 925f73 ad4c58 e07570 683949 d59b5d f0c784 fff0d0 9c7762 26333d 344952 3d616d 547d89 73a5ae 9dd0ce d5ebd7 938b9c c3a7ad edc1a4 536471 39404c 4a3235".split()
)}
class Art:
    def __init__(self,w,h,c=None):
        self.im=Image.new("RGBA",(w,h),P[c] if c else (0,0,0,0))
        self.d=ImageDraw.Draw(self.im)
    def box(self,p,c): self.d.rectangle(p,fill=P[c])
    def poly(self,p,c): self.d.polygon(p,fill=P[c])
    def line(self,p,c,w=1): self.d.line(p,fill=P[c],width=w)
    def point(self,x,y,c): self.d.point((x,y),fill=P[c])
    def oval(self,p,c): self.d.ellipse(p,fill=P[c])
    def put(self,img,x,y): self.im.alpha_composite(img,(x,y))

def wagon(kind,crate):
    s=Art(78,29)
    outer={"winter":("x","c","J"),"boiler":("B","n","s"),"cargo":("x","C","T"),
           "luxury":("q","r","n"),"engine":("z","J","T")}
    body,upper,roof=outer[kind]
    s.poly([(2,8),(8,5),(14,3),(64,3),(72,5),(76,8),(76,22),(71,25),(6,25),(2,22)],"K")
    s.poly([(3,8),(9,6),(14,4),(63,4),(70,6),(75,8)],roof)
    s.line([(10,6),(15,4),(63,4),(69,6)],upper)
    s.box((4,9,74,21),body)
    s.line([(4,9),(74,9)],upper)
    s.box((5,22,73,24),"j")
    s.line([(7,22),(71,22)],"H")
    s.box((0,23,3,24),"n")
    s.box((74,23,77,24),"n")
    if kind=="winter":
        s.poly([(10,6),(15,4),(24,3),(31,3),(34,4),(44,4),(47,3),(62,4),(69,6),(56,6),(52,7),(39,6),(37,7),(22,6),(18,7)],"t")
        s.line([(15,5),(23,4),(29,4)],"I")
        s.line([(49,4),(62,5),(65,6)],"i")
        for x in (10,25,42,58):
            s.box((x,11,x+9,18),"z")
            s.box((x+1,12,x+8,17),"c")
            s.line([(x+2,13),(x+6,12)],"i")
            s.line([(x+6,12),(x+6,17)],"x")
        s.line([(5,20),(73,20)],"J")
    elif kind=="boiler":
        s.box((5,12,72,20),"B")
        for x in (9,26,44,60):
            s.box((x,12,x+11,19),"j")
            s.line([(x,12),(x+11,12)],"H")
            for i in (2,5,8):
                s.line([(x+i,14),(x+i,17)],"r")
                s.point(x+i,15,"G")
        s.line([(11,10),(20,10),(20,7),(50,7),(50,10),(62,10)],"A")
        for x in (12,37,56):
            s.point(x,3,"R");s.point(x+2,1,"A")
    elif kind=="cargo":
        s.box((5,11,72,20),"z")
        for x in (8,20,32,54):s.put(crate,x,8)
        s.poly([(37,8),(41,6),(50,6),(54,8),(58,10),(61,15),(57,19),(39,19),(36,15)],"C")
        s.line([(38,9),(42,7),(49,7),(53,9),(56,10)],"c")
        s.line([(42,9),(43,14),(42,18)],"z")
        s.line([(50,8),(51,13),(54,18)],"x")
        s.line([(5,20),(73,20)],"u")
    elif kind=="luxury":
        s.line([(5,10),(73,10)],"A");s.line([(5,20),(73,20)],"A")
        for x in (9,25,42,58):
            s.poly([(x,18),(x,13),(x+2,11),(x+9,11),(x+11,13),(x+11,18)],"H")
            s.box((x+1,13,x+10,17),"G")
            s.line([(x+2,13),(x+2,17)],"r");s.line([(x+9,13),(x+9,17)],"r")
            s.line([(x+5,12),(x+5,17)],"n")
        s.line([(15,5),(64,5)],"H")
    else:
        s.box((8,11,70,19),"K")
        for x in (10,24,38,52):
            s.box((x,12,x+10,17),"x")
            s.line([(x+1,12),(x+9,12)],"J")
            s.point(x+5,14,"R")
        s.line([(8,21),(69,21)],"r")
        s.box((62,11,70,19),"T")
        s.point(65,14,"G");s.point(67,14,"R")
    return s.im

def locomotive():
    s=Art(76,36)
    s.box((2,27,68,30),"K");s.box((0,27,5,28),"n")
    s.poly([(3,12),(5,9),(10,7),(22,7),(27,10),(29,16),(29,28),(3,28)],"K")
    s.poly([(5,12),(7,10),(11,8),(21,8),(26,11),(27,13)],"s")
    s.line([(10,8),(21,8),(24,10)],"H")
    s.box((5,13,26,26),"q");s.box((7,14,24,24),"r")
    s.box((10,15,22,21),"n");s.box((11,16,21,20),"G")
    s.line([(16,16),(16,20)],"B")
    s.line([(6,24),(26,24)],"A")
    s.poly([(25,18),(30,15),(60,15),(66,17),(70,22),(70,27),(65,31),(26,31)],"K")
    s.poly([(27,19),(31,16),(59,16),(65,18),(68,21),(65,23),(27,23)],"n")
    s.line([(31,17),(61,17),(65,19)],"A")
    s.box((28,23,65,28),"B")
    for x in (34,47,59):
        s.line([(x,18),(x,27)],"u");s.point(x,18,"G")
    s.line([(28,27),(64,27)],"r")
    s.oval((63,19,71,28),"j");s.oval((67,21,71,25),"A");s.point(69,22,"W")
    s.poly([(63,27),(69,27),(74,32),(63,32)],"q")
    s.line([(67,28),(73,32)],"R")
    s.poly([(53,17),(54,11),(53,9),(53,7),(61,7),(61,9),(60,11),(61,17)],"K")
    s.line([(54,8),(60,8)],"H");s.line([(55,11),(55,16)],"n")
    s.oval((39,11,46,17),"n");s.line([(41,12),(44,12)],"A")
    return s.im

def wheel(i):
    s=Art(9,9)
    s.oval((0,0,8,8),"K")
    s.oval((1,1,7,7),"n")
    s.oval((2,2,6,6),"j")
    for j in range(4):
        a=(j/4+i/16)*math.tau
        s.line([(4,4),(4+round(math.cos(a)*3),4+round(math.sin(a)*3))],"A" if j==0 else "H")
    s.point(4,4,"G")
    return s.im

def asset_inputs(z,meta):
    def read(path):
        return Image.open(io.BytesIO(z.read(path))).convert("RGBA")
    def frame(path,key):
        x,y,w,h=meta["atlases"][path]["clips"][key]["frames"][0]
        return read(path).crop((x,y,x+w,y+h))
    roof=Art(166,71,"K")
    roof.box((0,15,165,45),"j");roof.box((0,46,165,70),"d")
    for x,y in ((14,9),(42,15),(75,8),(104,12),(139,9),(155,17)):roof.point(x,y,"l")
    roof.oval((126,11,137,22),"J");roof.oval((128,9,140,20),"j")
    ground=Art(64,29)
    ground.box((0,19,63,28),"j")
    ground.box((0,10,63,19),"b")
    for x in (0,12,24,36,48,60):
        ground.box((x,16,x+3,21),"n");ground.line([(x,21),(x+3,21)],"K")
    ground.line([(0,16),(63,16)],"H");ground.line([(0,17),(63,17)],"K")
    for x,y in ((4,23),(8,25),(19,22),(31,24),(43,23),(56,25)):
        ground.line([(x,y),(x+2,y)],"s")
    smoke=Art(9,9)
    smoke.poly([(0,5),(1,3),(4,3),(4,1),(6,1),(8,4),(8,7),(6,8),(2,7)],"J")
    smoke.line([(1,5),(4,4),(5,2),(6,2)],"l")
    focus=Art(4,7)
    focus.poly([(0,0),(3,3),(0,6)],"G")
    crate=frame("props/cargo.png","crate_intact").crop((2,4,14,13))
    art={"sky":roof.im,"track":ground.im,"locomotive":locomotive(),"steam":smoke.im,"focus":focus.im,
         "mountains":read("parallax/night_far.png"),"woodline":read("parallax/snow_forest_near.png"),
         **{f"frame_{k}":frame("ui/components.png",k) for k in ("card","card_selected","bar_bg","bar_xp")},
         **{f"wagon_{k}":wagon(k,crate) for k in ("winter","boiler","cargo","luxury","engine")},
         **{f"wheel_{i}":wheel(i) for i in range(4)}}
    return art

MARKS={
 "calm":("......","..tt..",".tiit.","ti..it",".tiit.","..tt.."),
 "armored":("AAAAAA","AnnnnA","AnHnnA",".AnHA.","..AA..","..A..."),
 "haste":(".G..G.","..G..G","GG..G.","..G..G",".G..G.","......"),
 "crowded":(".rr.r.","rRRrRr","rrrrrr",".rr.r.",".rr.rr","rr.rr."),
 "darkness":("..ll..",".ll...", "ll....","ll..l.",".llll.","..ll.."),
 "medic":("..ii..","..ii..","iiiiii","iiiiii","..ii..","..ii.."),
 "storm":("...ii.","..ii..",".iiii.","..ii..",".ii...","i....."),
 "glass":("..i...","..ii..",".i.ii.", "i..iii",".ii.i.","..ii.."),
}
def modifier(mark):
    s=Art(8,8)
    for y,row in enumerate(MARKS[mark],1):
        for x,c in enumerate(row,1):
            if c!=".":s.point(x,y,c)
    return s.im

def run(project,archive):
    folder=project/"Assets/Art/UI/WagonSelect/Resources/WagonSelectArt"
    folder.mkdir(parents=True,exist_ok=True)
    sample=(project/"Assets/Art/UI/Train/bg_mountains.png.meta").read_text(encoding="utf-8-sig")
    for container in (folder.parent.parent,folder.parent,folder):
        unity_path=container.relative_to(project).as_posix()
        dest=container.with_name(container.name+".meta")
        if not dest.exists():dest.write_text(f"fileFormatVersion: 2\nguid: {uuid5(NAMESPACE_URL,'train-hell/'+unity_path).hex}\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {{}}\n",encoding="utf-8")
    with ZipFile(archive) as z:
        art=asset_inputs(z,json.loads(z.read("atlas.json")))
    art.update({f"mini_{key}":modifier(key) for key in MARKS})
    for key,im in art.items():
        path=folder/(key+".png")
        im.save(path,optimize=True)
        uid=uuid5(NAMESPACE_URL,"train-hell/WagonSelectArt/"+key).hex
        meta=re.sub(r"(?m)^guid: .*$","guid: "+uid,sample)
        for a,b in (("textureType: 8","textureType: 0"),("spriteMode: 1","spriteMode: 0"),("textureCompression: 1","textureCompression: 0"),("alphaIsTransparency: 1","alphaIsTransparency: 0")):
            meta=meta.replace(a,b)
        if key not in ("mountains","woodline","track"):
            for axis in "UVW":meta=meta.replace(f"wrap{axis}: 0",f"wrap{axis}: 1")
        path.with_name(path.name+".meta").write_text("\n".join(line.rstrip() for line in meta.splitlines())+"\n",encoding="utf-8")
    print(len(art),"WagonSelect textures written")

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--project",type=Path,default=Path(__file__).resolve().parents[2])
    parser.add_argument("--art-pack",type=Path,required=True)
    args=parser.parse_args()
    run(args.project.resolve(),args.art_pack)

