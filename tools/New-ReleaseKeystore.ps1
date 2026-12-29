# 生成 Dead Frequency 的签名密钥，并设置构建要用的 4 个用户环境变量。
# 密码由你在这个窗口里输入，不会显示出来，也不会写进项目文件。
param(
    [string]$KeystorePath = (Join-Path $env:USERPROFILE 'deadfrequency-upload.keystore'),
    [System.Security.SecureString]$Password,   # 仅供测试；平时不要传，脚本会提示输入
    [switch]$SkipEnvironment                   # 仅供测试；不写环境变量
)
$ErrorActionPreference = 'Stop'
$alias = 'deadfrequency'
$keytool = 'C:\Program Files\Unity\Hub\Editor\6000.3.13f1\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe'

function ConvertTo-Plain([System.Security.SecureString]$value) {
    (New-Object System.Net.NetworkCredential('', $value)).Password
}

if (-not (Test-Path -LiteralPath $keytool)) { Write-Host "找不到 keytool：$keytool" -ForegroundColor Red; exit 1 }
if (Test-Path -LiteralPath $KeystorePath) {
    Write-Host "密钥文件已经存在，为了安全不会覆盖：$KeystorePath" -ForegroundColor Yellow
    exit 1
}

if ($Password) { $plain = ConvertTo-Plain $Password }
else {
    Write-Host '请设置签名密钥的密码（至少 6 位，只用英文字母、数字和符号）。输入时不会显示密码。'
    while ($true) {
        $plain = ConvertTo-Plain (Read-Host '密码' -AsSecureString)
        if ($plain -notmatch '^[\x21-\x7E]{6,}$') { Write-Host '至少 6 位，只能用英文字母、数字和符号，不能有空格。' -ForegroundColor Yellow; continue }
        if ($plain -cne (ConvertTo-Plain (Read-Host '再输入一次' -AsSecureString))) { Write-Host '两次输入不一样，请重来。' -ForegroundColor Yellow; continue }
        break
    }
}

# keytool 从临时环境变量读取密码，所以密码不会出现在命令行里。
$env:DF_TMP_PASS = $plain
$ErrorActionPreference = 'Continue'
try {
    & $keytool -genkeypair -keystore $KeystorePath -storetype PKCS12 -alias $alias -keyalg RSA -keysize 2048 -validity 10000 -dname 'CN=Dead Frequency' -storepass:env DF_TMP_PASS -keypass:env DF_TMP_PASS
    $made = $LASTEXITCODE
    & $keytool -list -keystore $KeystorePath -alias $alias -storepass:env DF_TMP_PASS | Out-Null
    $checked = $LASTEXITCODE
}
finally { Remove-Item Env:\DF_TMP_PASS -ErrorAction SilentlyContinue }
if ($made -ne 0 -or $checked -ne 0) { Write-Host '生成密钥失败，没有设置环境变量。' -ForegroundColor Red; exit 1 }

if (-not $SkipEnvironment) {
    [Environment]::SetEnvironmentVariable('DF_KEYSTORE', $KeystorePath, 'User')
    [Environment]::SetEnvironmentVariable('DF_KEY_ALIAS', $alias, 'User')
    [Environment]::SetEnvironmentVariable('DF_KEYSTORE_PASS', $plain, 'User')
    [Environment]::SetEnvironmentVariable('DF_KEY_PASS', $plain, 'User')
}
Write-Host "完成。密钥文件：$KeystorePath" -ForegroundColor Green
Write-Host '请把这个文件备份两份，并把密码存进密码管理器。丢了就不能给已安装的玩家推送更新。' -ForegroundColor Yellow