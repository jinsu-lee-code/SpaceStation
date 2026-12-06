# 검증용 빌드 "뒤에서 조작" 도우미 (2026-12-07) — 진짜 마우스 · 키보드를 쓰지 않고, 게임 창이 뒤에 있어도 조작 · 화면 찍기.
# 게임 쪽 = PlayCheckRemote (검증용 빌드를 -remoteinput으로 켤 때만). 명령 파일을 게임의 remote 폴더에 놓고 결과(.done)를 기다린다.
# 좌표 = -Shot으로 찍은 그림의 픽셀 (왼쪽 위 = 0,0) 그대로.
# 예: -Launch                                  (게임을 뒤에서 조작 모드로 켜고 창을 맨 뒤로)
#     -Shot a.png                              (화면 찍기 — 창이 가려져 있어도 됨)
#     -Click "640,360"  [-Right | -Middle] [-Double] [-Shift] [-Ctrl] [-Alt]   (-Shot b.png를 같이 주면 누른 뒤 찍음)
#     -Hover "640,360"                         (마우스만 올려 둠 — 툴팁)
#     -Wheel "640,360" -Dy 3                   (휠 3칸 위로, -Dy -3 = 아래로)
#     -Tap v  /  -Hold w -Ms 1500              (키 한 번 · 누르고 있기, -Shift 등과 함께 가능)
#     -Look "200,0"                            (마우스 상대 이동 — 1인칭 시점, + = 오른쪽 · 아래)
#     -MDrag "300,0" -At "640,420" [-Shift]    (가운데 버튼 누른 채 끌기)  /  -Drag "100,0" -At "x,y" (왼쪽 버튼)
#     -Text "답 적기"                          (선택된 입력 칸에 글자 — 입력 칸을 먼저 클릭)
#     -Close                                   (게임 끄기 요청 — 창 닫기와 같음)
param(
    [switch]$Launch,
    [string]$Exe = "C:\Users\mbc\PlayCheckRuns\builds\current\AnotherEarthPlayCheck.exe",
    [string]$Shot,
    [int]$After = 300,
    [string]$Click,
    [switch]$Right,
    [switch]$Middle,
    [switch]$Double,
    [string]$Hover,
    [string]$Wheel,
    [int]$Dy = 0,
    [string]$Tap,
    [string]$Hold,
    [int]$Ms = 500,
    [string]$Look,
    [string]$Move,
    [string]$MDrag,
    [string]$Drag,
    [string]$At,
    [string]$Text,
    [switch]$Shift,
    [switch]$Ctrl,
    [switch]$Alt,
    [switch]$Close,
    [int]$Timeout = 20
)

$ErrorActionPreference = "Stop"
$ProcessName = [IO.Path]::GetFileNameWithoutExtension($Exe)
$Remote = Join-Path $env:USERPROFILE "AppData\LocalLow\BinaryCompany\Another Earth PlayCheck\PlayCheck\remote"
$Utf8 = New-Object Text.UTF8Encoding $false

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class RemoteWindow {
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    public static void SendToBack(IntPtr h) {
        if (IsIconic(h)) ShowWindow(h, 4); // SW_SHOWNOACTIVATE — 최소화되면 게임이 그리지 않음
        SetWindowPos(h, new IntPtr(1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10); // HWND_BOTTOM · 크기 · 위치 그대로 · 활성화 안 함
    }
}
"@

function Get-Game {
    Get-Process -Name $ProcessName -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } | Select-Object -First 1
}

function Mods {
    $m = @()
    if ($Shift) { $m += "shift" }
    if ($Ctrl) { $m += "ctrl" }
    if ($Alt) { $m += "alt" }
    return ($m -join " ")
}

