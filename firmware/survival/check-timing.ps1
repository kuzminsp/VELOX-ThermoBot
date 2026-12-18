# SPDX-License-Identifier: MIT OR Apache-2.0
$ErrorActionPreference='Stop'
$modes=@{reservoir=3;reservoir4=5;reservoir16=6;'reservoir-decay'=7;'pwm-test'=8}
foreach($name in $modes.Keys){
    $cfg=@{Firmware="survival/survival-$name.bin";Output="TIMING-$name";Seed=92731;Mode=$modes[$name];Instructions=4000000;TicksPerSecond=100000;Obstacles=$true;InitialEnergy=100;World=@{RandomStart=$true;RandomObstacles=2;Rectangles=@();TemperatureBase=15;GradientX=18;GradientY=0;Wave=1}}
    $cfg | ConvertTo-Json -Depth 8 | Set-Content dist/timing-config.json
    & dist/VELOX-Survival.exe dist/timing-config.json
    if($LASTEXITCODE -ne 0){throw "Timing smoke failed: $name"}
    $r=Get-Content "dist/TIMING-$name/summary.json" -Raw | ConvertFrom-Json
    if($r.overruns -ne 0 -or $r.timing.completed -lt 64){throw "Timing invalid: $name"}
}
Remove-Item dist/timing-config.json
