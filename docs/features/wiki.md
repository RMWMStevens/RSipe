# Wiki

The GitHub wiki of RSipe is generated from `README.md` and `docs/` and follows them on each push to `main` that changes them. No page is written by hand in the wiki: the docs are written once, in the repository ([record 1 of Wiki from the docs](../decisions/20261223-wiki-from-docs.md#1-does-the-wiki-hold-pages-written-by-hand)).

## How it works

- **Pages.** `README.md` becomes `Home`. A Markdown file under `docs/` takes its path under `docs/`, without the extension, with `/` replaced by `-`: `docs/features/recipes.md` becomes `features-recipes`. A wiki has one flat list of page names, so two files never map to one page: the run fails and names both. A file that maps to `_Sidebar` fails the run too, so a source file never silently replaces the generated sidebar.
- **Sidebar.** `_Sidebar` lists `Home`, then the pages under `docs/` grouped by their top folder, each labelled with its first heading.
- **Links.** A relative link to a mirrored doc points at its wiki page, anchor kept. Any other relative link points at the file on GitHub (`blob/main`), an image at the raw file. Absolute links, anchor-only links and links that point outside the repository stay as they are. Fenced code blocks are never rewritten.
- **Mirror.** The wiki mirrors the docs: a page with no source is deleted, and a hand edit is overwritten on the next run. `Home` says the pages come from `README.md` and `docs/` and where to change them.

## The workflow

[`.github/workflows/wiki.yml`](../../.github/workflows/wiki.yml) runs on a push to `main` that touches `README.md`, `docs/**`, the workflow, the script or its tests, and when started by hand, but only on `main`: a run on another branch skips the job, so unmerged docs never reach the wiki. Never on a pull request. The job clones the wiki repository, runs the script and pushes with `GITHUB_TOKEN`; `gh auth setup-git` hands git the token, so the token is never a program argument. This is the only job with `contents: write`: no new secret, no step by hand. Actions are pinned to a commit, as the repo already does, and there is no force-push. If the wiki has no page yet, the clone fails: create its first page on GitHub, then start the workflow again. The build job of `ci.yml` runs actionlint on every workflow file, so a file GitHub cannot parse fails CI.

The script and its tests hold no repo-specific name: both read `GITHUB_REPOSITORY`, so the same files work in another repository. The tests run the script into local folders, no network, in the build job of [`ci.yml`](../../.github/workflows/ci.yml) and on the PC before a merge ([Deployment](deployment.md#checks-before-a-merge)).

## Files

- [`.github/workflows/wiki.yml`](../../.github/workflows/wiki.yml)
- [`.github/scripts/wiki-from-docs.py`](../../.github/scripts/wiki-from-docs.py) and [its tests](../../.github/scripts/tests/test-wiki-from-docs.py)
