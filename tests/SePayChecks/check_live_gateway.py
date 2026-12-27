"""Offline HTTP checks: public callback gateway must never expose the portal."""
import http.client
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
import sys
import threading
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / 'tools/payments'))
from live_webhook_gateway import CALLBACK, create_server


class Upstream(BaseHTTPRequestHandler):
    received = []
    response_status = 201

    def do_POST(self):
        type(self).received.append((self.path, self.rfile.read(int(self.headers['Content-Length'])), dict(self.headers)))
        self.send_response(type(self).response_status)
        self.end_headers()
        self.wfile.write(b'PRIVATE UPSTREAM BODY MUST NOT ESCAPE')

    def log_message(self, *args):
        pass


class GatewayTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.upstream = ThreadingHTTPServer(('127.0.0.1', 0), Upstream)
        cls.gateway = create_server(0, cls.upstream.server_port)
        for server in (cls.upstream, cls.gateway):
            threading.Thread(target=server.serve_forever, daemon=True).start()

    @classmethod
    def tearDownClass(cls):
        for server in (cls.gateway, cls.upstream):
            server.shutdown()
            server.server_close()

    def request(self, method, path, body=b'{}', headers=None):
        conn = http.client.HTTPConnection('127.0.0.1', self.gateway.server_port, timeout=5)
        try:
            conn.request(method, path, body=body, headers=headers or {})
            response = conn.getresponse()
            return response.status, response.read()
        finally:
            conn.close()

    def headers(self):
        return {'Content-Type': 'application/json', 'X-SePay-Timestamp': '1234567890',
                'X-SePay-Signature': 'sha256=' + 'a' * 64}

    def test_only_exact_post_callback_is_public(self):
        before = len(Upstream.received)
        for method, path in [('GET', '/'), ('GET', '/Auth/Login'), ('POST', '/Admin/Payment'),
                             ('POST', CALLBACK + '?x=1'), ('POST', '/api/payments/sepay/test'),
                             ('PUT', CALLBACK), ('GET', CALLBACK)]:
            self.assertEqual(self.request(method, path)[0], 404)
        self.assertEqual(len(Upstream.received), before)

    def test_body_bytes_and_signatures_are_preserved_but_cookies_are_removed(self):
        body = '{"content":"Nội dung ngân hàng", "id":7}'.encode('utf-8')
        headers = self.headers() | {'Cookie': 'private-cookie', 'Authorization': 'Bearer private',
                                    'X-Forwarded-Host': 'attacker.invalid'}
        status, response_body = self.request('POST', CALLBACK, body, headers)
        self.assertEqual((status, response_body), (201, b'{"success":true}'))
        path, received, forwarded = Upstream.received[-1]
        self.assertEqual((path, received), (CALLBACK, body))
        self.assertEqual(forwarded['X-SePay-Signature'], headers['X-SePay-Signature'])
        for name in ('Cookie', 'Authorization', 'X-Forwarded-Host'):
            self.assertNotIn(name, forwarded)

    def test_unsigned_wrong_content_type_and_oversized_requests_do_not_reach_app(self):
        before = len(Upstream.received)
        self.assertEqual(self.request('POST', CALLBACK, headers={'Content-Type': 'application/json'})[0], 401)
        self.assertEqual(self.request('POST', CALLBACK, headers=self.headers() | {'Content-Type': 'text/plain'})[0], 415)
        self.assertEqual(self.request('POST', CALLBACK, b'x' * 16385, self.headers())[0], 413)
        self.assertEqual(len(Upstream.received), before)

    def test_upstream_failures_never_return_success_or_private_error_page(self):
        try:
            for upstream_status, expected in [(401, 401), (503, 503), (500, 502), (302, 502)]:
                Upstream.response_status = upstream_status
                status, body = self.request('POST', CALLBACK, headers=self.headers())
                self.assertEqual((status, body), (expected, b'{"success":false}'))
        finally:
            Upstream.response_status = 201


if __name__ == '__main__':
    unittest.main(verbosity=2)
