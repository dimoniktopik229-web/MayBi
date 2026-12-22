#!/usr/bin/env python3
"""Build the graphify code graph of MayBi and add the knowledge from docs/code-map to it.

No LLM and no network: graphify parses the code, this script links the map text to it.
Result: <repo>/graphify-out/graph.json (ignored by git).

    python tools/code-map/build.py [--repo PATH] [--map PATH] [--graphify EXE] [--background]

Only one build runs at a time, and it shares graphify's own lock, so `graphify update` waits too.
A failed or interrupted build puts the previous graph back.
"""
import argparse
import collections
import contextlib
import errno
import json
import os
import re
import shutil
import subprocess
import sys
import time
from pathlib import Path

try:
    import fcntl
except ImportError:
    fcntl = None
    import msvcrt

HERE = Path(__file__).resolve().parent
CODE_EXT = (".cs", ".cpp", ".h", ".xaml", ".json", ".ps1", ".py", ".yml", ".csproj", ".ico", ".md")
PREFIX = "mapx_"
# Requests left by a build or a graphify hook that found the lock taken (names from graphify.watch).
PENDING = (".pending_full", ".pending_changes", ".pending_incremental")
SNAPSHOT = "previous"     # copy of graphify-out's files from before the last build
BUILDING = ".map-build"   # exists while a build runs; left behind only if it was killed


class Graph:
    def __init__(self, data):
        self.data = data
        # Drop an earlier overlay so the script can run again on the same graph.
        data["nodes"] = [n for n in data["nodes"] if n.get("_origin") != "map"]
        data["links"] = [e for e in data["links"] if e.get("_origin") != "map"]
        self.files = {}
        self.symbols = collections.defaultdict(list)
        for n in data["nodes"]:
            source = n.get("source_file") or ""
            if source and n["label"] == source.rsplit("/", 1)[-1]:
                self.files[source] = n["id"]
            name = n["label"].strip(".").removesuffix("()")
            self.symbols[name].append(n)
        self.seen = set()
        self.labels = set()
        self.missing = collections.Counter()

    def node(self, key, label, source, line):
        ident = PREFIX + key
        # graphify merges nodes with equal labels, which then blocks `graphify update`.
        if label.lower() in self.labels:
            label = f"{label} ({key})"
        self.labels.add(label.lower())
        self.data["nodes"].append({
            "id": ident, "label": label, "norm_label": label.lower(), "file_type": "concept",
            "source_file": source, "source_location": f"L{line}", "_origin": "map", "community": 100000,
        })
        return ident

    def edge(self, source, target, relation, where, line):
        if source == target or (source, target, relation) in self.seen:
            return
        self.seen.add((source, target, relation))
        self.data["links"].append({
            "source": source, "target": target, "relation": relation, "confidence": "EXTRACTED",
            "confidence_score": 1.0, "weight": 1.0, "source_file": where,
            "source_location": f"L{line}", "_origin": "map",
        })

    def find_files(self, ref):
        ref = ref.replace("\\", "/").removeprefix("src/MayBi/").strip("/")
        pattern = "(^|/)" + re.escape(ref).replace(r"\*", "[^/]*") + "$"
        return [i for path, i in self.files.items() if re.search(pattern, path)]

    def resolve(self, text):
        """Return ids of the files and symbols named in `backticks`."""
        found = []
        for ref in re.findall(r"`([^`\n]+)`", text):
            ref = re.sub(r"(:\d+(-\d+)?)$", "", ref.strip())
            if not ref or ref.startswith((":", "--", "%", "http")) or " " in ref:
                continue
            if ref.endswith(("/", "/*")):
                folder = ref.rstrip("*").strip("/")
                hits = [i for p, i in self.files.items() if f"/{folder}/" in "/" + p]
            elif ref.endswith(CODE_EXT) or "/" in ref:
                hits = self.find_files(ref) or self.find_files(ref + ".cs")
            else:
                hits = self.find_symbol(ref.removesuffix("()"))
            if not hits and re.fullmatch(r"[\w./*]+\.(cs|cpp|h|xaml|ps1)", ref):
                self.missing[ref] += 1
            found += hits[:40]
        return list(dict.fromkeys(found))

    def find_symbol(self, ref):
        owner, _, name = ref.rpartition(".")
        nodes = self.symbols.get(name, [])
        if owner:
            owner = owner.rsplit(".", 1)[-1].lower()
            nodes = [n for n in nodes if owner in n["id"] or owner in (n.get("source_file") or "").lower()]
        else:
            # A bare name is only trusted when it is unambiguous.
            if len(nodes) > 3 or len(name) < 5:
                return []
        return [n["id"] for n in nodes if n.get("_origin") != "map"][:3]


