#!/usr/bin/env python3
from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path


REPOSITORY_ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPOSITORY_ROOT))

from Backend.app.localization_replay import build_benchmark_report, render_markdown


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Replay a labelled iPhone localization session without modifying runtime data."
    )
    parser.add_argument(
        "--map",
        type=Path,
        default=REPOSITORY_ROOT
        / "Assets/LabSafety/Data/Resources/LabMaps/lab_001_main_lab_map_draft.json",
    )
    parser.add_argument("validation_session", type=Path)
    parser.add_argument(
        "--output-dir",
        type=Path,
        default=REPOSITORY_ROOT / "Backend/data/localization_benchmarks",
    )
    args = parser.parse_args()

    map_payload = json.loads(args.map.read_text(encoding="utf-8"))
    validation = json.loads(args.validation_session.read_text(encoding="utf-8"))
    validation["_sourcePath"] = str(args.validation_session.resolve())
    report_path = args.validation_session.with_suffix(".report.json")
    if report_path.is_file():
        server_report = json.loads(report_path.read_text(encoding="utf-8"))
        validation["_recordedJumpCount"] = int(
            server_report.get("continuity", {}).get("jumpCount", -1)
        )
        validation["summary"] = {
            **validation.get("summary", {}),
            "serverContinuity": server_report.get("continuity", {}),
        }

    report = build_benchmark_report(map_payload, validation)
    args.output_dir.mkdir(parents=True, exist_ok=True)
    stem = args.validation_session.stem
    json_target = args.output_dir / f"{stem}.benchmark.json"
    markdown_target = args.output_dir / f"{stem}.benchmark.md"
    json_target.write_text(
        json.dumps(report, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8",
    )
    markdown_target.write_text(render_markdown(report), encoding="utf-8")
    print(json_target)
    print(markdown_target)
    print(json.dumps(report["conclusion"], ensure_ascii=False))


if __name__ == "__main__":
    main()
