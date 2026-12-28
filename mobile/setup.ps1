# Chuẩn bị app (chạy 1 lần, chạy lại được): sinh thư mục Android/iOS, cài gói, thêm quyền.
$ErrorActionPreference = "Continue"
Set-Location $PSScriptRoot
$flutter = (Get-Command flutter -ErrorAction SilentlyContinue).Source
if (-not $flutter) { $flutter = "C:\src\flutter\bin\flutter.bat" }
if (-not (Test-Path $flutter)) { Write-Host "Chua tim thay Flutter SDK." -ForegroundColor Red; exit 1 }

if (-not (Test-Path "android")) {
    & $flutter create . --project-name resorthub --org vn.congty --platforms android,ios
    if ($LASTEXITCODE) { exit 1 }
    Remove-Item "test\widget_test.dart" -ErrorAction SilentlyContinue
}
& $flutter pub get
if ($LASTEXITCODE) { exit 1 }

$utf8 = New-Object System.Text.UTF8Encoding $false
$manifest = Join-Path $PSScriptRoot "android\app\src\main\AndroidManifest.xml"
$xml = [IO.File]::ReadAllText($manifest)
if ($xml -notmatch "android.permission.INTERNET") { $xml = $xml -replace "<application", "<uses-permission android:name=`"android.permission.INTERNET`"/>`r`n    <application" }
# HTTP chỉ để thử trong mạng nội bộ; khi có HTTPS hãy bỏ usesCleartextTraffic.
if ($xml -notmatch "usesCleartextTraffic") { $xml = $xml -replace "<application", "<application android:usesCleartextTraffic=`"true`"" }
$xml = $xml -replace 'android:label="resorthub"', 'android:label="ResortHub"'
[IO.File]::WriteAllText($manifest, $xml, $utf8)

$plist = Join-Path $PSScriptRoot "ios\Runner\Info.plist"
$p = [IO.File]::ReadAllText($plist)
if ($p -notmatch "NSCameraUsageDescription") {
    $p = $p -replace "(?s)</dict>\s*</plist>", "`t<key>NSCameraUsageDescription</key>`n`t<string>Chụp ảnh chỗ hỏng và đồ thất lạc.</string>`n`t<key>NSPhotoLibraryUsageDescription</key>`n`t<string>Chọn ảnh đính kèm.</string>`n</dict>`n</plist>"
    [IO.File]::WriteAllText($plist, $p, $utf8)
}
Write-Host "Xong." -ForegroundColor Green
exit 0