def add_map(g, folder, rel):
    def lines(name):
        return (folder / name).read_text(encoding="utf-8").splitlines()

    # Parts of the app: the summary table and the detailed sections.
    text = lines("CODEBASE_MAP.md")
    where = f"{rel}/CODEBASE_MAP.md"
    heads = {m[1]: (i, m[2]) for i, line in enumerate(text, 1)
             if (m := re.match(r"### (mp\d+)\. (.+)", line))}
    parts = {}
    for i, line in enumerate(text, 1):
        m = re.match(r"\| \[(mp\d+)\]\(#mp\d+\) \| ([^|]+) \| ([^|]+) \| (.+) \|$", line)
        if m:
            key, name, what, files = (s.strip() for s in m.groups())
            parts[key] = g.node(key, f"{key} {name}: {what}", where, heads.get(key, (i,))[0])
            for target in g.resolve(files):
                g.edge(parts[key], target, "main_file_of_part", where, i)
    current, tasks = None, False
    for i, line in enumerate(text, 1):
        if line.startswith("## "):
            current, tasks = None, line.startswith("## 5.")
        elif m := re.match(r"### (mp\d+)\.|\*\*\[(mp\d+)\.", line):
            current = m[1] or m[2]
        elif current in parts and tasks and line.startswith("- "):
            label = re.sub(r"`", "", line[2:])
            task = g.node(f"task{i}", "Где менять: " + label[:220], where, i)
            g.edge(parts[current], task, "how_to_change", where, i)
            for target in g.resolve(line):
                g.edge(task, target, "change_here", where, i)
        elif current in parts and not tasks:
            for target in g.resolve(line):
                g.edge(parts[current], target, "part_covers", where, i)

    # Settings plan items.
    where = f"{rel}/plan-links.md"
    current = None
    for i, line in enumerate(lines("plan-links.md"), 1):
        if m := re.match(r"## (mp\d+)\.", line):
            current = m[1]
        elif current in parts and line.startswith("- ") and not re.search(r"см\. mp\d+\.$", line):
            label = re.sub(r"[`*]", "", line[2:])
            item = g.node(f"plan{i}", "План " + label[:220], where, i)
            g.edge(parts[current], item, "plan_item", where, i)
            for target in g.resolve(line):
                g.edge(item, target, "plan_touches", where, i)

    # Look of each surface.
    where = f"{rel}/DESIGN_MAP.md"
    in_table = False
    for i, line in enumerate(lines("DESIGN_MAP.md"), 1):
        if line.startswith("## "):
            in_table = line.startswith("## 2.")
        elif in_table and line.startswith("| ") and "`" in line:
            cells = [c.strip() for c in line.strip("|").split("|")]
            row = g.node(f"design{i}", f"Дизайн: {cells[0]}: {cells[2]}"[:220], where, i)
            for target in g.resolve(cells[1]):
                g.edge(row, target, "design_of", where, i)



