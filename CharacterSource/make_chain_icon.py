#!/usr/bin/env python3
"""Draws the picture of the chain attack: one hit that jumps on to a second one. Usage: make_chain_icon.py <file>"""
import sys
from PIL import Image, ImageDraw
S = 1024; im = Image.new('RGBA', (S, S), (255, 255, 255, 0)); d = ImageDraw.Draw(im); W = (255, 255, 255, 255)
a, b = (270, 720), (760, 300)
line = [a, (420, 440), (560, 620), b]
d.line(line, fill=W, width=74, joint='curve')
for p in line[1:3]: d.ellipse([p[0]-37, p[1]-37, p[0]+37, p[1]+37], fill=W)
for (x, y), r in ((a, 165), (b, 130)): d.ellipse([x-r, y-r, x+r, y+r], fill=W)
im.resize((128, 128), Image.LANCZOS).save(sys.argv[1])
