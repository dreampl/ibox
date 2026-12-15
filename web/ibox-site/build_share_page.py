"""Give Telegram a distinct share URL while retaining the homepage's canonical URL."""
from pathlib import Path

public = Path(__file__).resolve().parent / 'public'
html = (public / 'index.html').read_text(encoding='utf-8')
html = html.replace('property="og:url" content="https://ibox.jackidrive.ir/"',
                    'property="og:url" content="https://ibox.jackidrive.ir/app/"')
target = public / 'app' / 'index.html'
target.parent.mkdir(parents=True, exist_ok=True)
target.write_text(html, encoding='utf-8', newline='\n')
print('Built /app/ share page; canonical homepage retained.')
