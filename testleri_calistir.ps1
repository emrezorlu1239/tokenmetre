# db\05_tests.sql dosyasını çalıştırır ve çıktıyı db\05_tests_cikti.txt dosyasına yazar.
# Testlerdeki değişikliklerin hepsi ROLLBACK ile geri alınır; beklenen hatalar kuralların çalıştığını gösterir.
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$env:PGCLIENTENCODING = "UTF8"
$env:LC_MESSAGES = "C"   # psql etiketleri İngilizce (konsolda karakter bozulmasın)
chcp 65001 | Out-Null
[Console]::OutputEncoding = [Text.Encoding]::UTF8

$psql = (Get-Command psql -ErrorAction SilentlyContinue).Source
if (-not $psql) {
    $psql = Get-ChildItem "C:\Program Files\PostgreSQL\*\bin\psql.exe" -ErrorAction SilentlyContinue |
            Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if (-not $psql) { throw "psql bulunamadı. PostgreSQL kurulu mu?" }

$json = Get-Content "src\Tokenmetre\ayarlar.json" -Raw -Encoding UTF8
$sifre = [regex]::Match($json, 'Password=([^";]*)').Groups[1].Value
if (-not $sifre -or $sifre -eq "SIFRENIZ") {
    $secure = Read-Host "postgres kullanıcısının şifresi" -AsSecureString
    $sifre = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure))
}
$env:PGPASSWORD = $sifre

$cikti = "db\05_tests_cikti.txt"
cmd /c "`"$psql`" -X -e -h localhost -U postgres -d yz_maliyet_masaustu -f db\05_tests.sql > $cikti 2>&1"
Get-Content $cikti -Encoding UTF8
Write-Host ""
Write-Host "Çıktı kaydedildi: $cikti" -ForegroundColor Green
Read-Host "Kapatmak için Enter"
