#!/usr/bin/env python3
"""Lint newly added JavaDoc lines for metadata and tag mistakes.

The check intentionally targets additions only. It does not require JavaDoc on
every class or method and therefore does not create a mechanical coverage quota.
"""
from __future__ import annotations

import argparse
import re
import subprocess
import sys
from typing import Iterable

AI_AUTHOR = re.compile(
    r"\b(?:chatgpt|openai|gpt(?:[- ]?\d+(?:\.\d+)?)?|claude|copilot|gemini|"
    r"deepseek|codex|cursor|ai[\s-]+agent)\b",
    re.IGNORECASE,
)
AUTHOR_TAG = re.compile(r"^\s*\*\s*@author\s*(.*?)\s*$")
SIDE_EFFECT_TAG = re.compile(r"^\s*\*\s*@sideEffect\b")
EMPTY_PARAM_TAG = re.compile(r"^\s*\*\s*@param\s+\S+\s*$")
EMPTY_RETURN_TAG = re.compile(r"^\s*\*\s*@return\s*$")
EMPTY_THROWS_TAG = re.compile(r"^\s*\*\s*@(?:throws|exception)\s+\S+\s*$")


def added_java_lines(diff_text: str) -> Iterable[tuple[str, str]]:
    """Yield (path, added_line) pairs from a unified git diff."""
    current_path = ""
    for line in diff_text.splitlines():
        if line.startswith("+++ b/"):
            current_path = line[6:]
        elif line.startswith("+") and not line.startswith("+++"):
            if current_path.endswith(".java"):
                yield current_path, line[1:]


def lint_diff_text(diff_text: str) -> list[str]:
    """Return policy violations found in added Java lines."""
    errors: list[str] = []
    for path, added_line in added_java_lines(diff_text):
        match = AUTHOR_TAG.match(added_line)
        if match:
            author = match.group(1).strip()
            if not author:
                errors.append(f"{path}: empty @author tag")
            elif AI_AUTHOR.search(author):
                errors.append(f"{path}: @author must identify a responsible person/team, not an AI tool")

        if SIDE_EFFECT_TAG.match(added_line):
            errors.append(f"{path}: @sideEffect is not a registered JavaDoc tag; describe side effects in prose")

        if EMPTY_PARAM_TAG.match(added_line):
            errors.append(f"{path}: @param tag has no description")
        if EMPTY_RETURN_TAG.match(added_line):
            errors.append(f"{path}: @return tag has no description")
        if EMPTY_THROWS_TAG.match(added_line):
            errors.append(f"{path}: @throws/@exception tag has no description")

    return errors


def main() -> int:
    parser = argparse.ArgumentParser(description="Check added JavaDoc lines in a git diff.")
    parser.add_argument("--base-ref", required=True, help="Base commit/ref for the comparison.")
    parser.add_argument("--head-ref", default="HEAD", help="Head commit/ref (default: HEAD).")
    args = parser.parse_args()

    result = subprocess.run(
        ["git", "diff", "--unified=0", f"{args.base_ref}...{args.head_ref}", "--", "*.java"],
        check=False,
        capture_output=True,
        text=True,
    )
    if result.returncode != 0:
        print(result.stderr.strip() or "git diff failed", file=sys.stderr)
        return result.returncode

    errors = lint_diff_text(result.stdout)
    if errors:
        print("JavaDoc policy violations:")
        for error in errors:
            print(f" - {error}")
        return 1

    print("JavaDoc policy check passed (added Java lines only).")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
