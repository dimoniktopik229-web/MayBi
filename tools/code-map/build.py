#!/usr/bin/env python3
"""Build the graphify code graph of MayBi and add the knowledge from docs/code-map to it.

No LLM and no network: graphify parses the code, this script links the map text to it.
Result: <repo>/graphify-out/graph.json (ignored by git).

    python tools/code-map/build.py [--repo PATH] [--map PATH] [--graphify EXE]
"""
import argparse
import collections
import json
import re
import shutil
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
CODE_EXT = (".cs", ".cpp", ".h", ".xaml", ".json", ".ps1", ".py", ".yml", ".csproj", ".ico", ".md")
PREFIX = "mapx_"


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


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--repo", type=Path, default=HERE.parents[1])
    parser.add_argument("--map", type=Path, default=HERE.parents[1] / "docs" / "code-map")
    parser.add_argument("--graphify", default="graphify")
    args = parser.parse_args()
    repo, folder = args.repo.resolve(), args.map.resolve()
    exe = shutil.which(args.graphify)
    if not exe:
        sys.exit("graphify not found. Install: uv tool install graphifyy==0.9.129")
    subprocess.run([exe, "extract", str(repo), "--code-only"], check=True)

    path = repo / "graphify-out" / "graph.json"
    data = json.loads(path.read_text(encoding="utf-8"))
    g = Graph(data)
    rel = folder.relative_to(repo).as_posix() if folder.is_relative_to(repo) else folder.as_posix()
    add_map(g, folder, rel)
    add_settings(g, repo)
    add_notes(g, folder, rel)
    path.write_text(json.dumps(data, ensure_ascii=False), encoding="utf-8")

    added = sum(n.get("_origin") == "map" for n in data["nodes"])
    links = sum(e.get("_origin") == "map" for e in data["links"])
    print(f"map: added {added} nodes and {links} links to {path}")
    if g.missing:
        print(f"map: {len(g.missing)} names from the map are not in this code, e.g. "
              + ", ".join(list(g.missing)[:8]))


if __name__ == "__main__":
    main()
