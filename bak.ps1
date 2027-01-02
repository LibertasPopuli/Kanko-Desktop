& {
$k = "$env:LOCALAPPDATA\KankoPCHardware"; $e = "$k\current\KankoPCHardware.exe"; $gun = (Get-Date).AddDays(-3)
"Windows: " + (Get-CimInstance Win32_OperatingSystem).Caption + " " + [Environment]::OSVersion.Version + " " + $env:PROCESSOR_ARCHITECTURE
"Kurulu: " + (Test-Path $e) + " / dosya sayisi: " + @(Get-ChildItem "$k\current" -ErrorAction SilentlyContinue).Count
"Akilli Uygulama Denetimi (0 kapali, 1 acik, 2 deneme): " + (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy' -ErrorAction SilentlyContinue).VerifiedAndReputablePolicyState
"Virus programi: " + ((Get-CimInstance -Namespace root/SecurityCenter2 -ClassName AntiVirusProduct -ErrorAction SilentlyContinue).displayName -join ', ')
"WebView2: " + ((Get-ChildItem "${env:ProgramFiles(x86)}\Microsoft\EdgeWebView\Application" -Directory -ErrorAction SilentlyContinue).Name -join ', ')
"Ekranlar: " + $(Add-Type -AssemblyName System.Windows.Forms; ([Windows.Forms.Screen]::AllScreens | % { "$($_.Bounds)" }) -join ' ')
"Ekran karti: " + ((Get-CimInstance Win32_VideoController).Name -join ', ')
$d = "$k.Data"; "Ayar klasoru: " + ((Get-ChildItem $d -ErrorAction SilentlyContinue | % { "$($_.Name) $($_.Length)" }) -join ', ')
if (Test-Path "$d\settings.json") { try { $a = Get-Content "$d\settings.json" -Raw -Encoding UTF8 | ConvertFrom-Json; "Ayarlar: " + ($a | select window,tray,mini,island,clip,battery,report,firstRun,seenVersion,updateTried | ConvertTo-Json -Compress) } catch { "Ayarlar okunamadi" } }
if (Test-Path $e) { Get-Process KankoPCHardware -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 2
try { $p = Start-Process $e -PassThru -ErrorAction Stop; foreach ($sn in 5,20) { Start-Sleep $sn; $p.Refresh(); if ($p.HasExited) { "Acma: kapandi, kod " + $p.ExitCode; break }
"Acma: calisiyor, pencere '$($p.MainWindowTitle)' $($p.MainWindowHandle) yanit=$($p.Responding) islemci=$([int]$p.CPU) sn, is parcacigi=$($p.Threads.Count), ilki=$($p.Threads[0].ThreadState)/$($p.Threads[0].WaitReason), webview=$(@(Get-CimInstance Win32_Process -Filter "ParentProcessId=$($p.Id)").Name -join ',')" } } catch { "Acma: HATA " + $_.Exception.Message } }
"--- Defender"; Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-Windows Defender/Operational'; Id=1116,1117,1121; StartTime=$gun} -MaxEvents 5 -ErrorAction SilentlyContinue | % { "$($_.TimeCreated) " + ($_.Message -replace '\s+', ' ') }
"--- Engellenenler"; Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-CodeIntegrity/Operational'; StartTime=$gun} -MaxEvents 300 -ErrorAction SilentlyContinue | ? { $_.Message -match 'Kanko' } | select -First 5 | % { "$($_.Id) " + ($_.Message -replace '\s+', ' ') }
"--- Cokme"; Get-WinEvent -FilterHashtable @{LogName='Application'; ProviderName='Application Error','.NET Runtime'; StartTime=$gun} -ErrorAction SilentlyContinue | ? { $_.Message -match 'Kanko' } | select -First 3 | % { ($_.Message -replace '\s+', ' ') }
"--- Kurulum"; Get-ChildItem "$env:LOCALAPPDATA\velopack\*.log" -ErrorAction SilentlyContinue | % { Get-Content $_ -Tail 15 }
} *>&1 | Out-String -Width 400 | % { $_.Replace($env:USERNAME, 'KULLANICI') } | Set-Content "$env:TEMP\kanko-sonuc.txt" -Encoding UTF8; notepad "$env:TEMP\kanko-sonuc.txt"