function Pair([string]$value, [string]$what) {
    $p = $value.Split(',')
    if ($p.Length -ne 2) { Write-Output "$what 형식은 `"x,y`" 입니다: $value"; exit 2 }
    return "$([int][double]$p[0].Trim()) $([int][double]$p[1].Trim())"
}

if ($Launch) {
    if (Get-Game) { Write-Output "게임이 이미 켜져 있음"; exit 0 }
    if (Test-Path (Join-Path $Remote "ready")) { Remove-Item (Join-Path $Remote "ready") -Force }
    Start-Process -FilePath $Exe -ArgumentList "-screen-fullscreen 0 -screen-width 1280 -screen-height 720 -remoteinput" | Out-Null
    $until = (Get-Date).AddSeconds(90)
    while (-not (Test-Path (Join-Path $Remote "ready"))) {
        if ((Get-Date) -gt $until) { Write-Output "게임이 준비되지 않음 (90초)"; exit 4 }
        Start-Sleep -Milliseconds 250
    }
    $g = Get-Game
    if ($g) { [RemoteWindow]::SendToBack($g.MainWindowHandle) }
    Write-Output "켜짐 · 뒤에서 조작 준비됨 ($([IO.File]::ReadAllText((Join-Path $Remote 'ready'))))"
    exit 0
}

$game = Get-Game
if ($game -eq $null) { Write-Output "게임이 꺼져 있음 (-Launch로 켜기)"; exit 2 }
if (-not (Test-Path (Join-Path $Remote "ready"))) { Write-Output "뒤에서 조작이 꺼져 있음 — 게임을 -Launch로 다시 켜야 함"; exit 2 }
if ([RemoteWindow]::IsIconic($game.MainWindowHandle)) { [RemoteWindow]::SendToBack($game.MainWindowHandle) }

if ($Close) {
    [void]$game.CloseMainWindow()
    Write-Output "끄기 요청함 (끝 질문 창이 뜨면 답한 뒤 다시)"
    exit 0
}

$lines = New-Object System.Collections.Generic.List[string]
$mods = Mods
$extraWait = 0
if ($Hover) { $lines.Add("hover $(Pair $Hover 'Hover')") }
if ($Click) {
    $button = "left"; if ($Right) { $button = "right" }; if ($Middle) { $button = "middle" }
    $count = 1; if ($Double) { $count = 2 }
    $lines.Add("click $(Pair $Click 'Click') $button $count $mods".Trim())
}
if ($Wheel) { $lines.Add("wheel $(Pair $Wheel 'Wheel') $Dy") }
if ($Tap) { $lines.Add("key $Tap 80 $mods".Trim()) }
if ($Hold) { $lines.Add("key $Hold $Ms $mods".Trim()); $extraWait += $Ms }
if ($Move -and -not $Look) { $Look = $Move }
if ($Look) { $lines.Add("look $(Pair $Look 'Look')") }
if ($MDrag -or $Drag) {
    if (-not $At) { Write-Output "끌기는 -At `"x,y`" (시작 자리)가 필요함"; exit 2 }
    $button = "left"; $amount = $Drag
    if ($MDrag) { $button = "middle"; $amount = $MDrag }
    $lines.Add("drag $button $(Pair $At 'At') $(Pair $amount 'Drag') $mods".Trim())
}
if ($Text) { $lines.Add("text $Text") }
if ($Shot) {
    $target = $Shot
    if (-not [IO.Path]::IsPathRooted($target)) { $target = Join-Path (Get-Location).Path $target }
    if ($lines.Count -gt 0 -and $After -gt 0) { $lines.Add("wait $After"); $extraWait += $After }
    $lines.Add("shot $target")
}
if ($lines.Count -eq 0) { Write-Output "할 일이 없음 (-Click · -Tap · -Shot 등)"; exit 2 }

$name = "{0}_{1}_{2}" -f (Get-Date).ToString("yyyyMMddHHmmssfff"), $PID, (Get-Random -Minimum 1000 -Maximum 9999)
$cmd = Join-Path $Remote "$name.cmd"
$done = Join-Path $Remote "$name.done"
[IO.File]::WriteAllText("$cmd.tmp", ($lines -join "`n"), $Utf8)
Move-Item "$cmd.tmp" $cmd -Force

$until = (Get-Date).AddSeconds($Timeout).AddMilliseconds($extraWait)
while (-not (Test-Path $done)) {
    if ($game.HasExited) {
        Write-Output "게임이 꺼짐 (명령 뒤에 끝남)"
        exit 0
    }
    if ((Get-Date) -gt $until) {
        if (Test-Path $cmd) { Remove-Item $cmd -Force -ErrorAction SilentlyContinue }
        Write-Output "게임이 답하지 않음 ($($Timeout)초 — 불러오는 중이거나 멈춤)"
        exit 4
    }
    Start-Sleep -Milliseconds 30
}
Start-Sleep -Milliseconds 20
$result = [IO.File]::ReadAllText($done, $Utf8).Trim()
Remove-Item $done -Force -ErrorAction SilentlyContinue
Write-Output $result
