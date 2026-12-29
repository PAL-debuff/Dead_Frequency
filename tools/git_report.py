"""Writes docs/GIT_REPORT.md from the repository history.

Usage (from the repository root):  python tools/git_report.py [ref]      (default ref: main)
Run it right before submitting so the report matches what was pushed.
"""
import collections
import datetime
import re
import subprocess
import sys

REF = sys.argv[1] if len(sys.argv) > 1 else "main"
OUT = "docs/GIT_REPORT.md"
STORE = "https://denis-tang.itch.io/dead-frequency"


def git(*args):
    return subprocess.run(["git", *args], capture_output=True, text=True, encoding="utf-8", check=True).stdout.strip()


def repo_url():
    url = git("remote", "get-url", "origin")
    url = re.sub(r"\.git$", "", url)
    return re.sub(r"^git@github\.com:", "https://github.com/", url)


url = repo_url()
SEP = "\x1f"
log = git("log", REF, "--reverse", "--date=short", f"--format=%h{SEP}%ad{SEP}%an{SEP}%P{SEP}%s")
commits = []
for line in log.splitlines():
    sha, date, author, parents, subject = line.split(SEP)
    commits.append(dict(sha=sha, date=date, author=author, merge=len(parents.split()) > 1, subject=subject))

merges = [c for c in commits if c["merge"]]
normal = [c for c in commits if not c["merge"]]
kinds = collections.Counter((re.match(r"^(\w+)(\(|:)", c["subject"]) or [None, "other"])[1] for c in normal)
authors = collections.Counter(c["author"] for c in commits)
first = datetime.date.fromisoformat(commits[0]["date"])
by_week = collections.Counter(1 + (datetime.date.fromisoformat(c["date"]) - first).days // 7 for c in commits)

branches = git("branch", "-r", "--format=%(refname:short)").splitlines()
branches = [b.replace("origin/", "") for b in branches if "HEAD" not in b and b != "origin"]

lines = [
    "# Git report — Dead Frequency",
    "",
    f"Repository: <{url}>  ",
    f"Report for `{REF}` generated on {datetime.date.today().isoformat()} by `tools/git_report.py`.",
    "",
    "## Summary",
    "",
    "| | |",
    "|---|---|",
    f"| Commits on `{REF}` | {len(commits)} ({len(normal)} changes + {len(merges)} merges) |",
    f"| First / last commit | {commits[0]['date']} / {commits[-1]['date']} |",
    "| Authors | " + ", ".join(f"{a} ({n})" for a, n in authors.most_common()) + " |",
    "| Commit types | " + ", ".join(f"{k} {n}" for k, n in kinds.most_common()) + " |",
    "",
    "## Public release",
    "",
    f"The Android version is published on itch.io: <{STORE}>",
    "",
    "| | |",
    "|---|---|",
    "| Version | 1.0.0, released 2026-12-29 (free, donations optional) |",
    "| Download | `DeadFrequency-1.0.0.apk`, Android 8.0 or newer, 64-bit |",
    "| Play modes | Solo offline, online rooms with a 6-letter code (Unity Relay), LAN |",
    "| Source | `feature/android` branch |",
    "| Tested | Signed build on a real tablet: solo, and an online match with a PC client |",
    "",
    "![Public itch.io page of Dead Frequency](itch/store_page.png)",
    "",
    "## Branching model",
    "",
    "- `main` — the submitted version; updated by merging `develop`.",
    "- `develop` — integration branch; every feature branch is merged here with `--no-ff`, so each feature stays visible as a unit.",
    "- `feature/*` — one branch per milestone (project setup, combat core, supplies & delivery, dedicated server & audio, art pass, UI & settings).",
    "- `feature/android` — extension work after the assignment scope (mobile port, Relay join codes), published on itch.io; the assignment itself is on `main`.",
    "",
    "Commit messages follow *Conventional Commits* (`feat(scope): …`, `fix(scope): …`, `docs: …`, `test: …`).",
    "",
    "Remote branches: " + ", ".join(f"`{b}`" for b in sorted(branches)),
    "",
    "## Merges",
    "",
    "| Date | Commit | Merge |",
    "|---|---|---|",
    *[f"| {c['date']} | [`{c['sha']}`]({url}/commit/{c['sha']}) | {c['subject']} |" for c in merges],
    "",
    "## Activity by week",
    "",
    "| Week | Commits |",
    "|---|---|",
    *[f"| {w} | {by_week[w]} |" for w in sorted(by_week)],
    "",
    "## All commits (oldest first)",
    "",
    "| Date | Commit | Author | Message |",
    "|---|---|---|---|",
    *[f"| {c['date']} | [`{c['sha']}`]({url}/commit/{c['sha']}) | {c['author']} | {c['subject'].replace('|', '/')} |" for c in commits],
    "",
]
with open(OUT, "w", encoding="utf-8", newline="\n") as f:
    f.write("\n".join(lines))
print(f"wrote {OUT}: {len(commits)} commits, {len(merges)} merges")
