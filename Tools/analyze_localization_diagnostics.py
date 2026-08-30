#!/usr/bin/env python3
from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path


REPOSITORY_ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPOSITORY_ROOT))

from Backend.app.localization_diagnostics_analysis import (
    analyze_diagnostic_frames,
    load_diagnostic_frames,
    render_diagnostic_markdown,
)


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Analyze unlabelled iPhone localization diagnostics without treating them as ground truth."
    )
    parser.add_argument("inputs", nargs="+", type=Path)
    parser.add_argument(
        "--output-dir",
        type=Path,
        default=REPOSITORY_ROOT / "Backend/data/localization_benchmarks",
    )
    args = parser.parse_args()
    paths: list[Path] = []
    for value in args.inputs:
        if value.is_dir():
            paths.extend(sorted(value.glob("*.jsonl")))
        else:
            paths.append(value)

    args.output_dir.mkdir(parents=True, exist_ok=True)
    for path in paths:
        report = analyze_diagnostic_frames(
            load_diagnostic_frames(path),
            source_path=str(path.resolve()),
        )
        json_target = args.output_dir / f"{path.stem}.diagnostic.json"
        markdown_target = args.output_dir / f"{path.stem}.diagnostic.md"
        json_target.write_text(
            json.dumps(report, ensure_ascii=False, indent=2) + "\n",
            encoding="utf-8",
        )
        markdown_target.write_text(
            render_diagnostic_markdown(report),
            encoding="utf-8",
        )
        print(json_target)
        print(markdown_target)


if __name__ == "__main__":
    main()
