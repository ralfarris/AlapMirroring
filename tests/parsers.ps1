$ErrorActionPreference = 'Stop'
$asm = [Reflection.Assembly]::LoadFile((Resolve-Path "$PSScriptRoot\..\AlapMirroring.exe"))
$bf = [Reflection.BindingFlags]'Public,NonPublic,Static'
$adb = $asm.GetType('AlapMirroring.Adb')
$fail = 0
function Check($name, $cond) { if ($cond) { "PASS $name" } else { "FAIL $name"; $script:fail++ } }

$out = "List of devices attached`r`nR58M123ABC     device product:x model:SM_G991B device:o1s transport_id:1`r`n192.168.1.7:5555 device product:y model:Pixel_7 device:p transport_id:2`r`nadb-XYZ._adb-tls-connect._tcp unauthorized transport_id:3`r`n"
$d = $adb.GetMethod('ParseDevices', $bf).Invoke($null, @($out))
Check 'devices count' ($d.Count -eq 3)
Check 'usb model' ($d[0].Model -eq 'SM G991B' -and -not $d[0].IsWifi)
Check 'wifi ip' ($d[1].IsWifi -and $d[1].State -eq 'device')
Check 'wifi mdns' ($d[2].IsWifi -and $d[2].State -eq 'unauthorized')

$ip = $adb.GetMethod('ParseWlanIp', $bf).Invoke($null, @("30: wlan0: <BROADCAST> mtu 1500`n    inet 192.168.1.42/24 brd 192.168.1.255 scope global wlan0"))
Check 'wlan ip' ($ip -eq '192.168.1.42')
$src = $adb.GetMethod('ParseRouteSrcIp', $bf).Invoke($null, @("192.168.1.0/24 dev wlan0 proto kernel scope link src 192.168.1.43"))
Check 'route src' ($src -eq '192.168.1.43')

$cam = "[server] INFO: List of cameras:`r`n    --camera-id=0    (back, 4000x3000, fps=[15, 30])`r`n        - 4000x3000`r`n        - 1920x1080`r`n      High speed capture (--camera-high-speed):`r`n        - 1920x1080 (fps=[120])`r`n    --camera-id=1    (front, 3264x2448, fps=[15, 30])`r`n        - 1280x720`r`n"
$s = $adb.GetMethod('ParseCameraSizes', $bf).Invoke($null, @($cam))
Check 'camera sizes' (($s -join ',') -eq '4000x3000,1920x1080,1280x720')

$cfgT = $asm.GetType('AlapMirroring.AppConfig')
$cfg = [Activator]::CreateInstance($cfgT)
$cmd = $asm.GetType('AlapMirroring.ScrcpyCommand').GetMethod('Build', [Type[]]@($cfgT, [string]))
$a = ($cmd.Invoke($null, @($cfg, '192.168.1.7:5555'))) -join ' '
Check 'screen default' ($a -eq '--serial=192.168.1.7:5555 --video-codec=h264 --video-bit-rate=6M --render-driver=direct3d --max-size=1080 --max-fps=60 --stay-awake --display-buffer=45 --audio-buffer=130 --audio-bit-rate=96K --window-title=AlapMirroring')
$cfg.Mode = 'camera'; $cfg.CameraFlip = $true; $cfg.DisplayBufferMs = 100; $cfg.CameraFacing = 'front'
$a = ($cmd.Invoke($null, @($cfg, $null))) -join ' '
Check 'camera' ($a -eq '--video-codec=h264 --video-bit-rate=6M --render-driver=direct3d --video-source=camera --camera-facing=front --camera-size=1920x1080 --camera-fps=30 --display-orientation=flip0 --no-audio --display-buffer=100 --window-title=AlapMirroring')
$devT = $asm.GetType('AlapMirroring.AdbDevice')
$hsDev = [Activator]::CreateInstance($devT); $hsDev.Serial = '192.168.137.42:5555'; $hsDev.IsWifi = $true; $hsDev.IsDirectHotspot = $true; $hsDev.WifiBand = '5G'
$cfg.Mode = 'screen'; $cfg.DisplayBufferMs = -1
$cmd3 = $asm.GetType('AlapMirroring.ScrcpyCommand').GetMethod('Build', [Type[]]@($cfgT, [string], $devT))
$aHs = ($cmd3.Invoke($null, @($cfg, $hsDev.Serial, $hsDev))) -join ' '
Check 'hotspot 5G ultra-low-latency auto profile' ($aHs -like '*--video-bit-rate=6M*--display-buffer=20 --audio-buffer=75 --audio-bit-rate=128K*')
$cfg.Mode = 'screen'; $cfg.DisplayBufferMs = 100; $cfg.MaxSize = '1080'; $cfg.ForwardAudio = $false; $cfg.TurnScreenOff = $true; $cfg.WindowTitle = 'Alap Mirroring'
$list = $cmd.Invoke($null, @($cfg, $null))
$j = $asm.GetType('AlapMirroring.ProcRunner').GetMethod('JoinArgs', $bf).Invoke($null, @(,$list))
Check 'screen opts + quoting' ($j -like '*--max-size=1080 --max-fps=60 --no-audio --stay-awake --turn-screen-off --display-buffer=100 "--window-title=Alap Mirroring"')
$cfg.ControlFromPc = $false
$aNoCtrl = ($cmd.Invoke($null, @($cfg, $null))) -join ' '
Check 'no-control suppresses turn-screen-off' ($aNoCtrl -like '*--no-control*' -and $aNoCtrl -notlike '*--turn-screen-off*' -and $aNoCtrl -notlike '*--stay-awake*')
$band24 = $adb.GetMethod('ParseWifiBand', $bf).Invoke($null, @('Frequency: 2437MHz, Link speed: 144Mbps'))
$band5 = $adb.GetMethod('ParseWifiBand', $bf).Invoke($null, @('Frequency: 5785MHz, Link speed: 433Mbps'))
Check 'wifi band parser' ($band24 -eq '2.4G' -and $band5 -eq '5G')
$adbInst = [Activator]::CreateInstance($adb, @('C:\dummy\bin'))
$envMap = $adb.GetMethod('Env', [Reflection.BindingFlags]'Public,NonPublic,Instance').Invoke($adbInst, @())
Check 'isolated adb server port 5047' ($envMap['ANDROID_ADB_SERVER_PORT'] -eq '5047')

if ($fail) { "FAILED: $fail"; exit 1 } else { "ALL PASS" }
