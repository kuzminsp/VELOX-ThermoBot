# SPDX-License-Identifier: MIT OR Apache-2.0
"""Three matched variants, fresh worlds, shared paired bootstrap implementation."""
import csv
import json
import sys
from pathlib import Path
from survey import summarize, self_test, METRICS

def main(root, out):
    self_test()
    rows=[]
    for p in sorted(root.rglob("pairs.json")):
        data=json.loads(p.read_text(encoding="utf-8-sig"))
        assert data["protocol"]=="gate-survey-v1" and len(data["pairs"])==10
        rows.extend(data["pairs"])
    rows.sort(key=lambda r:r["case"]["id"])
    assert [r["case"]["id"] for r in rows]==list(range(40))
    groups=("static","reversal","rotation","wave-shift")
    for r in rows:
        c=r["case"]
        assert c["seed"]==1703000+c["id"]*104729
        assert c["stratum"]==groups[c["id"]//10]
        assert c["budget"] in (3000000,6000000)
        for key in ("control","fixed","model"):
            v=r[key]
            assert v["initial"]==r["control"]["initial"]
            assert abs(v["epochs"]-r["control"]["epochs"])<=8
            assert 0<=v["comfort"]<=1+1e-9 and 0<=v["contact"]<=1+1e-9
            assert v["discomfort"]>=0 and 0<=v["changed"]<=v["considered"]
    def compare(a,b,subset):
        pairs=[dict(case=r["case"],control=r[a],model=r[b]) for r in subset]
        return {m:summarize(pairs,m) for m in METRICS}
    comps={"gated_vs_fixed":("fixed","model"),"gated_vs_control":("control","model"),
           "fixed_vs_control":("control","fixed")}
    summary=dict(protocol="gate-survey-v1",n=40,primary="comfort",
        comparisons={k:compare(a,b,rows) for k,(a,b) in comps.items()},
        strata={g:{k:compare(a,b,[r for r in rows if r["case"]["stratum"]==g])
                   for k,(a,b) in comps.items()} for g in groups},
        planning={k:{m:sum(r[k][m] for r in rows) for m in ("considered","changed")}
                  for k in ("control","fixed","model")},
        note="Positive paired improvement is better; 10000 stratified bootstrap draws. Mode 25 counters count allowed supported proposals only; mode 23 counters are counterfactual. Synthetic scenario design, no physical validation.")
    assert summary["planning"]["fixed"]["considered"]>0
    # Do not fail or discard a result if the gate never opens.
    out.mkdir(parents=True,exist_ok=True)
    (out/"gate-summary.json").write_text(json.dumps(summary,indent=2)+"\n",encoding="utf-8")
    with (out/"gate-pairs.csv").open("w",newline="",encoding="utf-8") as fp:
        w=csv.writer(fp)
        w.writerow(["id","stratum","seed","instructions"]+[f"{k}_{m}" for k in ("control","fixed","model") for m in METRICS+("considered","changed","epochs")])
        for r in rows:
            c=r["case"]
            w.writerow([c["id"],c["stratum"],c["seed"],c["budget"]]+[r[k][m] for k in ("control","fixed","model") for m in METRICS+("considered","changed","epochs")])
    print(json.dumps(summary,separators=(",",":")))

if __name__=="__main__":
    main(Path(sys.argv[1]),Path(sys.argv[2]))
