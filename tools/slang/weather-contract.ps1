param([string]$Root = (Join-Path $PSScriptRoot '..\..'))
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $Root).Path
$dir=Join-Path $root 'src/EarthExpeditions/shaders/slang'
function Verify([bool]$yes,[string]$name){if(!$yes){throw "RED $name"};Write-Output "PASS $name"}
function Sample([double]$x,[double]$y,[double]$t){
    $qx=$x-0.8*3*$t; $qy=$y-0.6*3*$t
    $along=$qx*0.8+$qy*0.6; $across=-$qx*0.6+$qy*0.8
    $large=.5+.5*[Math]::Sin($along*.047)
    $a=.25+.55*$large+.13*[Math]::Sin($across*.11+$along*.073)
    $b=.12*[Math]::Sin($across*.055)
    return @((0.8*$a-0.6*$b),(0.6*$a+0.8*$b))
}
function Bend([double]$x,[double]$y,[double]$h,[double]$t){
    $v=Sample $x $y $t; $f=[Math]::Clamp($h/16.0,0,1); $a=.42*$f*$f
    return @(($v[0]*$a),($v[1]*$a))
}
function Dist($a,$b){return [Math]::Sqrt([Math]::Pow($a[0]-$b[0],2)+[Math]::Pow($a[1]-$b[1],2))}
$max=0.0; $worst=0.0; $stable=$true; $moving=$false
for($k=0;$k -lt 500;$k++){
    $x=-2500.0+253.7*$k%5000;$y=-2500.0+367.3*$k%5000;$t=17.5*$k
    $a=Bend $x $y 30 $t
    $max=[Math]::Max($max,(Dist $a @(0.0,0.0)))
    $rootPoint=Bend $x $y 0 $t; $stable=$stable -and ((Dist $rootPoint @(0.0,0.0)) -eq 0)
    $dt=.1
    $m=Bend ($x+0.8*3*$dt) ($y+0.6*3*$dt) 30 ($t+$dt)
    $worst=[Math]::Max($worst,(Dist $a $m)); $moving=$moving -or ((Dist $a (Bend $x $y 30 ($t+1))) -gt .001)
}
Verify ($max -lt .4) "500 numerical mirror samples: bend bound max=$max m"
Verify $stable 'roots exactly fixed'
Verify ($worst -lt 1e-10) "gust advection invariance worst=$worst m"
Verify $moving 'wind changes over time'
$weather=Get-Content -Raw -LiteralPath (Join-Path $dir meteo.slang)
Verify ($weather.Contains('q = p - VENT_AXE * (3.0 * t)') -and $weather.Contains('0.42 * a * a') -and $weather.Contains('p - VENT_AXE * (6.0 * t)')) 'mirror constants match exact source'
Verify (!$weather.Contains('C.oeil') -and !$weather.Contains('vk::binding') -and !$weather.Contains('push_constant')) 'weather pure world/time functions and no new resource'
$comm=Get-Content -Raw -LiteralPath (Join-Path $dir commun.slang)
$sky=Get-Content -Raw -LiteralPath (Join-Path $dir ciel.slang)
$air=Get-Content -Raw -LiteralPath (Join-Path $dir air.slang)
Verify ($comm.Contains('brique[3].x') -and $comm.Contains('solA(p) + dessus') -and $sky.Contains('NUAGE_Z - C.oeil.z') -and $comm.Contains('nuageOmbre(') -and $sky.Contains('nuageDensite(') -and $weather.Contains('z >= NUAGE_Z')) 'cloud projection common plane and day gate'
Verify ([regex]::Matches($air,'nuageOmbre\(').Count -eq 1 -and $air.Contains('jourRelief(p.xy, sol, 0.0) * cloud')) 'one cloud sample per air ray'
$forest=Get-Content -Raw -LiteralPath (Join-Path $dir foret.slang)
$leaves=Get-Content -Raw -LiteralPath (Join-Path $dir feuille.slang)
$spots=Get-Content -Raw -LiteralPath (Join-Path $dir tache.slang)
Verify ($forest.Contains('solA(k.tronc)') -and $leaves.Contains('poussee(k)') -and $spots.Contains('poussee(k)')) 'shared tree anchor across LOD'
$water=Get-Content -Raw -LiteralPath (Join-Path $dir eau.slang)
Verify ($water.Contains('lerp(A.xyz, B.xyz') -and $water.Contains('solA(p.xy) + 0.15') -and $water.Contains('solA(p.xy) + 0.8') -and $water.Contains('age * age * 12.0') -and $water.Contains('flowPhase')) 'water trajectory/clamp and visual-only flow phase'
Write-Output 'Source + numerical mirror only; NOT Slang compilation, GPU evidence or weather validation.'