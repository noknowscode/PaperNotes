"""Derive MartianMono-Sheet.ttf: vertical metrics tuned so the natural line
box IS the 28px ruled grid at 14px (2.0em), baseline low so glyphs sit on
the rule. Used by the mobile whole-sheet editor - no line-height hacks."""
import sys
from fontTools.ttLib import TTFont

SRC = r"C:\Users\Platform006\PaperNotes\PaperNotes\Assets\Fonts\MartianMono-Regular.ttf"
DST = r"C:\Users\Platform006\PaperNotes\PaperNotes\Assets\Fonts\MartianMono-Sheet.ttf"
ASCENT = int(sys.argv[1]) if len(sys.argv) > 1 else 1750
DESCENT = 2000 - ASCENT  # keep the sum = 2.0em

f = TTFont(SRC)

hhea = f["hhea"]
hhea.ascent = ASCENT
hhea.descent = -DESCENT
hhea.lineGap = 0

os2 = f["OS/2"]
os2.sTypoAscender = ASCENT
os2.sTypoDescender = -DESCENT
os2.sTypoLineGap = 0
os2.usWinAscent = max(ASCENT, os2.usWinAscent)
os2.usWinDescent = max(DESCENT, os2.usWinDescent)
os2.fsSelection |= 1 << 7  # USE_TYPO_METRICS

FAMILY = "Martian Mono Sheet"
name = f["name"]
for rec in name.names:
    if rec.nameID in (1, 16):
        name.setName(FAMILY, rec.nameID, rec.platformID, rec.platEncID, rec.langID)
    elif rec.nameID == 4:
        name.setName(FAMILY + " Regular", rec.nameID, rec.platformID, rec.platEncID, rec.langID)
    elif rec.nameID == 6:
        name.setName("MartianMonoSheet-Regular", rec.nameID, rec.platformID, rec.platEncID, rec.langID)

f.save(DST)
print(f"saved {DST}: ascent {ASCENT}, descent -{DESCENT}, line = 2.0em")
