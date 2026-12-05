#!/usr/bin/env python3
"""Read ModInfo.xml for a mod folder. Prints GitHub Actions outputs."""
from __future__ import annotations

import argparse
import re
import sys
from pathlib import Path

VERSION = re.compile(r'<Version\s+value="([^"]+)"', re.I)
DISPLAY = re.compile(r'<DisplayName\s+value="([^"]*)"', re.I)
DESCRIPTION = re.compile(r'<Description\s+value="([^"]*)"', re.I)
TRAILING_PARENS = re.compile(r"\s*\([^()]*\)\s*$")

# Nexus v3 rejects CreateModFileVersionRequest.name past its max length (422).
# The exact limit is not published; 50 keeps every name well inside it.
NEXUS_NAME_MAX = 50

# Nexus v3 also rejects CreateModFileVersionRequest.description past its max length (422).
# Nexus file descriptions are capped at 255 characters; 250 leaves a little room.
NEXUS_DESCRIPTION_MAX = 250
INSTALL_LINE = "Extract into the 7 Days to Die Mods folder."


def parse_version(about: str) -> str:
    match = VERSION.search(about)
    return match.group(1).strip() if match else ""


def parse_name(about: str) -> str:
    match = DISPLAY.search(about)
    return match.group(1).strip() if match else ""


def parse_description(about: str) -> str:
    match = DESCRIPTION.search(about)
    return match.group(1).strip() if match else ""


def nexus_file_name(name: str, version: str, limit: int = NEXUS_NAME_MAX) -> str:
    """Name for the Nexus Files tab: "<name> <version>.zip", kept under `limit`.

    Long ModInfo names drop trailing "(...)" notes first, then get cut on a
    word boundary. The version and .zip suffix are always kept.
    """
    suffix = f" {version}.zip"
    base = name.strip()
    while len(base) + len(suffix) > limit and TRAILING_PARENS.search(base):
        base = TRAILING_PARENS.sub("", base).strip()
    room = limit - len(suffix)
    if len(base) > room:
        cut = base[:room].rstrip()
        if " " in cut and not base[room:room + 1].isspace():
            cut = cut.rsplit(" ", 1)[0]
        base = cut.rstrip(" -:(,")
    return f"{base}{suffix}"


def nexus_file_description(description: str, limit: int = NEXUS_DESCRIPTION_MAX) -> str:
    """Description for the Nexus Files tab: the ModInfo description plus the install line, under `limit`.

    A long description keeps as many whole sentences as fit, else it is cut on a word with "...".
    The install line is dropped only if even one sentence would not fit with it.
    """
    desc = " ".join(description.split())
    tail = "\n\n" + INSTALL_LINE
    full = desc + tail if desc else INSTALL_LINE
    if len(full) <= limit:
        return full

    def fit(text: str, room: int) -> str:
        if len(text) <= room:
            return text
        sentences = re.split(r"(?<=[.!?])\s+", text)
        kept = ""
        for sentence in sentences:
            nxt = f"{kept} {sentence}".strip()
            if len(nxt) > room:
                break
            kept = nxt
        if kept:
            return kept
        cut = text[: max(0, room - 3)].rstrip()
        if " " in cut:
            cut = cut.rsplit(" ", 1)[0]
        return cut.rstrip(" -:;,(") + "..."

    room = limit - len(tail)
    short = fit(desc, room)
    if len(short) >= 40:
        return short + tail
    return fit(desc, limit)


def write_github_output(path: Path, values: dict[str, str]) -> None:
    with path.open("a", encoding="utf-8") as fh:
        for key, value in values.items():
            if "\n" in value:
                fh.write(f"{key}<<EOF\n{value}\nEOF\n")
            else:
                fh.write(f"{key}={value}\n")


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--mod-dir", required=True)
    parser.add_argument("--github-output", action="store_true")
    args = parser.parse_args()

    info_path = Path(args.mod_dir) / "mod" / "ModInfo.xml"
    if not info_path.is_file():
        print(f"Missing {info_path}", file=sys.stderr)
        return 1

    text = info_path.read_text(encoding="utf-8")
    version = parse_version(text)
    name = parse_name(text)
    description = parse_description(text)
    if not version:
        print(f"No Version in {info_path}", file=sys.stderr)
        return 1
    if not name:
        print(f"No DisplayName in {info_path}", file=sys.stderr)
        return 1

    values = {
        "version": version,
        "display_name": name,
        "nexus_file_name": nexus_file_name(name, version),
        "nexus_file_description": nexus_file_description(description),
        "changelog_md": description,
        "changelog_bbcode": description,
    }
    if args.github_output:
        import os

        out = os.environ.get("GITHUB_OUTPUT")
        if not out:
            print("GITHUB_OUTPUT is not set", file=sys.stderr)
            return 1
        write_github_output(Path(out), values)
    else:
        for key, value in values.items():
            print(f"{key}={value}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