def add_settings(g, repo):
    """Which settings page edits each key and which code reads it, taken from the current code."""
    where = "graphify-out/SETTINGS_KEYS.md"
    subprocess.run([sys.executable, str(HERE / "settings_keys.py"), str(repo / "src" / "MayBi"),
                    str(repo / where)], check=True, stdout=subprocess.DEVNULL)
    declared = None
    for i, line in enumerate((repo / where).read_text(encoding="utf-8").splitlines(), 1):
        if m := re.match(r"## (.+\.cs)", line):
            declared = m[1].strip()
        elif declared and line.startswith("| `"):
            cells = [c.strip() for c in line.strip("|").split("|")]
            if len(cells) < 5:
                continue
            key = cells[0].strip("`")
            nodes = [n["id"] for n in g.symbols.get(key, [])
                     if (n.get("source_file") or "").endswith(declared)]
            if not nodes:
                g.missing[f"key {key}"] += 1
                continue
            for cell, relation in ((cells[-2], "edited_in"), (cells[-1], "read_by")):
                for target in g.resolve(cell):
                    g.edge(nodes[0], target, relation, where, i)


def add_notes(g, folder, rel):
    """NOTES.md: decisions and descriptions that the code does not say, one per line."""
    path = folder / "NOTES.md"
    if not path.exists():
        return
    for i, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        if line.startswith("- "):
            note = g.node(f"note{i}", "Заметка: " + line[2:].replace("`", "")[:400], f"{rel}/NOTES.md", i)
            for target in g.resolve(line):
                g.edge(note, target, "note_about", f"{rel}/NOTES.md", i)


@contextlib.contextmanager
def rebuild_lock(out, wait):
    """The lock of graphify.watch._rebuild_lock: same file, same byte. Yields False if it is taken."""
    path = out / ".rebuild.lock"
    while True:
        handle = open(path, "a+", encoding="utf-8")
        try:
            if fcntl:
                fcntl.flock(handle.fileno(), fcntl.LOCK_EX | fcntl.LOCK_NB)
                # The previous owner deletes the file on release: make sure this is still the live one.
                taken = not path.exists() or os.fstat(handle.fileno()).st_ino != path.stat().st_ino
            else:
                handle.seek(4096)
                msvcrt.locking(handle.fileno(), msvcrt.LK_NBLCK, 1)
                taken = False
        except OSError as error:
            if error.errno not in (errno.EACCES, errno.EAGAIN, errno.EDEADLK):
                handle.close()
                raise
            taken = True
        if not taken:
            break
        handle.close()
        if not wait:
            yield False
            return
        time.sleep(0.2)
    try:
        handle.seek(0)
        handle.truncate()
        handle.write(f"{os.getpid()}\n")
        handle.flush()
        yield True
    finally:
        if fcntl:
            path.unlink(missing_ok=True)
            handle.close()
        else:
            handle.seek(4096)
            msvcrt.locking(handle.fileno(), msvcrt.LK_UNLCK, 1)
            handle.close()
            with contextlib.suppress(OSError):
                path.unlink()


def replace(source, target):
    """os.replace, but Windows refuses while someone reads the target, so try for a few seconds."""
    for attempt in range(20):
        try:
            return os.replace(source, target)
        except PermissionError:
            if attempt == 19:
                raise
            time.sleep(0.5)


def state_files(folder):
    """The graph and what graphify keeps next to it. The manifest must match the graph."""
    skip = {".rebuild.lock", BUILDING, "build.log", *PENDING}
    return [f for f in folder.iterdir() if f.is_file() and f.name not in skip]


def save_snapshot(out):
    fresh = out / (SNAPSHOT + ".new")
    shutil.rmtree(fresh, ignore_errors=True)
    fresh.mkdir()
    for f in state_files(out):
        shutil.copy2(f, fresh / f.name)
    shutil.rmtree(out / SNAPSHOT, ignore_errors=True)
    replace(fresh, out / SNAPSHOT)


def restore_snapshot(out):
    saved = out / SNAPSHOT
    if not (saved / "graph.json").exists():
        return False
    names = {f.name for f in state_files(saved)}
    for f in state_files(out):
        if f.name not in names:
            f.unlink()
    for name in names:
        shutil.copy2(saved / name, out / (name + ".tmp"))
        replace(out / (name + ".tmp"), out / name)
    return True


