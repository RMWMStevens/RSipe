#!/usr/bin/env python3
"""Mirror README.md and docs/ into the GitHub wiki of the repository.

Page names: the root README.md becomes Home; a file under docs/ takes its path
under docs/, without the extension, with / replaced by - (docs/features/recipes.md
becomes features-recipes). Two files that map to one page name fail the run.

Links: a relative link to a mirrored doc points at its wiki page; any other
relative link points at the file on GitHub (blob/main), an image at the raw file.
Absolute links and anchor-only links stay as they are. Fenced code blocks are
never rewritten.

sync writes the generated pages into a clone of the wiki repository, deletes
files at its root that have no source, and commits only when something changed.
The workflow clones, runs sync and pushes; this script never touches the network.
"""

import argparse
import os
import posixpath
import re
import subprocess
from pathlib import Path, PurePosixPath
from urllib.parse import quote

HOME_NOTICE = (
    "> This wiki is generated from `README.md` and `docs/` in the repository, on every push to `main`. "
    "Change the pages there; an edit made here is overwritten on the next run."
)

SIDEBAR_NAME = "_Sidebar"
COMMIT_NAME = "github-actions[bot]"
COMMIT_EMAIL = "41898282+github-actions[bot]@users.noreply.github.com"

LINK_RE = re.compile(r"(!?)\[([^\]]*)\]\(\s*(<[^>]*>|[^)\s]+)(\s+[^)]*)?\)")
REF_RE = re.compile(r"^(\s{0,3}\[[^\]]+\]:\s*)(\S+)(.*)$")
HEADING_RE = re.compile(r"^#\s+(.+?)\s*#*\s*$")
FENCE_RE = re.compile(r"^\s*(```+|~~~)")
SCHEME_RE = re.compile(r"^[a-zA-Z][a-zA-Z0-9+.-]*:")


def fail(message):
    raise SystemExit(f"wiki-from-docs: error: {message}")


def page_name(rel):
    """The wiki page name of a source file, as a repo-relative PurePosixPath."""
    if rel == PurePosixPath("README.md"):
        return "Home"
    under = rel.relative_to("docs")
    return str(under.with_suffix("")).replace("/", "-")


def collect_sources(repo):
    """All mirrored files as (repo-relative path, page name), or fail."""
    sources = []
    if (repo / "README.md").is_file():
        sources.append((PurePosixPath("README.md"), "Home"))
    docs = repo / "docs"
    if docs.is_dir():
        for file in sorted(docs.rglob("*.md")):
            rel = PurePosixPath(file.relative_to(repo).as_posix())
            sources.append((rel, page_name(rel)))
    if not sources:
        fail("no sources found: expected README.md or Markdown files under docs/; nothing was written or deleted")
    seen = {}
    for rel, name in sources:
        key = name.lower()
        if key == SIDEBAR_NAME.lower():
            fail(f"{rel} maps to the page name {SIDEBAR_NAME}, which the generated sidebar uses; rename the file")
        if key in seen:
            fail(f"two files map to the wiki page '{name}': {seen[key]} and {rel}; rename one of them")
        seen[key] = rel
    return sources


def rewrite_url(url, source_rel, name_by_path, slug, is_image):
    if SCHEME_RE.match(url) or url.startswith("//") or url.startswith("#"):
        return url
    wrapped = url.startswith("<") and url.endswith(">")
    inner = url[1:-1] if wrapped else url
    path_part, _, anchor = inner.partition("#")
    if not path_part:
        return url
    base = str(PurePosixPath(source_rel).parent)
    if base == ".":
        target = posixpath.normpath(path_part)
    else:
        target = posixpath.normpath(posixpath.join(base, path_part))
    if target == ".." or target.startswith("../"):
        return url  # points outside the repository; broken in the source already
    suffix = f"#{anchor}" if anchor else ""
    if not is_image and target in name_by_path:
        return quote(name_by_path[target]) + suffix
    if is_image:
        return f"https://raw.githubusercontent.com/{slug}/main/{quote(target)}"
    return f"https://github.com/{slug}/blob/main/{quote(target)}{suffix}"


