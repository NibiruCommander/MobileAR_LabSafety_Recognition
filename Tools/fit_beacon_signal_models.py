#!/usr/bin/env python3
from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path


REPOSITORY_ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(REPOSITORY_ROOT))

from Backend.app.beacon_signal_model import (
    build_signal_model_report,
    render_signal_model_markdown,
)


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Fit per-beacon RSSI path-loss models from labelled field captures."
    )
    parser.add_argument(
        "--map",
        type=Path,
        default=REPOSITORY_ROOT
        / "Assets/LabSafety/Data/Resources/LabMaps/lab_001_main_lab_map_draft.json",
    )
    parser.add_argument(
        "--fingerprints",
        type=Path,
        default=REPOSITORY_ROOT / "Backend/data/beacon_calibration",
    )
    parser.add_argument("--manual", type=Path)
    parser.add_argument(
        "--output",
        type=Path,
        default=REPOSITORY_ROOT
        / "Backend/data/localization_benchmarks/beacon_signal_models.json",
    )
    args = parser.parse_args()

    map_payload = json.loads(args.map.read_text(encoding="utf-8"))
    manual_payload = (
        json.loads(args.manual.read_text(encoding="utf-8"))
        if args.manual and args.manual.is_file()
        else None
    )
    report = build_signal_model_report(
        map_payload, args.fingerprints, manual_payload
    )
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(
        json.dumps(report, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8",
    )
    markdown_path = args.output.with_suffix(".md")
    markdown_path.write_text(
        render_signal_model_markdown(report),
        encoding="utf-8",
    )
    print(args.output)
    print(markdown_path)


if __name__ == "__main__":
    main()
