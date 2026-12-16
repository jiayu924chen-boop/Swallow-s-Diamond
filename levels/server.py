"""Local, read-only project level API plus static editor. No third-party packages."""
import json
import re
import webbrowser
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit

ROOT = Path(__file__).resolve().parent
LEVELS = ROOT.parent / 'Assets' / 'Resources' / 'Data' / 'Levels'


class Handler(SimpleHTTPRequestHandler):
    def do_GET(self):
        if urlsplit(self.path).path == '/api/levels':
            try:
                entries = []
                for path in sorted(LEVELS.glob('*.json')):
                    match = re.search(r'(\d+)\D*$', path.stem)
                    if match:
                        entries.append({'number': int(match[1]), 'data': json.loads(path.read_text(encoding='utf-8-sig'))})
                payload = json.dumps(entries, ensure_ascii=False).encode('utf-8')
                self.send_response(200)
                self.send_header('Content-Type', 'application/json; charset=utf-8')
                self.send_header('Cache-Control', 'no-store')
                self.send_header('Content-Length', str(len(payload)))
                self.end_headers()
                self.wfile.write(payload)
            except (ValueError, OSError) as error:
                self.send_error(500, str(error))
        else:
            super().do_GET()


if __name__ == '__main__':
    import argparse
    parser = argparse.ArgumentParser()
    parser.add_argument('--no-browser', action='store_true')
    parser.add_argument('--port', type=int, default=8765)
    args = parser.parse_args()
    try:
        server = ThreadingHTTPServer(('127.0.0.1', args.port), partial(Handler, directory=str(ROOT)))
    except OSError as error:
        raise SystemExit(f'Cannot start local editor on port {args.port}: {error}. Close the previous editor server or use --port 8766.')
    url = f'http://127.0.0.1:{args.port}/'
    print(f'Diamond level editor: {url}', flush=True)
    if not args.no_browser:
        webbrowser.open(url)
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        server.server_close()
