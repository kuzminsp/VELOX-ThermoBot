# SPDX-License-Identifier: MIT OR Apache-2.0
import json, csv, sys, statistics
from pathlib import Path
root,out=map(Path,sys.argv[1:3])
rows=[]
for p in root.rglob("survival.json"):
    data=json.loads(p.read_text(encoding="utf-8-sig"))
    assert data["protocol"]=="survival-v1"
    rows.extend(data["worlds"])
rows.sort(key=lambda r:r["id"])
assert [r["id"] for r in rows]==list(range(8))
names=("random","table","mlp","reservoir","still")
metrics=("lifetime_seconds","comfort_seconds","comfort_fraction","mean_discomfort","contact_fraction","remaining_energy","travel_mm")
summary={}
for name in names:
    a=[]
    for row in rows:
        assert sorted(x["name"] for x in row["results"])==sorted(names)
        a.append(next(x["result"] for x in row["results"] if x["name"]==name))
    summary[name]={m:statistics.mean(x[m] for x in a) for m in metrics}
    summary[name].update(deaths=sum(x["dead"] for x in a),censored=sum(not x["dead"] for x in a),updates=sum(x["updates"] for x in a),weight_changes=sum(x["weight_changes"] for x in a))
out.mkdir(parents=True,exist_ok=True)
report=dict(protocol="survival-v1",worlds=8,runs=40,summary=summary,note="Observed lifetime capped at 250 abstract seconds; initial charge 8%. No extrapolation of censored runs. Synthetic battery, no physical validation.")
(out/"survival-summary.json").write_text(json.dumps(report,indent=2)+"\n",encoding="utf-8")
with (out/"survival-worlds.csv").open("w",newline="",encoding="utf-8") as fp:
    w=csv.writer(fp);w.writerow(["world","mode","dead"]+list(metrics)+["updates","weight_changes"])
    for row in rows:
        for x in row["results"]:
            r=x["result"];w.writerow([row["id"],x["name"],r["dead"]]+[r[m] for m in metrics]+[r["updates"],r["weight_changes"]])
print(json.dumps(report,separators=(",",":")))
