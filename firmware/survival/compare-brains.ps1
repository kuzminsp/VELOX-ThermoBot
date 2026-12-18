# SPDX-License-Identifier: MIT OR Apache-2.0
param([ValidateRange(0,7)][int]$Shard=0)
$ErrorActionPreference='Stop'
# Health model, alternating static and dynamic pairs; reuse of v0.10.1 worlds: 16% and 100% charge, common 300 s horizon.
# The full-charge cohort is an energy-retention test; censored lives are not deaths.
$modes=@('random','table','mlp','reservoir','still','reservoir4','reservoir16','reservoir-decay')
$arms=@(3,5,6,7,4)
$rows=@()
for($i=$Shard*5;$i -lt ($Shard+1)*5;$i++){
    $angle=2*[Math]::PI*(($i*43+19)%100)/100
    $gx=18*[Math]::Cos($angle);$gy=18*[Math]::Sin($angle)
    $base=24-($gx+$gy)/2
    $world=@{Width=(900+100*($i%4));Height=(900+100*(($i+1)%3));RandomStart=$true;RandomObstacles=($i%4);Rectangles=@();TemperatureBase=$base;GradientX=$gx;GradientY=$gy;Wave=1.0}
    $results=@()
    for($j=0;$j -lt 5;$j++){
        $mode=$arms[($i+$j)%5];$name=$modes[$mode]
        $out="BRAIN-SURVEY-$Shard/world-$i-$name"
        $config=@{Firmware="survival/survival-$name.bin";Output=$out;Seed=(2100000+$i*104729);Mode=$mode;Instructions=30000000;TicksPerSecond=100000;Obstacles=$true;World=$world;Dynamic=(($i%4) -ge 2);InitialEnergy=$(if($i%2 -eq 0){16.0}else{100.0})}
        $cfg="dist/survival-$i-$name.json";$config | ConvertTo-Json -Depth 8 | Set-Content $cfg
        & dist/VELOX-Survival.exe $cfg | Out-Null
        if($LASTEXITCODE -ne 0){throw "Survival failed: $i $name"}
        $r=Get-Content "dist/$out/summary.json" -Raw | ConvertFrom-Json
        if($r.mode -ne $mode -or $r.epochs -lt 1 -or $r.lifetime_seconds -le 0 -or $r.remaining_energy -lt 0 -or $r.comfort_fraction -lt 0 -or $r.comfort_fraction -gt 1.000001){throw "Bad survival metrics"}
        if($mode -in @(3,5,6,7) -and ($r.updates -lt 1 -or $r.weight_changes -lt 1)){throw "Agent did not learn: $name"}
        if($mode -eq 4 -and $r.travel_mm -gt .000001){throw 'Still baseline moved'}
        if($r.dead -ne (($r.remaining_energy -eq 0) -or ($r.health -eq 0))){throw 'Invalid death state'}
        if($r.overruns -ne 0 -or $r.timing.period_ticks -ne 40960 -or $r.timing.max_compute_ticks -ge 24448){throw 'Invalid motor timing'}
        Copy-Item $cfg "dist/$out/config.json";Remove-Item $cfg
        $results+=@{name=$name;result=$r}
    }
    $first=$results[0].result.initial | ConvertTo-Json -Depth 10 -Compress
    foreach($x in $results){if(($x.result.initial | ConvertTo-Json -Depth 10 -Compress) -ne $first){throw "Unpaired survival world $i"}}
    $rows+=@{id=$i;results=$results}
}
@{protocol='health-v3';worlds=$rows} | ConvertTo-Json -Depth 16 | Set-Content "dist/BRAIN-SURVEY-$Shard/survival.json"
