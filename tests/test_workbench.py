# -*- coding: utf-8 -*-
"""Stdlib-only regression tests for webui/workbench.py (v0.1.2)."""
import hashlib
import http.client
import importlib.util
import json
import os
import pathlib
import sys
import tempfile
import threading
import time
import unittest
import urllib.request

ROOT = pathlib.Path(__file__).resolve().parents[1]
SPEC = importlib.util.spec_from_file_location("tf_workbench", str(ROOT / "webui" / "workbench.py"))
wb = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(wb)


class WorkbenchTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tmp = tempfile.TemporaryDirectory()
        root = pathlib.Path(cls.tmp.name)
        (root / "webui" / "_temp").mkdir(parents=True)
        (root / "models" / "rvc").mkdir(parents=True)
        (root / "tools").mkdir()
        (root / "VERSION").write_text("0.1.2\n", encoding="utf-8")
        wb.CFG.update(root=str(root), models=str(root / "models" / "rvc"), webui=str(root / "webui"))
        cls.root = root
        model = root / "models" / "rvc" / "testvoice"
        model.mkdir()
        (model / "voice.onnx").write_bytes(b"x")
        (model / "content.onnx").write_bytes(b"x")
        (model / "features.f32").write_bytes(b"\x00" * (3072 * 2))
        (model / "features.meta.json").write_text(json.dumps({"sampling": "uniform", "savedRows": 2}), encoding="utf-8")
        wb.JOBS.clear()
        cls.server = wb.ThreadingHTTPServer(("127.0.0.1", 0), wb.Handler)
        cls.port = cls.server.server_port
        cls.thread = threading.Thread(target=cls.server.serve_forever, daemon=True)
        cls.thread.start()

    @classmethod
    def tearDownClass(cls):
        cls.server.shutdown()
        cls.server.server_close()
        cls.tmp.cleanup()

    def get(self, path):
        return urllib.request.urlopen("http://127.0.0.1:%d%s" % (self.port, path), timeout=20)

    def test_health_and_status(self):
        data = json.loads(self.get("/health").read().decode())
        self.assertTrue(data["ok"])
        self.assertEqual(data["app"], "TimbreFacet")
        self.assertEqual(data["version"], "0.1.2")
        st = json.loads(self.get("/api/status").read().decode())
        self.assertIn("checks", st)
        self.assertIn("rvcBackendDir", st)
        self.assertIn("modelsList", st)

    def test_host_header_403(self):
        conn = http.client.HTTPConnection("127.0.0.1", self.port, timeout=10)
        conn.putrequest("GET", "/health", skip_host=True)
        conn.putheader("Host", "evil.example")
        conn.endheaders()
        r = conn.getresponse()
        self.assertEqual(r.status, 403)
        r.read()
        conn.close()

    def test_origin_403(self):
        req = urllib.request.Request("http://127.0.0.1:%d/api/cleanup_temp" % self.port, data=b"{}",
                                     headers={"Content-Type": "application/json", "Origin": "http://evil.example"})
        try:
            urllib.request.urlopen(req, timeout=10)
            self.fail("expected 403")
        except urllib.error.HTTPError as e:
            self.assertEqual(e.code, 403)

    def test_temp_traversal_404(self):
        for path in ["/temp/..%2fhealth.wav", "/temp/%2e%2e%2fhealth.wav", "/temp/a/b.wav", "/temp/notwav.txt"]:
            try:
                self.get(path)
                self.fail("expected 404 for " + path)
            except urllib.error.HTTPError as e:
                self.assertEqual(e.code, 404)

    def test_temp_cleanup_ttl_and_capacity(self):
        temp = self.root / "webui" / "_temp"
        old = temp / "old.wav"
        old.write_bytes(b"x" * 100)
        os.utime(str(old), (time.time() - 90000, time.time() - 90000))
        res = wb.cleanup_temp(max_age_hours=1, max_total_mb=500)
        self.assertFalse(old.exists())
        self.assertGreaterEqual(res["removedFiles"], 1)
        big = temp / "big.wav"
        big.write_bytes(b"x" * (2 * 1024 * 1024))
        res2 = wb.cleanup_temp(max_age_hours=24, max_total_mb=1)
        self.assertFalse(big.exists())

    def test_model_index_meta(self):
        models = wb.model_dirs()
        self.assertTrue(any(m["name"] == "testvoice" and m["indexRows"] == 2 and m["indexMeta"].get("sampling") == "uniform" for m in models))

    def test_job_lifecycle_and_409(self):
        started = []

        def slow(j):
            started.append(1)
            time.sleep(3)
            return "ok"

        jid = wb.start_job("import_index", slow)
        self.assertTrue(jid)
        time.sleep(0.2)
        self.assertIsNone(wb.start_job("import_pth", slow))
        self.assertIn(wb.JOBS[jid]["status"], ("running", "completed"))
        wb.job_cancel(jid)
        time.sleep(0.2)
        pub = wb.job_public(wb.JOBS[jid])
        self.assertEqual(pub["status"], "cancelled")
        self.assertIn("id", pub)
        self.assertNotIn("cancelEvent", pub)
        # cleanup any remaining jobs so other tests are independent
        wb.JOBS.clear()

    def test_dual_workbench_identical(self):
        a = hashlib.sha256((ROOT / "webui" / "workbench.py").read_bytes()).hexdigest()
        b = hashlib.sha256((ROOT / "tools" / "workbench.py").read_bytes()).hexdigest()
        self.assertEqual(a, b)

    def test_html_has_escaping_and_jobs(self):
        html = wb.INDEX_HTML
        self.assertIn("function esc", html)
        self.assertIn("/api/jobs", html)
        self.assertIn("/api/status", html)


if __name__ == "__main__":
    unittest.main()
