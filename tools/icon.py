"""Rebuild DiskBeat.ico with Pillow. Only needed when editing the artwork."""
from PIL import Image, ImageDraw
from pathlib import Path
s=4
out=Image.new('RGBA',(256*s,256*s))
draw=ImageDraw.Draw(out)
def line(points,color,w):draw.line([(x*s,y*s) for x,y in points],fill=color,width=w*s,joint='curve')
def rect(coords,r,color):draw.rounded_rectangle(tuple(i*s for i in coords),r*s,fill=color)
def poly(coords,color):draw.polygon([(x*s,y*s) for x,y in coords],color)
rect((9,156,247,227),20,'#0B213A')
poly([(9,173),(39,48),(50,35),(207,35),(217,48),(247,173)],'#0B213A')
rect((41,29,215,97),20,'#0B213A')
poly([(21,161),(51,46),(205,46),(235,161)],'#1686DE')
rect((49,40,207,94),12,'#1686DE')
line([(30,135),(228,135)],'#33AAFF',4)
rect((18,166,238,214),12,'#EEF7FF')
rect((35,184,110,195),5,'#153858')
rect((203,181,219,197),8,'#078FD7')
for x,y,color in [(68,96,'white'),(101,61,'white'),(134,80,'white'),(167,46,'#FF5C5E')]:
 rect((x-5,y-5,x+26,152),10,'#1164AC');rect((x,y,x+21,146),5,color)
out=out.resize((256,256),Image.Resampling.LANCZOS)
out.save(Path(__file__).resolve().parents[1]/'src/DiskBeat/Resources/DiskBeat.ico',sizes=[(s,s) for s in (16,20,24,32,40,48,64,96,128,256)])
out.resize((96,96),Image.Resampling.LANCZOS).save(Path(__file__).resolve().parents[1]/'src/DiskBeat/Resources/Mark.png')
