# SPDX-License-Identifier: MIT OR Apache-2.0
param([ValidateRange(0,3)][int]$Shard=0)
$ErrorActionPreference='Stop'
# Accelerated finite battery: 8 percent initial modeled charge, same for all arms.
# Full capacity is normalized 100; short life is intentional for CI.
$modes=@('random','table','mlp','reservoir','still')
$rows=@()
for($i=$Shard*2;$i -lt ($Shard+1)*2;$i++){
    $angle=2*[Math]::PI*(($i*31+7)%100)/100
    $gx=20*[Math]::Cos($angle);$gy=20*[Math]::Sin($angle)
    $base=24-($gx+$gy)/2
    $world=@{Width=1000;Height=1000;RandomStart=$true;RandomObstacles=($i%3);Rectangles=@();TemperatureBase=$base;GradientX=$gx;GradientY=$gy;Wave=1.0}
    $results=@()
    for($j=0;$j -lt 5;$j++){
        $mode=($i+$j)%5;$name=$modes[$mode]
        $out="SURVIVAL-$Shard/world-$i-$name"
        $config=@{Firmware="survival/survival-$name.bin";Output=$out;Seed=(410000+$i*65537);Mode=$mode;Instructions=25000000;TicksPerSecond=100000;Obstacles=$true;World=$world;InitialEnergy=8.0}
        $cfg="dist/survival-$i-$name.json";$config | ConvertTo-Json -Depth 8 | Set-Content $cfg
        & dist/VELOX-Survival.exe $cfg | Out-Null
        if($LASTEXITCODE -ne 0){throw "Survival failed: $i $name"}
        $r=Get-Content "dist/$out/summary.json" -Raw | ConvertFrom-Json
        if($r.mode -ne $mode -or $r.epochs -lt 1 -or $r.lifetime_seconds -le 0 -or $r.remaining_energy -lt 0 -or $r.comfort_fraction -lt 0 -or $r.comfort_fraction -gt 1.000001){throw "Bad survival metrics"}
        if($mode -in @(1,2,3) -and ($r.updates -lt 1 -or $r.weight_changes -lt 1)){throw "Agent did not learn: $name"}
        if($mode -eq 4 -and $r.travel_mm -gt .000001){throw 'Still baseline moved'}
        if($r.dead -and $r.remaining_energy -ne 0){throw 'Invalid death state'}
        Copy-Item $cfg "dist/$out/config.json";Remove-Item $cfg
        $results+=@{name=$name;result=$r}
    }
    $first=$results[0].result.initial | ConvertTo-Json -Depth 10 -Compress
    foreach($x in $results){if(($x.result.initial | ConvertTo-Json -Depth 10 -Compress) -ne $first){throw "Unpaired survival world $i"}}
    $rows+=@{id=$i;results=$results}
}
@{protocol='survival-v1';worlds=$rows} | ConvertTo-Json -Depth 16 | Set-Content "dist/SURVIVAL-$Shard/survival.json"
