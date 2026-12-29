"""Compare exact baseline and candidate measurements; no timing threshold."""
import csv
import pathlib
import sys

root = pathlib.Path(sys.argv[1])


def read(name, prefix):
    with (root / name).open(newline="", encoding="utf-8") as file:
        rows = list(csv.DictReader(file))
    result = {(int(row["rows"]), row["operation"]): row for row in rows}
    assert len(result) == len(rows) and all(row[prefix] == prefix for row in rows)
    return result


baseline = read("F20.1-baseline.csv", "F20CSV")
candidate = read("F20-viewmodel.csv", "F20CSV")
binding = read("F20.1-binding.csv", "F201CSV")
assert len(baseline) == len(candidate) == 27 and baseline.keys() == candidate.keys()
assert len(binding) == 16

with (root / "F20.1-before-after.csv").open("w", newline="", encoding="utf-8") as file:
    writer = csv.writer(file)
    writer.writerow(["rows", "operation", "baseline_ns", "candidate_ns", "baseline_bytes", "candidate_bytes"])
    for key, old in baseline.items():
        new = candidate[key]
        for field in ("property_notifications", "commands_notifications", "row_deltas"):
            assert old[field] == new[field], (key, field, old[field], new[field])
        old_bytes, new_bytes = int(old["bytes_per_op"]), int(new["bytes_per_op"])
        if key[1] in ("Move", "Save", "AddNewUndo", "Batch10"):
            assert new_bytes < old_bytes, (key, old_bytes, new_bytes)
        writer.writerow([*key, old["ns_per_op"], new["ns_per_op"], old_bytes, new_bytes])
        print(f"F201COMPARE,{key[0]},{key[1]},{old_bytes},{new_bytes}")

for size in (100, 1000, 10000, 100000):
    for operation in ("Single", "Reset"):
        old = int(binding[size, operation + "Legacy"]["bytes_per_op"])
        new = int(binding[size, operation + "Direct"]["bytes_per_op"])
        assert new < old, (size, operation, old, new)
        print(f"F201BINDING,{size},{operation},{old},{new}")
print("PASS F20.1 comparative allocation and unchanged notification checks")
