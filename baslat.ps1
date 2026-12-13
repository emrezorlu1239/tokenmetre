# Tokenmetre'yi tek adımda başlatır:
#  1) postgres şifresini sorar (yalnızca bu bilgisayarda kalır)
#  2) veritabanı yoksa kurulum.ps1 ile oluşturur ve örnek veriyi yükler
#  3) şifreyi src\Tokenmetre\ayarlar.json dosyasına yazar
#  4) uygulamayı derleyip açar
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$env:PGCLIENTENCODING = "UTF8"

$psql = (Get-Command psql -ErrorAction SilentlyContinue).Source
if (-not $psql) {
    $psql = Get-ChildItem "C:\Program Files\PostgreSQL\*\bin\psql.exe" -ErrorAction SilentlyContinue |
            Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if (-not $psql) { throw "psql bulunamadı. PostgreSQL kurulu mu?" }

$ayar = "src\Tokenmetre\ayarlar.json"
$json = Get-Content $ayar -Raw -Encoding UTF8
$mevcut = [regex]::Match($json, 'Password=([^";]*)').Groups[1].Value

if ($mevcut -and $mevcut -ne "SIFRENIZ") {
    $Sifre = $mevcut
} else {
    $secure = Read-Host "postgres kullanıcısının şifresi" -AsSecureString
    $Sifre = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure))
}
$env:PGPASSWORD = $Sifre

& $psql -h localhost -U postgres -d postgres -tAc "SELECT 1" | Out-Null
if ($LASTEXITCODE -ne 0) { Read-Host "Şifre yanlış ya da PostgreSQL çalışmıyor. Çıkmak için Enter"; exit 1 }

$var = & $psql -h localhost -U postgres -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname='yz_maliyet_masaustu'"
if ($var -ne "1") {
    Write-Host "Veritabanı ilk kez kuruluyor..."
    & "$PSScriptRoot\kurulum.ps1" -Sifre $Sifre
}

$yeni = [regex]::Replace($json, 'Password=[^";]*', "Password=$Sifre")
if ($yeni -ne $json) { [IO.File]::WriteAllText((Resolve-Path $ayar), $yeni, (New-Object Text.UTF8Encoding $false)) }

Write-Host "Uygulama derleniyor..."
dotnet build "src\Tokenmetre\Tokenmetre.csproj" -c Debug -nologo -v q | Out-Null
if ($LASTEXITCODE -ne 0) { dotnet build "src\Tokenmetre\Tokenmetre.csproj" -c Debug -nologo; Read-Host "Derleme hatası. Çıkmak için Enter"; exit 1 }

Start-Process "src\Tokenmetre\bin\Debug\net8.0-windows\Tokenmetre.exe"
Write-Host "Tokenmetre açıldı."
