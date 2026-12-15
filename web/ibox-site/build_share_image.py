"""Export the existing IBOX vector identity as a 1200 × 630 social preview PNG."""
from pathlib import Path
import xml.etree.ElementTree as ET

import fitz

assets = Path(__file__).resolve().parent / 'public' / 'assets'
logo = ET.parse(assets / 'app-icon.svg').getroot().find('{http://www.w3.org/2000/svg}g')
logo.set('transform', 'translate(175 222) scale(1.65)')
mark = ET.tostring(logo, encoding='unicode')
svg = f'''<svg xmlns="http://www.w3.org/2000/svg" width="1200" height="630" viewBox="0 0 1200 630">
<defs><radialGradient id="halo"><stop stop-color="#12315a"/><stop offset="1" stop-color="#080d16"/></radialGradient></defs>
<rect width="1200" height="630" fill="#080d16"/>
<rect x="36" y="36" width="1128" height="558" rx="30" fill="none" stroke="#26354b"/>
<text x="600" y="118" text-anchor="middle" font-family="Helvetica,Arial,sans-serif" font-size="16" letter-spacing="5" fill="#8ba7cd">THE OFFICIAL IBOX APP</text>
{mark}
<path d="M465 480h270" stroke="#31435e"/>
<text x="600" y="525" text-anchor="middle" font-family="Helvetica,Arial,sans-serif" font-size="22" letter-spacing="2" fill="#c4d0e1">WINDOWS  /  LINUX  /  ANDROID</text>
<text x="600" y="565" text-anchor="middle" font-family="Helvetica,Arial,sans-serif" font-size="16" letter-spacing="1" fill="#62aaff">ibox.jackidrive.ir</text>
</svg>'''
doc = fitz.open(stream=svg.encode(), filetype='svg')
pdf = fitz.open('pdf', doc.convert_to_pdf())
pixmap = pdf[0].get_pixmap(matrix=fitz.Matrix(1, 1), alpha=False)
assert (pixmap.width, pixmap.height) == (1200, 630)
pixmap.save(assets / 'ibox-share-v1.png')
print('Exported ibox-share-v1.png (1200 x 630)')
