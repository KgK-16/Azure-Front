"""Azure Front: compare local sources with reviewed documentation. No Unity or Git required."""
import argparse
import fnmatch
import hashlib
import json
from pathlib import Path
import re
import sys
import tempfile
from urllib.parse import unquote

ROOT = Path(__file__).resolve().parents[1]
DOCS = ROOT / "Docs"
BASE = DOCS / "Reviewed.json"


def fingerprint(path):
    data = path.read_bytes()
    if path.suffix.lower() not in {".bytes", ".png", ".jpg"} and b"\0" not in data:
        data = data.replace(b"\r\n", b"\n")
    return hashlib.sha256(data).hexdigest()


def check_assets(paths, errors):
    # A missing sidecar can silently assign a new Unity identity on import.
    assets = ROOT / "Assets"
    known = {p.relative_to(assets).as_posix() for p in paths if assets in p.parents}
    known.update(parent.as_posix() for name in tuple(known)
                 for parent in Path(name).parents if parent != Path("."))
    identities = {}
    for name in sorted(known):
        if not name.endswith(".meta"):
            if name + ".meta" not in known:
                errors.append(f"Missing Assets/{name}.meta")
            continue
        if name[:-5] not in known:
            errors.append(f"Orphan Assets/{name}")
        match = re.search(r"^guid: ([0-9a-f]{32})$", (assets / name).read_text(encoding="utf-8-sig"), re.M)
        if not match:
            errors.append(f"Invalid Unity GUID in Assets/{name}")
            continue
        prior = identities.setdefault(match[1], name)
        if prior != name:
            errors.append(f"Duplicate Unity GUID in {prior} and {name}")


def check_link(path, link, errors):
    if "://" in link or link.startswith("mailto:"):
        return
    relative, _, fragment = link.partition("#")
    target = (path.parent / unquote(relative)).resolve() if relative else path
    if not target.is_relative_to(ROOT) or not target.exists():
        errors.append(f"{path.relative_to(ROOT)} -> {link}")
        return
    if fragment and target.suffix.lower() == ".md":
        # Project links use simple, unique Markdown headings.
        headings = re.findall(r"^#{1,6}\s+(.+)$", target.read_text(encoding="utf-8"), re.M)
        anchors = {re.sub(r"[^\w -]", "", h.lower()).replace(" ", "-") for h in headings}
        if unquote(fragment) not in anchors:
            errors.append(f"Missing section in {path.relative_to(ROOT)} -> {link}")


def snapshot():
    index = (DOCS / "START.md").read_text(encoding="utf-8")
    patterns = {}
    errors = []
    for card in sorted((DOCS / "Areas").glob("[0-9][0-9].md")):
        key = card.stem
        if "(Areas/" + card.name + ")" not in index:
            errors.append("Missing from index " + card.name)
        match = re.search(r"<!-- sources: (.+?) -->", card.read_text(encoding="utf-8"))
        if not match:
            errors.append("Missing sources in " + card.name)
            continue
        patterns[key] = match[1].split() + ["Docs/Areas/" + card.name]
    for key in ("00", "10"):
        if key not in patterns:
            raise ValueError("Missing required area " + key)
    patterns["00"] += ["AGENTS.md", "Docs/START.md"]
    patterns["10"] += ["Assets/Settings/*"]
    paths = [ROOT / "README.md", ROOT / "AGENTS.md"]
    for folder in ("Assets", "Docs", "Tools", "Packages", "ProjectSettings"):
        paths.extend(p for p in (ROOT / folder).rglob("*") if p.is_file()
                     and p != BASE and "__pycache__" not in p.parts
                     and not p.name.startswith(".review-"))
    check_assets(paths, errors)
    current = {key: {} for key in patterns}
    for path in sorted(paths):
        name = path.relative_to(ROOT).as_posix()
        if path.suffix.lower() in {".cs", ".shader", ".hlsl", ".py", ".md", ".csv", ".json",
                                   ".unity", ".asset", ".mat", ".txt", ".uss", ".uxml"}:
            content = path.read_text(encoding="utf-8")
            if re.search(r"[\u0400-\u04ff]", content):
                errors.append(f"Review Cyrillic text in {name}")
            if path.suffix in {".cs", ".shader", ".hlsl"}:
                for ref in re.findall(r"\bDocs/[\w./-]+\.md\b", content):
                    if not (ROOT / ref).is_file():
                        errors.append(f"{name} -> {ref}")
        if path.suffix == ".md":
            for link in re.findall(r"\]\(([^)]+)\)", content):
                check_link(path, link, errors)
        source = name.removesuffix(".meta")
        owners = [key for key, masks in patterns.items()
                  if any(fnmatch.fnmatchcase(source, m) for m in masks)]
        if not owners and name.endswith(".meta") and (ROOT / source).is_dir():
            owners = ["10"]
        if not owners:
            errors.append(f"No area for {name}")
            continue
        digest = fingerprint(path)
        for key in owners:
            current[key][name] = digest
    return current, errors


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--accept", nargs="+", default=[], metavar="NN",
                        help="Update only explicitly reviewed areas")
    args = parser.parse_args()
    before = BASE.read_bytes() if BASE.exists() else b"{}"
    saved = json.loads(before)
    current, errors = snapshot()
    unknown = (set(args.accept) | set(saved)) - set(current)
    if unknown:
        errors.append("Missing areas " + ", ".join(sorted(unknown)))
    if errors:
        print("\n".join(errors))
        return 2
    if args.accept:
        for key in args.accept:
            saved[key] = current[key]
        payload = json.dumps(saved, ensure_ascii=False, sort_keys=True, indent=2) + "\n"
        with tempfile.NamedTemporaryFile(dir=DOCS, prefix=".review-", delete=False,
                                         mode="w", encoding="utf-8", newline="\n") as f:
            f.write(payload)
        temp = Path(f.name)
        try:
            if (BASE.read_bytes() if BASE.exists() else b"{}") != before:
                raise RuntimeError("Another chat changed Reviewed.json. Run the review again.")
            temp.replace(BASE)
        finally:
            temp.unlink(missing_ok=True)
        print("Updated areas", *args.accept)
    dirty = False
    for key, files in current.items():
        old = saved.get(key, {})
        changes = sorted(p for p in files.keys() | old.keys() if files.get(p) != old.get(p))
        if changes:
            dirty = True
            print(f"{key} — review ({len(changes)})", *changes[:8], sep="\n  ")
    if not dirty:
        paths = {p for files in current.values() for p in files}
        print(f"OK · {len(current)} areas · {len(paths)} files · local links and Unity metadata checked")
    return int(dirty)


if __name__ == "__main__":
    sys.exit(main())
