# PowerShell 7 on Windows. Run -Initialize only for the original publisher.
[CmdletBinding(DefaultParameterSetName='Sign')]
param(
    [Parameter(Mandatory,ParameterSetName='Init')][switch]$Initialize,
    [Parameter(Mandatory,ParameterSetName='Sign')][string]$Zip,
    [Parameter(Mandatory,ParameterSetName='Sign')][string]$English,
    [Parameter(Mandatory,ParameterSetName='Sign')][string]$Turkish
)
$ErrorActionPreference='Stop'
$name='HoverPrice-release-dogandgn-v1'
if ($Initialize -and ![Security.Cryptography.CngKey]::Exists($name)) {
    $options=[Security.Cryptography.CngKeyCreationParameters]::new()
    $options.ExportPolicy=[Security.Cryptography.CngExportPolicies]::AllowExport
    $options.KeyUsage=[Security.Cryptography.CngKeyUsages]::Signing
    [Security.Cryptography.CngKey]::Create([Security.Cryptography.CngAlgorithm]::ECDsaP256,$name,$options).Dispose()
}
$key=[Security.Cryptography.CngKey]::Open($name)
$signer=[Security.Cryptography.ECDsaCng]::new($key)
try {
    $public=[Convert]::ToBase64String($signer.ExportSubjectPublicKeyInfo())
    if ($Initialize) { $public; return }
    if (!(Get-Content -LiteralPath "$PSScriptRoot/../Updates.cs" -Raw).Contains($public)) { throw 'Wrong publisher key' }
    $file=Get-Item -LiteralPath $Zip
    if ($file.Name -cnotmatch '^HoverPrice-(\d+\.\d+(?:\.\d+)?(?:-beta\.\d+)?)-win-x64\.zip$') {throw 'Invalid package name'}
    $tag='v'+$Matches[1]
    $archive=[IO.Compression.ZipFile]::OpenRead($file.FullName)
    try {
        $exe=$archive.GetEntry('HoverPrice.exe')
        if (!$exe -or $exe.Length -le 0) {throw 'Missing executable'}
        $stream=$exe.Open()
        try { $digest=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) } finally {$stream.Dispose()}
    } finally { $archive.Dispose() }
    $data=[ordered]@{Tag=$tag;Size=$file.Length;ZipHash=(Get-FileHash -LiteralPath $file.FullName).Hash;ExeHash=$digest;English=$English;Turkish=$Turkish}
    $bytes=[Text.Encoding]::UTF8.GetBytes(($data|ConvertTo-Json -Compress))
    $sig=$signer.SignData($bytes,[Security.Cryptography.HashAlgorithmName]::SHA256)
    $envelope=@{Payload=[Convert]::ToBase64String($bytes);Signature=[Convert]::ToBase64String($sig)}
    $out=Join-Path $file.DirectoryName 'HoverPrice-update.json'
    [IO.File]::WriteAllText($out,($envelope|ConvertTo-Json -Compress))
    Write-Output "$tag  $out"
} finally { $signer.Dispose();$key.Dispose() }
