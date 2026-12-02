"""Build the compact, local MayDock text index from public CSV name datasets.

Usage: python tools/Generate-MayDockCategoryIndex.py OUTPUT APP_CSV GAME_CSV...
Sources and licensing information are in docs/maydock-category-index.md.
"""
import csv
import gzip
import io
import pathlib
import sys
import unicodedata


def key(value):
    normal = unicodedata.normalize("NFKC", value).upper()
    name = "".join(ch for ch in normal if ch.isalnum())
    return name if 3 <= len(name) <= 180 else None


def read(path, column):
    with open(path, encoding="utf-8-sig", newline="") as source:
        for row in csv.DictReader(source):
            result = key(row.get(column) or "")
            if result:
                yield result


def main():
    if len(sys.argv) < 4:
        raise SystemExit(__doc__)
    destination = pathlib.Path(sys.argv[1])
    apps = set(read(sys.argv[2], "Name"))
    games = set()
    for source in sys.argv[3:]:
        games.update(read(source, "name"))
    destination.parent.mkdir(parents=True, exist_ok=True)
    with destination.open("wb") as raw:
        with gzip.GzipFile(fileobj=raw, mode="wb", mtime=0, compresslevel=9) as compressed:
            with io.TextIOWrapper(compressed, encoding="utf-8", newline="\n") as output:
                for category, values in (("A", apps), ("G", games)):
                    for name in sorted(values):
                        output.write(f"{category}\t{name}\n")
    print(f"{len(apps)} distinct application aliases; {len(games)} distinct game aliases; {destination.stat().st_size} compressed bytes")


if __name__ == "__main__":
    main()
