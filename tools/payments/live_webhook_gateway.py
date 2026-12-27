"""Expose only the signed SePay Live callback, never the local portal."""
import http.client
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

CALLBACK = '/api/payments/sepay/live'
MAX_BODY = 16384


def make_handler(app_port):
    class Handler(BaseHTTPRequestHandler):
        protocol_version = 'HTTP/1.1'

        def reply(self, status):
            body = b'{"success":true}' if 200 <= status < 300 else b'{"success":false}'
            self.send_response(status)
            self.send_header('Content-Type', 'application/json')
            self.send_header('Cache-Control', 'no-store')
            self.send_header('Content-Length', str(len(body)))
            self.send_header('Connection', 'close')
            self.end_headers()
            self.wfile.write(body)
            self.close_connection = True

        def do_POST(self):
            if self.path != CALLBACK:
                return self.reply(404)
            lengths = self.headers.get_all('Content-Length', [])
            if self.headers.get('Transfer-Encoding') or len(lengths) != 1:
                return self.reply(400)
            try:
                length = int(lengths[0])
            except ValueError:
                return self.reply(400)
            if not 0 < length <= MAX_BODY:
                return self.reply(413)
            if self.headers.get('Content-Type', '').split(';')[0].strip().lower() != 'application/json':
                return self.reply(415)
            # Do not forward cookies, bearer tokens, host or proxy headers.
            forwarded = {'Content-Type': 'application/json'}
            for name in ('X-SePay-Timestamp', 'X-SePay-Signature'):
                values = self.headers.get_all(name, [])
                if len(values) != 1 or len(values[0]) > 100:
                    return self.reply(401)
                forwarded[name] = values[0]
            self.connection.settimeout(10)
            upstream = http.client.HTTPConnection('127.0.0.1', app_port, timeout=12)
            try:
                body = self.rfile.read(length)
                if len(body) != length:
                    return self.reply(400)
                upstream.request('POST', CALLBACK, body=body, headers=forwarded)
                response = upstream.getresponse()
                status = response.status
                # Return only the outcome, never upstream error pages or personal data.
                self.reply(status if status in (200, 201, 400, 401, 413, 415, 503) else 502)
            except (OSError, http.client.HTTPException):
                self.reply(503)
            finally:
                upstream.close()

        def do_GET(self):
            self.reply(404)

        do_HEAD = do_GET
        do_PUT = do_GET
        do_PATCH = do_GET
        do_DELETE = do_GET
        do_OPTIONS = do_GET

        def log_message(self, *args):
            pass  # No request body, signature, bank account or query logging.

    return Handler


def create_server(port, app_port):
    return ThreadingHTTPServer(('127.0.0.1', port), make_handler(app_port))
