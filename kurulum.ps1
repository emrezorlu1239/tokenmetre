# Veritabanını oluşturur (varsa sıfırlar) ve tüm SQL dosyalarını sırayla yükler.
# Kullanım:  .\kurulum.ps1            (postgres şifresini sorar)
#            .\kurulum.ps1 -Sifre xyz
param([string]$Sifre, [string]$Sunucu = "localhost", [int]$Port = 5432, [string]$VeriTabani = "yz_maliyet_masaustu")
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

if (-not $Sifre) {
    # ayarlar.json'da kayıtlı şifre varsa onu kullan (baslat.cmd ilk açılışta yazar)
    $json = Get-Content "src\Tokenmetre\ayarlar.json" -Raw -Encoding UTF8 -ErrorAction SilentlyContinue
    $kayitli = [regex]::Match([string]$json, 'Password=([^";]*)').Groups[1].Value
    if ($kayitli -and $kayitli -ne "SIFRENIZ") { $Sifre = $kayitli }
}
if (-not $Sifre) {
    $secure = Read-Host "postgres kullanıcısının şifresi" -AsSecureString
    $Sifre = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure))
}
$env:PGPASSWORD = $Sifre
$env:PGCLIENTENCODING = "UTF8"

# psql'i bul (PATH'te yoksa varsayılan kurulum klasörlerine bak)
$psql = (Get-Command psql -ErrorAction SilentlyContinue).Source
if (-not $psql) {
    $psql = Get-ChildItem "C:\Program Files\PostgreSQL\*\bin\psql.exe" -ErrorAction SilentlyContinue |
            Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if (-not $psql) { throw "psql bulunamadı. PostgreSQL kurulu mu?" }

$common = @("-h", $Sunucu, "-p", $Port, "-U", "postgres")
Write-Host "Veritabanı hazırlanıyor: $VeriTabani"
& $psql @common -d postgres -q -c "DROP DATABASE IF EXISTS $VeriTabani WITH (FORCE);"
& $psql @common -d postgres -q -c "CREATE DATABASE $VeriTabani ENCODING 'UTF8' TEMPLATE template0;"
if ($LASTEXITCODE -ne 0) { throw "Veritabanı oluşturulamadı. Şifre doğru mu?" }

foreach ($f in "00_reset", "01_schema", "02_functions", "03_triggers", "04_seed") {
    Write-Host "  $f.sql"
    & $psql @common -d $VeriTabani -q -v ON_ERROR_STOP=1 -f "db\$f.sql" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "$f.sql yüklenirken hata oluştu." }
}
Write-Host "Tamam. Şimdi src\Tokenmetre\ayarlar.json içindeki şifreyi güncelleyip Tokenmetre.sln'i açın."
