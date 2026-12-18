# SPDX-License-Identifier: MIT OR Apache-2.0
"""Aggregate fixed paired survey; only stdlib. Run: python scripts/survey.py ROOT OUTPUT."""
import csv
import json
import math
import random
import statistics
import sys
from pathlib import Path

METRICS = ("comfort", "discomfort", "contact")

def summarize(rows, metric):
    # Positive difference is improvement for every metric.
    sign = 1 if metric == "comfort" else -1
    control = [float(r["control"][metric]) for r in rows]
    model = [float(r["model"][metric]) for r in rows]
    delta = [sign * (b - a) for a, b in zip(control, model)]
    n = len(delta)
    if not n or not all(math.isfinite(x) for x in control + model):
        raise ValueError("nonfinite or empty data")
    # Resample whole matched pairs within each predeclared stratum.
    groups = {}
    for row, d in zip(rows, delta):
        groups.setdefault(row["case"]["stratum"], []).append(d)
    rng = random.Random(20261218)
    samples = sorted(sum(sum(rng.choice(g) for _ in g) for g in groups.values()) / n
                     for _ in range(10000))
    return dict(n=n, control_mean=statistics.mean(control),
                model_mean=statistics.mean(model), mean_improvement=statistics.mean(delta),
                median_improvement=statistics.median(delta),
                sd_paired=statistics.stdev(delta) if n > 1 else 0,
                bootstrap_95=[samples[249], samples[9749]],
                wins=sum(x > 1e-9 for x in delta),
                losses=sum(x < -1e-9 for x in delta),
                ties=sum(abs(x) <= 1e-9 for x in delta))

def self_test():
    rows = [dict(case=dict(stratum="x"),control=dict(comfort=0.2,discomfort=2,contact=0.4),
                 model=dict(comfort=0.3,discomfort=1,contact=0.2)) for _ in range(10)]
    for metric, expected in zip(METRICS, (0.1, 1, 0.2)):
        s = summarize(rows, metric)
        assert s["wins"] == 10 and s["losses"] == 0
        assert math.isclose(s["mean_improvement"], expected)
        assert all(math.isclose(v, expected) for v in s["bootstrap_95"])
    assert summarize([dict(case=dict(stratum="x"), control=dict(comfort=0.1),
                           model=dict(comfort=0.1))], "comfort")["ties"] == 1

def main(root, out):
    rows = []
    for p in sorted(root.rglob("pairs.json")):
        data = json.loads(p.read_text(encoding="utf-8-sig"))
        assert data["protocol"] == "survey-v1"
        assert len(data["pairs"]) == 10
        rows.extend(data["pairs"])
    rows.sort(key=lambda r: r["case"]["id"])
    assert [r["case"]["id"] for r in rows] == list(range(40)), "missing/duplicate worlds"
    assert len({r["case"]["seed"] for r in rows}) == 40
    assert {r["case"]["stratum"] for r in rows} == {"static","reversal","rotation","wave-shift"}
    for r in rows:
        assert r["control"]["initial"] == r["model"]["initial"]
        assert r["case"]["budget"] in (3000000,6000000)
        for v in (r["control"],r["model"]):
            assert 0 <= v["comfort"] <= 1+1e-9 and 0 <= v["contact"] <= 1+1e-9
            assert v["discomfort"] >= 0 and v["changed"] <= v["considered"]
    summary = dict(protocol="survey-v1", n=40, primary="comfort",
                   metrics={m:summarize(rows,m) for m in METRICS},
                   strata={g:{m:summarize([r for r in rows if r["case"]["stratum"]==g],m)
                              for m in METRICS} for g in ("static","reversal","rotation","wave-shift")},
                   planning=dict(considered=sum(r["model"]["considered"] for r in rows),
                                 changed=sum(r["model"]["changed"] for r in rows)),
                   note="Paired stratified percentile bootstrap, 10000 draws, fixed seed; descriptive uncertainty conditional on this synthetic scenario distribution. No independent physical validation.")
    assert summary["planning"]["considered"] > 0
    out.mkdir(parents=True, exist_ok=True)
    (out/"survey-summary.json").write_text(json.dumps(summary,indent=2)+"\n",encoding="utf-8")
    with (out/"survey-pairs.csv").open("w",newline="",encoding="utf-8") as fp:
        w=csv.writer(fp)
        w.writerow(["id","stratum","seed","instructions"]+[f"{v}_{m}" for m in METRICS for v in ("control","model","improvement")]+["considered","changed"])
        for r in rows:
            c=r["case"]; a=r["control"];b=r["model"]
            w.writerow([c["id"],c["stratum"],c["seed"],c["budget"]]+
                       [x for m in METRICS for x in (a[m],b[m],(b[m]-a[m])*(1 if m=="comfort" else -1))]+
                       [b["considered"],b["changed"]])
    print(json.dumps(summary,separators=(",",":")))

if __name__ == "__main__":
    self_test()
    if len(sys.argv)==2 and sys.argv[1]=="--self-test":
        print("statistics self-test passed")
    else:
        main(Path(sys.argv[1]),Path(sys.argv[2]))
