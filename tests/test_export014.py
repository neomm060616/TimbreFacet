"""Test safe replacement, cross-experiment isolation and format selection."""
import importlib.util
import os
from pathlib import Path
import tempfile
import unittest


def tool(name):
    source = Path(__file__).resolve().parents[1] / "tools" / (name + ".py")
    spec = importlib.util.spec_from_file_location(name, source)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class ExportIsolation014(unittest.TestCase):
    def test_alias_not_modified(self):
        importer = tool("import_voice")
        with tempfile.TemporaryDirectory() as tmp:
            original = Path(tmp) / "original"
            alias = Path(tmp) / "features.f32"
            original.write_bytes(b"shared")
            os.link(original, alias)
            importer.atomic_write_bytes(alias, b"updated")
            self.assertEqual(original.read_bytes(), b"shared")
            self.assertEqual(alias.read_bytes(), b"updated")
            self.assertFalse(os.path.samefile(alias, original))

    def test_index_belongs_to_this_experiment(self):
        worker = tool("rvc_train_worker")
        with tempfile.TemporaryDirectory() as tmp:
            exp = "rc2 单人[1]"
            def name(prefix, suffix=""):
                return prefix + "_added_IVF7_Flat_nprobe_1_" + prefix + "_v2" + suffix + ".index"
            single = name(exp)
            speaker = name(exp, "_spkid1")
            for path in [single, speaker, name("unrelated"), name(exp+"extra", "_spkid1"), name("other", "_spkid1")]:
                (Path(tmp)/path).touch()
            for multi, expected in [(True, speaker), (False, single)]:
                self.assertEqual(worker.experiment_indexes(tmp, exp, "v2", multi), [str(Path(tmp)/expected)])
                self.assertEqual(worker.experiment_indexes(tmp, exp, "v1", multi), [])


if __name__ == "__main__":
    unittest.main()
