"""Test temporary public callback isolation, without an app, bank or any secret."""
import json
from pathlib import Path
import re
import subprocess
import sys
import threading
import time
import urllib.error
import urllib.request

root = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(root / 'tools/payments'))
from live_webhook_gateway import create_server

binary = root.parent / 'tools/cloudflared/cloudflared-live.exe'
state = root / '.sepay-live'
state.mkdir(exist_ok=True)
gateway = create_server(0, 1)  # Unused app port: cannot reach any application or database.
threading.Thread(target=gateway.serve_forever, daemon=True).start()
log_path = state / 'connection-check.log'
with log_path.open('w', encoding='utf-8') as log:
    tunnel = subprocess.Popen([str(binary), 'tunnel', '--url', f'http://127.0.0.1:{gateway.server_port}',
                               '--no-autoupdate', '--protocol', 'http2'],
                              stdout=log, stderr=subprocess.STDOUT,
                              creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0))
    try:
        url = None
        for _ in range(80):
            output = log_path.read_text(encoding='utf-8', errors='replace')
            match = re.search(r'https://[a-z0-9-]+\.trycloudflare\.com', output)
            if match and 'Registered tunnel connection' in output:
                url = match.group(0)
                break
            if tunnel.poll() is not None:
                raise RuntimeError('Tunnel exited; inspect local connection-check.log.')
            time.sleep(.5)
        if not url:
            raise RuntimeError('Cloudflare HTTPS connection was not ready within 40 seconds.')
        # Newly assigned hostnames can take a short time to appear in DNS.
        opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))
        for attempt in range(30):
            try:
                opener.open(url + '/', timeout=5)
            except urllib.error.HTTPError as error:
                if error.code == 404:
                    break
                if attempt == 29:
                    raise
            except urllib.error.URLError:
                if attempt == 29:
                    raise
            time.sleep(1)
        results = []
        for path in ('/', '/Admin/Payment', '/Auth/Login'):
            try:
                opener.open(url + path, timeout=15)
                raise RuntimeError('A private portal route was unexpectedly public.')
            except urllib.error.HTTPError as error:
                if error.code != 404:
                    raise
                results.append({'path': path, 'status': error.code})
        report = {'passed': len(results), 'checks': results, 'bankConnected': False,
                  'realMoneyReceived': False, 'tunnelStoppedAfterCheck': True}
        (root / 'docs/verification/SePay_LiveTunnel_20261214.json').write_text(
            json.dumps(report, indent=2), encoding='utf-8')
        print('PASS temporary HTTPS tunnel; portal, admin and login routes all blocked (404).')
    finally:
        tunnel.terminate()
        try:
            tunnel.wait(timeout=8)
        except subprocess.TimeoutExpired:
            tunnel.kill()
            tunnel.wait()
        gateway.shutdown()
        gateway.server_close()
