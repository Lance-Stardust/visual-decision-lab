"""Describe retained event snapshots. Run with Python 3 from any directory."""

import csv
import json
from collections import Counter, defaultdict
from pathlib import Path


def summarize(path):
    records_by_run = Counter()
    frames_by_run = defaultdict(set)
    cases_by_run = Counter()
    event_counts = Counter()
    event_keys = set()
    reviewed_frames = set()
    with path.open(encoding="utf-8", newline="") as source:
        reader = csv.DictReader(source)
        if reader.fieldnames != ["run", "event_type", "frame", "review_count"]:
            raise ValueError("Unexpected snapshot schema")
        for row in reader:
            run, event = row["run"], row["event_type"]
            frame, reviews = int(row["frame"]), int(row["review_count"])
            if run not in {"run1", "run2"} or not event or frame <= 0 or reviews < 0:
                raise ValueError(f"Invalid snapshot at CSV line {reader.line_num}")
            if (run, event) in event_keys:
                raise ValueError(f"Repeated event slot in {run}: {event}")
            event_keys.add((run, event))
            records_by_run[run] += 1
            frames_by_run[run].add(frame)
            event_counts[event] += 1
            cases_by_run[run] += reviews
            if reviews:
                reviewed_frames.add((run, frame))

    return {
        "retained_event_pairs": sum(records_by_run.values()),
        "unique_run_frame_keys": sum(len(frames) for frames in frames_by_run.values()),
        "review_cases": sum(cases_by_run.values()),
        "distinct_reviewed_frames": len(reviewed_frames),
        "by_run": {
            run: {
                "retained_event_pairs": records_by_run[run],
                "unique_frames": len(frames_by_run[run]),
                "review_cases": cases_by_run[run],
            }
            for run in sorted(records_by_run)
        },
        "retained_pairs_by_event_type": dict(sorted(event_counts.items())),
    }


if __name__ == "__main__":
    data = Path(__file__).resolve().parents[1] / "data" / "event_snapshots.csv"
    print(json.dumps(summarize(data), indent=2))
