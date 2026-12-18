# SPDX-License-Identifier: MIT OR Apache-2.0
import csv, json, statistics, sys
from pathlib import Path
from survey import summarize
root,out=map(Path,sys.argv[1:3])
rows=[]
for p in root.rglob("survival.json"):
    data=json.loads(p.read_text(encoding="utf-8-sig"))
    assert data["protocol"]=="brain-survey-v1"
    rows.extend(data["worlds"])
rows.sort(key=lambda r:r["id"])
assert [r["id"] for r in rows]==list(range(40))
names=("reservoir","reservoir4","reservoir16","reservoir-decay","still")
metrics=("lifetime_seconds","comfort_seconds","comfort_fraction","mean_discomfort","contact_fraction","remaining_energy","travel_mm","overruns","updates","weight_changes","explore","exploit")
for row in rows:
    assert sorted(x["name"] for x in row["results"])==sorted(names)
    row["arms"]={x["name"]:x["result"] for x in row["results"]}
    ref=row["arms"]["reservoir"]["initial"]
    assert ref["energy"]==(16 if row["id"]%2==0 else 100)
    for v in row["arms"].values():
        assert v["initial"]==ref
        assert 0<v["lifetime_seconds"]<=300.01
        assert 0<=v["comfort_fraction"]<=1.000001
        assert v["dead"]==(v["remaining_energy"]==0)
def cohort(subset):
    summary={}
    for name in names:
        a=[r["arms"][name] for r in subset]
        summary[name]={m:statistics.mean(x[m] for x in a) for m in metrics}
        summary[name].update(deaths=sum(x["dead"] for x in a),censored=sum(not x["dead"] for x in a),total_overruns=sum(x["overruns"] for x in a))
    # Reuse matched bootstrap with a positive-is-better field called comfort.
    comparisons={}
    for name in names[1:]:
        comparisons[name]={}
        for metric in ("lifetime_seconds","comfort_seconds","remaining_energy"):
            pairs=[dict(case=dict(stratum="cohort"),control=dict(comfort=r["arms"]["reservoir"][metric]),
                        model=dict(comfort=r["arms"][name][metric])) for r in subset]
            comparisons[name][metric]=summarize(pairs,"comfort")
    return dict(n=len(subset),summary=summary,vs_reservoir8=comparisons)
report=dict(protocol="brain-survey-v1",worlds=40,runs=200,
    low_charge=cohort([r for r in rows if r["id"]%2==0]),
    full_charge=cohort([r for r in rows if r["id"]%2==1]),
    note="300-second restricted observation; censored agents not treated as dead. Lifetime and comfort seconds are observed restricted values. Paired percentile bootstrap descriptive. Overruns reported, not discarded.")
out.mkdir(parents=True,exist_ok=True)
(out/"brain-survey-summary.json").write_text(json.dumps(report,indent=2)+"\n",encoding="utf-8")
with (out/"brain-survey-worlds.csv").open("w",newline="",encoding="utf-8") as fp:
    w=csv.writer(fp);w.writerow(["world","initial_charge","mode","dead"]+list(metrics))
    for row in rows:
        for name,v in row["arms"].items():
            w.writerow([row["id"],v["initial"]["energy"],name,v["dead"]]+[v[m] for m in metrics])
print(json.dumps(report,separators=(",",":")))
