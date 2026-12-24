"""Build the trusted, offline Setup inventory from exactly the staged resources.
The on-disk deployment list is never the authority for a path or a checksum.
"""
import hashlib
import sys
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

    def add(kind, name, length, checksum):
        name = name.replace("\\", "/")
        rel = PurePosixPath(name)
        if (str(rel) != name or rel.is_absolute() or ".." in rel.parts or
                any(c in name for c in "\t\r\n:") or name.casefold() in seen):
            raise ValueError("unsafe or duplicate resource: " + name)
        seen.add(name.casefold())
        rows.append(f"{kind}\t{checksum}\t{length}\t{name}\n")

    for name in embedded.read_text(encoding="utf-8-sig").splitlines():
        path = portable / name
        with path.open("rb") as src:
            add("main", name, path.stat().st_size, digest(src))
    for archive, prefix in ((runtime, "runtime/python/"), (weights, "assets/pymss_weights/")):
        with zipfile.ZipFile(archive) as pack:
            for entry in pack.infolist():
                if entry.is_dir() or not entry.filename.startswith(prefix):
                    raise ValueError(entry.filename)
                path = portable / entry.filename
                with pack.open(entry) as src:
                    checksum = digest(src)
                with path.open("rb") as src:
                    if path.stat().st_size != entry.file_size or digest(src) != checksum:
                        raise ValueError("package differs from staging: " + entry.filename)
                add("pack", entry.filename, entry.file_size, checksum)
    with out.open("w", encoding="utf-8", newline="\n") as output:
        output.writelines(rows)
        output.write(Path(__file__).with_name("legacy-installer014.tsv").read_text(encoding="utf-8-sig"))
    print("Setup verified content inventory:", len(rows), "files")


if __name__ == "__main__":
    create(*map(Path, sys.argv[1:]))
