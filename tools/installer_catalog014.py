"""Build the trusted, offline Setup inventory from exactly the staged resources.
The on-disk deployment list is never the authority for a path or a checksum.
"""
import hashlib
import sys
import os
import re
import stat
import tempfile
import zipfile
from pathlib import Path, PurePosixPath


def digest(stream):
    sha = hashlib.sha256()
    for block in iter(lambda: stream.read(1 << 20), b""):
        sha.update(block)
    return sha.hexdigest()


def create(portable, embedded, runtime, weights, out):
    rows = []
    seen = set()

    def validated(name):
        name = name.replace("\\", "/")
        rel = PurePosixPath(name)
        if (str(rel) != name or rel.is_absolute() or ".." in rel.parts or
                any(c in name for c in "\t\r\n:") or name.casefold() in seen):
            raise ValueError("unsafe or duplicate resource: " + name)
        if not rel.parts or any(part.endswith((" ", ".")) or
                                re.search(r'[<>"|?*\x00-\x1f]', part) or
                                re.fullmatch(r"(?i)(con|prn|aux|nul|com[1-9¹²³]|lpt[1-9¹²³])",
                                             part.split(".")[0].rstrip()) for part in rel.parts):
            raise ValueError("invalid resource name: " + name)
        return name

    def local_path(name):
        path = portable / name
        if path.resolve(strict=True) != path.absolute() or not path.is_file():
            raise ValueError("redirected staging resource: " + name)
        return path

    def add(kind, name, length, checksum):
        seen.add(name.casefold())
        rows.append(f"{kind}\t{checksum}\t{length}\t{name}\n")

    for name in embedded.read_text(encoding="utf-8-sig").splitlines():
        name = validated(name)
        path = local_path(name)
        with path.open("rb") as src:
            add("main", name, path.stat().st_size, digest(src))
    for archive, prefix in ((runtime, "runtime/python/"), (weights, "assets/pymss_weights/")):
        staged = {p.relative_to(portable).as_posix() for p in (portable / prefix).rglob("*")
                  if p.is_file() and "__pycache__" not in p.parts and p.suffix.lower() != ".pyc"}
        if not staged:
            raise ValueError("empty staged package: " + prefix)
        with zipfile.ZipFile(archive) as pack:
            for entry in pack.infolist():
                if (entry.orig_filename != entry.filename or entry.is_dir() or stat.S_ISLNK(entry.external_attr >> 16) or
                        not entry.filename.startswith(prefix) or validated(entry.filename) not in staged):
                    raise ValueError(entry.filename)
                staged.remove(entry.filename)
                path = local_path(entry.filename)
                with pack.open(entry) as src:
                    checksum = digest(src)
                with path.open("rb") as src:
                    if path.stat().st_size != entry.file_size or digest(src) != checksum:
                        raise ValueError("package differs from staging: " + entry.filename)
                add("pack", entry.filename, entry.file_size, checksum)
        if staged:
            raise ValueError("pack omitted staged files: " + repr(sorted(staged)[:5]))
    with tempfile.TemporaryDirectory(dir=out.parent) as work:
        tmp = Path(work) / out.name
        with tmp.open("x", encoding="utf-8", newline="\n") as output:
            output.writelines(rows)
            output.write(Path(__file__).with_name("legacy-installer014.tsv").read_text(encoding="utf-8-sig"))
        os.replace(tmp, out)
    print("Setup verified content inventory:", len(rows), "files")


if __name__ == "__main__":
    create(*map(Path, sys.argv[1:]))
