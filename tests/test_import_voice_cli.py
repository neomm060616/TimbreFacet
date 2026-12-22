# -*- coding: utf-8 -*-
import os, pathlib, subprocess, sys, tempfile, unittest
ROOT = pathlib.Path(__file__).resolve().parents[1]
TOOL = ROOT / "tools" / "import_voice.py"

class ImportVoiceCliTests(unittest.TestCase):
    def run_tool(self, *args):
        return subprocess.run([sys.executable, "-I", "-B", str(TOOL)] + list(args), stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, encoding="utf-8", errors="replace")

    def test_invalid_extension(self):
        with tempfile.TemporaryDirectory() as d:
            src = pathlib.Path(d) / "x.txt"; src.write_text("x")
            r = self.run_tool(str(src), d)
            self.assertNotEqual(r.returncode, 0)
            self.assertIn("expected .index or .pth", r.stderr + r.stdout)

    def test_missing_source(self):
        with tempfile.TemporaryDirectory() as d:
            r = self.run_tool(os.path.join(d, "missing.index"), d)
            self.assertEqual(r.returncode, 2)

    def test_index_missing_dependency_or_structured_error(self):
        with tempfile.TemporaryDirectory() as d:
            src = pathlib.Path(d) / "fake.index"; src.write_bytes(b"not a faiss index")
            r = self.run_tool(str(src), d, "--sampling", "kmeans")
            # 10 = missing faiss; 2 = faiss present but unreadable fixture.
            self.assertIn(r.returncode, (10, 2))
            self.assertIn("import_voice:", r.stderr + r.stdout)

if __name__ == "__main__":
    unittest.main()
