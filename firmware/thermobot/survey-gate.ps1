# SPDX-License-Identifier: MIT OR Apache-2.0
param([ValidateRange(0,3)][int]$Shard=0)
$ErrorActionPreference='Stop'
# Fixed protocol, independent of observed outcomes. Four new strata of ten worlds.
# Each shard has ten paired worlds, two durations and multiple obstacle counts.
function Phase([string]$Name,[double]$Base,[double]$GX,[double]$GY,[double]$Wave,[int]$Instructions){
    @{Name=$Name;TemperatureBase=$Base;GradientX=$GX;GradientY=$GY;Wave=$Wave;Instructions=$Instructions}
}
function New-Case([int]$Index){
    $group=[int][Math]::Floor($Index/10);$k=$Index%10
    $angle=2*[Math]::PI*(($k*29+$group*19+11)%100)/100
    $gx=12*[Math]::Cos($angle);$gy=12*[Math]::Sin($angle)
    $base=24-($gx+$gy)/2
    $wave=if($group -eq 3){3.0}else{0.0}
    $budget=if(($k%2) -eq 0){1000000}else{2000000}
    $a=Phase 'A' $base $gx $gy $wave $budget
    $b=switch($group){
        0 {Phase 'B' $base $gx $gy $wave $budget}
        1 {Phase 'B' (48-$base) (-$gx) (-$gy) 0 $budget}
        2 {Phase 'B' (24-($gx-$gy)/2) (-$gy) $gx 0 $budget}
        3 {Phase 'B' ($base+3) $gx $gy (-$wave) $budget}
    }
    $c=Phase 'A-return' $base $gx $gy $wave $budget
    $name=@('static','reversal','rotation','wave-shift')[$group]
    return @{id=$Index;stratum=$name;seed=(1703000+$Index*104729);world=@{Width=(950+80*($k%4));Height=(850+120*(($k+2)%3));RandomStart=$true;RandomObstacles=(($k+1)%4);Rectangles=@()};phases=@($a,$b,$c);budget=(3*$budget)}
}
function Run-PairMember($Case,[string]$Mode){
    $id=$Case.id;$output="survey-$id-$Mode";$configPath="dist/survey-config-$id-$Mode.json"
    $cfg=@{Firmware="thermobot/thermobot-$Mode.bin";Output=$output;Instructions=$Case.budget;TicksPerSecond=100000;Obstacles=$true;Repeat=1;Trace=$false;ObserveThermobot=$true;Seed=$Case.seed;World=$Case.world;ThermalPhases=$Case.phases;ExperienceCheckpoint=$true}
    $cfg | ConvertTo-Json -Depth 10 | Set-Content $configPath
    & dist/VELOX-Experiment.exe $configPath | Out-Null
    if($LASTEXITCODE -ne 0){throw "Survey guest failed: $output"}
    $r=@(Get-Content "dist/$output/summary.json" -Raw | ConvertFrom-Json)
    if($r.Count -ne 1){throw "Wrong trial count: $output"}
    $t=$r[0];$expected=switch($Mode){'paced-plan-control'{23};'paced-plan'{24};'paced-plan-gated'{25};default{throw 'Unknown mode'}}
    if($t.instructions -ne $Case.budget -or $t.observation.mode -ne $expected -or $t.phases.Count -ne 3 -or $t.experience.accepted -ne 1 -or $t.experience.restored -ne 0){throw "Invalid trial: $output"}
    $end=0;$prev=$null
    $sumTime=0.0;$sumComfort=0.0;$sumDiscomfort=0.0;$sumContact=0.0
    foreach($p in $t.phases){
        if($p.start_instruction -ne $end -or $p.seconds -le 0 -or $p.comfort_seconds -lt -1e-6 -or $p.comfort_seconds -gt ($p.seconds+1e-6) -or $p.contact_seconds -lt -1e-6 -or $p.contact_seconds -gt ($p.seconds+1e-6)){throw "Invalid phase accounting: $output"}
        if($prev){
            if($p.start_ticks -ne $prev.end_ticks -or $p.guest.epochs -le $prev.guest.epochs){throw "Guest discontinuity: $output"}
            foreach($key in @('x_mm','y_mm','heading_rad','distance_mm')){if([Math]::Abs([double]$p.start_pose.$key-[double]$prev.end_pose.$key) -gt 1e-6){throw "Pose discontinuity: $output"}}
        }
        $end=$p.end_instruction;$prev=$p
        $sumTime+=$p.seconds;$sumComfort+=$p.comfort_seconds;$sumDiscomfort+=$p.discomfort_degree_seconds;$sumContact+=$p.contact_seconds
    }
    if($end -ne $Case.budget -or [Math]::Abs($sumTime-$t.seconds) -gt 1e-6 -or [Math]::Abs($sumComfort-$t.comfort_seconds) -gt 1e-6 -or [Math]::Abs($sumContact-$t.contact_seconds) -gt 1e-6 -or [Math]::Abs($sumDiscomfort-$t.discomfort_degree_seconds) -gt 1e-6){throw "Totals mismatch: $output"}
    $g=$t.phases[-1].guest
    if($g.mode -ne $expected -or $g.epochs -ne $t.observation.epochs -or $g.plan.changed -gt $g.plan.considered){throw "Invalid telemetry: $output"}
    $folder="dist/GATE-SURVEY-$Shard/raw/$output";New-Item -ItemType Directory -Force $folder | Out-Null
    # Keep raw summaries/phase/world manifests, not full trajectories, for compact evidence.
    foreach($file in @('summary.json','world.json','phases.json')){Copy-Item (Join-Path $t.directory $file) "$folder/$file"}
    Copy-Item $configPath "$folder/config.json"
    Remove-Item "dist/$output" -Recurse -Force
    Remove-Item $configPath
    return @{initial=$t.initial;comfort=($t.comfort_seconds/$t.seconds);discomfort=($t.discomfort_degree_seconds/$t.seconds);contact=($t.contact_seconds/$t.seconds);seconds=$t.seconds;epochs=$g.epochs;considered=$g.plan.considered;changed=$g.plan.changed;scored=$g.trust.scored;phases=$t.phases}
}
$pairs=@()
for($i=$Shard*10;$i -lt ($Shard+1)*10;$i++){
    $case=New-Case $i
    $modes=@('paced-plan-control','paced-plan','paced-plan-gated')
    $r=@{}
    # Balanced cyclic order across worlds, no outcome-dependent choices.
    for($j=0;$j -lt 3;$j++){
        $mode=$modes[($i+$j)%3];$r[$mode]=Run-PairMember $case $mode
    }
    $control=$r['paced-plan-control'];$fixed=$r['paced-plan'];$model=$r['paced-plan-gated']
    foreach($variant in @($fixed,$model)){
        if(($control.initial | ConvertTo-Json -Depth 10 -Compress) -ne ($variant.initial | ConvertTo-Json -Depth 10 -Compress)){throw "Unpaired world $i"}
        if([Math]::Abs([long]$control.epochs-[long]$variant.epochs) -gt 8){throw "Decision count mismatch $i"}
    }
    $pairs+=@{case=$case;control=$control;fixed=$fixed;model=$model}
    Write-Host ("World {0}: control={1:F4}, fixed={2:F4}, gated={3:F4}" -f $i,$control.comfort,$fixed.comfort,$model.comfort)
}
@{protocol='gate-survey-v1';shard=$Shard;pairs=$pairs} | ConvertTo-Json -Depth 20 | Set-Content "dist/GATE-SURVEY-$Shard/pairs.json"