def build(exe, repo, folder, out):
    # Dedup can make a correct graph a few nodes smaller than the one a graphify hook wrote.
    subprocess.run([exe, "extract", str(repo), "--code-only", "--allow-dedup-shrink"], check=True)

    path = out / "graph.json"
    data = json.loads(path.read_text(encoding="utf-8"))
    g = Graph(data)
    rel = folder.relative_to(repo).as_posix() if folder.is_relative_to(repo) else folder.as_posix()
    add_map(g, folder, rel)
    add_settings(g, repo)
    add_notes(g, folder, rel)
    added = sum(n.get("_origin") == "map" for n in data["nodes"])
    links = sum(e.get("_origin") == "map" for e in data["links"])
    if not added or not links:
        raise RuntimeError("no map nodes or links were added")
    draft = out / "graph.json.tmp"
    draft.write_text(json.dumps(data, ensure_ascii=False), encoding="utf-8")
    replace(draft, path)

    print(f"map: added {added} nodes and {links} links to {path}")
    if g.missing:
        print(f"map: {len(g.missing)} names from the map are not in this code, e.g. "
              + ", ".join(list(g.missing)[:8]))


def safe_build(exe, repo, folder, out):
    """Build under the lock. On failure or after a killed build, go back to the previous graph."""
    marker = out / BUILDING
    if marker.exists():
        print("map: the last build was interrupted, "
              + ("previous graph restored" if restore_snapshot(out) else "no previous graph to restore"))
    save_snapshot(out)
    marker.touch()
    try:
        build(exe, repo, folder, out)
    except BaseException:
        if restore_snapshot(out):
            print("map: build failed, previous graph restored", file=sys.stderr)
        marker.unlink()
        raise
    marker.unlink()


def run_in_background(out):
    """Start this script again without a window and return at once. Used by git hooks."""
    command = [sys.executable, str(Path(__file__).resolve()),
               *(a for a in sys.argv[1:] if a != "--background"), "--no-wait"]
    with open(out / "build.log", "w", encoding="utf-8") as log:
        options = dict(stdin=subprocess.DEVNULL, stdout=log, stderr=subprocess.STDOUT,
                       env={**os.environ, "PYTHONUTF8": "1", "PYTHONUNBUFFERED": "1"})
        if os.name != "nt":
            subprocess.Popen(command, start_new_session=True, **options)
            return
        flags = subprocess.CREATE_NO_WINDOW | subprocess.CREATE_NEW_PROCESS_GROUP
        try:
            subprocess.Popen(command, creationflags=flags | subprocess.CREATE_BREAKAWAY_FROM_JOB, **options)
        except OSError:
            subprocess.Popen(command, creationflags=flags, **options)


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--repo", type=Path, default=HERE.parents[1])
    parser.add_argument("--map", type=Path, default=HERE.parents[1] / "docs" / "code-map")
    parser.add_argument("--graphify", default="graphify")
    parser.add_argument("--background", action="store_true", help="return at once, log to graphify-out/build.log")
    parser.add_argument("--no-wait", action="store_true", help="if a build is running, let it repeat instead")
    args = parser.parse_args()
    repo, folder = args.repo.resolve(), args.map.resolve()
    exe = shutil.which(args.graphify)
    if not exe:
        sys.exit("graphify not found. Install: uv tool install graphifyy==0.9.129")
    out = repo / "graphify-out"
    out.mkdir(exist_ok=True)
    if args.background:
        return run_in_background(out)

    pending = [out / name for name in PENDING]
    # Ask first, then try the lock: whoever holds it sees the request before or after releasing it.
    pending[0].touch()
    while any(p.exists() for p in pending):
        with rebuild_lock(out, wait=not args.no_wait) as mine:
            if not mine:
                print("map: another build is running, it will run once more")
                return
            while any(p.exists() for p in pending):
                for p in pending:
                    p.unlink(missing_ok=True)
                safe_build(exe, repo, folder, out)


if __name__ == "__main__":
    main()
