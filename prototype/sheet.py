"""Contact sheet: python sheet.py out.png columns image..."""
import sys
from PIL import Image
out, cols, files = sys.argv[1], int(sys.argv[2]), sys.argv[3:]
w, h = 640, 360
s = Image.new("RGB", (cols * w, -(-len(files) // cols) * h))
for i, f in enumerate(files):
    s.paste(Image.open(f).convert("RGB").resize((w, h), Image.LANCZOS), (i % cols * w, i // cols * h))
s.save(out)
