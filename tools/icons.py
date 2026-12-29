from PIL import Image,ImageDraw
from pathlib import Path
output=Path(__file__).resolve().parents[1]/'assets'/'branding'
for name in ['logo','tray']:
 im=Image.new('RGBA',(256,256))
 d=ImageDraw.Draw(im)
 bg='#101d32' if name=='logo' else (0,0,0,0)
 if name=='logo':d.rounded_rectangle((0,0,255,255),60,bg)
 c='#52e3bd' if name=='logo' else 'white'
 d.ellipse((33,33,223,223),outline=c,width=13)
 d.ellipse((82,39,174,217),outline=c,width=8)
 for w,col in [(30,bg),(14,'white')]:d.line([(22,135),(83,135),(110,94),(139,163),(165,123),(231,123)],col,w,joint='curve')
 d.ellipse((221,113,241,133),'white')
 im.save(output/(name+'.ico'))
