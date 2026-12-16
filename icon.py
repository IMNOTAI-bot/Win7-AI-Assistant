from PIL import Image, ImageDraw

im = Image.new('RGBA', (256, 256))
d = ImageDraw.Draw(im)
d.rounded_rectangle((8, 8, 247, 247), 68, fill='#375BEA')
d.rounded_rectangle((52, 57, 203, 182), 44, fill='white')
d.polygon([(77, 163), (77, 208), (131, 169)], fill='white')
d.polygon([(127, 77), (139, 108), (171, 120), (139, 132), (127, 163), (115, 132), (83, 120), (115, 108)], fill='#375BEA')
im.save('app.ico', sizes=[(i, i) for i in (16, 20, 24, 32, 40, 48, 64, 128, 256)])
