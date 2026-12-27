"""Coordinate the local Live demo. Credentials come only from process environment."""
import json
import os
from pathlib import Path
import re
import socket
import subprocess
import sys
import threading
import time
import urllib.error
import urllib.request
from live_webhook_gateway import CALLBACK, create_server


def main():
    root = Path(__file__).resolve().parents[2]
    app_port, gateway_port = 5299, 5300
    database = 'QuanLyKTX_SePayLiveDemo_20261214'
    if os.environ.get('SePay__AllowedDatabase') != database or os.environ.get('SePay__Mode') != 'Live':
        raise RuntimeError('Use Run-SePayLiveDemo.ps1 with the isolated Live demo database.')
    executable = Path(os.environ['KTX_CLOUDFLARED'])
    assembly = root / 'bin/sepay-live-demo/QuanLyKTX.dll'
    if not executable.is_file() or not assembly.is_file():
        raise RuntimeError('Missing cloudflared or Live demo build.')
    for port in (app_port, gateway_port):
        with socket.socket() as probe:
            if probe.connect_ex(('127.0.0.1', port)) == 0:
                raise RuntimeError(f'Port {port} is already in use. Nothing was stopped.')
    state_dir = root / '.sepay-live'
    state_dir.mkdir(exist_ok=True)
    processes = []
    gateway = None
    app_log = (state_dir / 'app.log').open('w', encoding='utf-8')
    tunnel_log = (state_dir / 'tunnel.log').open('w', encoding='utf-8')
    stop_flag = threading.Event()
    flags = getattr(subprocess, 'CREATE_NO_WINDOW', 0)
    try:
        env = os.environ.copy()
        env.pop('KTX_CLOUDFLARED', None)
        app = subprocess.Popen(['dotnet', str(assembly), '--urls', f'http://127.0.0.1:{app_port}'],
                               cwd=root, env=env, stdout=app_log, stderr=subprocess.STDOUT, creationflags=flags)
        processes.append(app)
        opener = urllib.request.build_opener(urllib.request.ProxyHandler({}))
        for _ in range(80):
            if app.poll() is not None:
                raise RuntimeError('App stopped; inspect .sepay-live/app.log locally.')
            try:
                with opener.open(f'http://127.0.0.1:{app_port}/Auth/Login', timeout=2) as response:
                    if response.status == 200:
                        break
            except (OSError, urllib.error.URLError):
                stop_flag.wait(.5)
        else:
            raise RuntimeError('App startup timed out.')
        gateway = create_server(gateway_port, app_port)
        threading.Thread(target=gateway.serve_forever, daemon=True).start()
        # The tunnel child must not inherit webhook keys, Gemini keys or SQL settings.
        tunnel_env = {k: v for k, v in os.environ.items()
                      if not k.lower().startswith(('sepay', 'gemini', 'connectionstrings', 'ktx_'))}
        tunnel = subprocess.Popen([str(executable), 'tunnel', '--url', f'http://127.0.0.1:{gateway_port}',
                                   '--no-autoupdate', '--protocol', 'http2'],
                                  cwd=state_dir, env=tunnel_env, stdout=tunnel_log, stderr=subprocess.STDOUT,
                                  creationflags=flags)
        processes.append(tunnel)
        public_url = None
        for _ in range(120):
            if tunnel.poll() is not None:
                raise RuntimeError('Tunnel stopped; inspect .sepay-live/tunnel.log locally.')
            match = re.search(r'https://[a-z0-9-]+\.trycloudflare\.com',
                              (state_dir / 'tunnel.log').read_text(encoding='utf-8', errors='replace'))
            if match:
                public_url = match.group(0)
                break
            stop_flag.wait(.5)
        if not public_url:
            raise RuntimeError('No HTTPS callback URL was assigned.')
        info = {'database': database, 'localUrl': f'http://127.0.0.1:{app_port}',
                'callbackUrl': public_url + CALLBACK, 'appPid': app.pid, 'tunnelPid': tunnel.pid,
                'authentication': 'Hmac', 'mode': 'Live'}
        (state_dir / 'runtime.json').write_text(json.dumps(info, indent=2), encoding='utf-8')
        print('LIVE DEMO READY (real bank transfers; no simulated successful receipt)', flush=True)
        print('Local portal: ' + info['localUrl'], flush=True)
        print('SePay webhook URL: ' + info['callbackUrl'], flush=True)
        print('Only the signed payment callback is public. Keep this window open; Ctrl+C stops it.', flush=True)
        while all(p.poll() is None for p in processes):
            stop_flag.wait(2)
        raise RuntimeError('A Live demo process stopped.')
    finally:
        if gateway:
            gateway.shutdown()
            gateway.server_close()
        for process in reversed(processes):
            if process.poll() is None:
                process.terminate()
                try:
                    process.wait(timeout=8)
                except subprocess.TimeoutExpired:
                    process.kill()
                    process.wait()
        app_log.close()
        tunnel_log.close()


if __name__ == '__main__':
    try:
        main()
    except KeyboardInterrupt:
        print('Live demo stopped.')
    except Exception as error:
        print(f'Live demo could not continue: {error}', file=sys.stderr)
        sys.exit(1)