def rewrite_links(text, source_rel, name_by_path, slug):
    out = []
    in_fence = False
    for line in text.splitlines(keepends=True):
        if FENCE_RE.match(line):
            in_fence = not in_fence
            out.append(line)
            continue
        if in_fence:
            out.append(line)
            continue
        ref = REF_RE.match(line.rstrip("\r\n"))
        if ref:
            ending = line[len(line.rstrip("\r\n")):]
            new = rewrite_url(ref.group(2), source_rel, name_by_path, slug, is_image=False)
            out.append(ref.group(1) + new + ref.group(3) + ending)
            continue

        def replace(match):
            bang, label, url, title = match.groups()
            new = rewrite_url(url, source_rel, name_by_path, slug, is_image=bool(bang))
            return f"{bang}[{label}]({new}{title or ''})"

        out.append(LINK_RE.sub(replace, line))
    return "".join(out)


def first_heading(repo, rel, fallback):
    for line in (repo / rel).read_text(encoding="utf-8").splitlines():
        match = HEADING_RE.match(line)
        if match:
            return match.group(1).replace("[", "\\[").replace("]", "\\]")
    return fallback


def render_sidebar(repo, sources):
    lines = ["* [Home](Home)"]
    loose = []
    groups = {}
    for rel, name in sources:
        if rel == PurePosixPath("README.md"):
            continue
        parts = rel.relative_to("docs").parts
        if len(parts) == 1:
            loose.append((rel, name))
        else:
            groups.setdefault(parts[0], []).append((rel, name))
    for rel, name in loose:
        lines.append(f"* [{first_heading(repo, rel, name)}]({quote(name)})")
    for folder in sorted(groups):
        lines.append(f"* {folder}")
        for rel, name in sorted(groups[folder], key=lambda item: item[1]):
            lines.append(f"  * [{first_heading(repo, rel, name)}]({quote(name)})")
    return "\n".join(lines) + "\n"


def generate(repo, slug):
    """Every wiki page as {file name: content}. Fails before anything is written."""
    sources = collect_sources(repo)
    name_by_path = {str(rel): name for rel, name in sources}
    pages = {}
    for rel, name in sources:
        text = (repo / rel).read_text(encoding="utf-8")
        text = rewrite_links(text, rel, name_by_path, slug)
        if rel == PurePosixPath("README.md"):
            text = HOME_NOTICE + "\n\n" + text
        pages[f"{name}.md"] = text
    pages[f"{SIDEBAR_NAME}.md"] = render_sidebar(repo, sources)
    return pages


def sync(repo, wiki, slug):
    """Bring the wiki clone in line with the docs. Returns True when it committed."""
    pages = generate(repo, slug)
    written = 0
    deleted = 0
    for filename, content in pages.items():
        target = wiki / filename
        if not target.is_file() or target.read_bytes() != content.encode("utf-8"):
            target.write_bytes(content.encode("utf-8"))
            written += 1
            print(f"wrote {filename}")
    for entry in sorted(wiki.iterdir()):
        if entry.is_file() and entry.name not in pages and entry.name != ".git":
            entry.unlink()
            deleted += 1
            print(f"deleted {entry.name} (no source)")
    if not written and not deleted:
        print("the wiki already matches the docs; nothing to commit")
        return False
    subprocess.run(["git", "-C", str(wiki), "add", "-A"], check=True)
    subprocess.run(
        [
            "git", "-C", str(wiki),
            "-c", f"user.name={COMMIT_NAME}",
            "-c", f"user.email={COMMIT_EMAIL}",
            "commit", "--quiet", "-m", "Update the wiki from the docs",
        ],
        check=True,
    )
    print(f"committed: {written} pages written, {deleted} deleted")
    return True


def repo_slug(args):
    slug = args.repo_slug or os.environ.get("GITHUB_REPOSITORY")
    if not slug:
        fail("no repository name: pass --repo-slug owner/name or set GITHUB_REPOSITORY")
    return slug


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    sub = parser.add_subparsers(dest="command", required=True)
    gen = sub.add_parser("generate", help="write the wiki pages into a folder")
    gen.add_argument("--repo", required=True, type=Path)
    gen.add_argument("--out", required=True, type=Path)
    gen.add_argument("--repo-slug")
    syn = sub.add_parser("sync", help="bring a clone of the wiki repository in line with the docs")
    syn.add_argument("--repo", required=True, type=Path)
    syn.add_argument("--wiki", required=True, type=Path)
    syn.add_argument("--repo-slug")
    args = parser.parse_args()

    slug = repo_slug(args)
    if args.command == "generate":
        pages = generate(args.repo, slug)
        args.out.mkdir(parents=True, exist_ok=True)
        for filename, content in pages.items():
            (args.out / filename).write_bytes(content.encode("utf-8"))
        print(f"wrote {len(pages)} pages into {args.out}")
    else:
        sync(args.repo, args.wiki, slug)


if __name__ == "__main__":
    main()
