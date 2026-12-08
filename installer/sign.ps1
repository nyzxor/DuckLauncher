# Signs a file (Authenticode, SHA-256) as "Slyvok & Yoshi DuckLauncher".
# The certificate is self-signed and lives in this user's store (Cert:\CurrentUser\My); it is made on first use.
# Windows shows the name in Properties > Digital Signatures, but only trusts it where the .cer was installed:
# for a signature every PC trusts (and no SmartScreen warning), a certificate bought from a CA is needed.
#   sign.ps1 <file>            sign      sign.ps1 -ExportCer <path.cer>   write the public certificate
param([string]$File = '', [string]$ExportCer = '')
$ErrorActionPreference = 'Stop'
$subject = 'CN=Slyvok & Yoshi DuckLauncher'
$cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object { $_.Subject -eq $subject -and $_.NotAfter -gt (Get-Date).AddDays(30) -and $_.HasPrivateKey } |
    Sort-Object NotAfter -Descending | Select-Object -First 1
if (-not $cert) {
    $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject $subject -FriendlyName 'Slyvok & Yoshi DuckLauncher (assinatura de codigo)' `
        -CertStoreLocation Cert:\CurrentUser\My -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 -KeyExportPolicy NonExportable -NotAfter (Get-Date).AddYears(5)
}
if ($ExportCer) { [void](Export-Certificate -Cert $cert -FilePath $ExportCer -Type CERT); "certificado: $ExportCer  ($($cert.Thumbprint))" }
if ($File) {
    # a timestamp keeps the signature valid after the certificate expires; without network, sign without it
    $r = $null
    foreach ($ts in 'http://timestamp.digicert.com', 'http://timestamp.sectigo.com') {
        try { $r = Set-AuthenticodeSignature -LiteralPath $File -Certificate $cert -HashAlgorithm SHA256 -TimestampServer $ts; if ($r.SignerCertificate -and $r.TimeStamperCertificate) { break } } catch { $r = $null }
    }
    if (-not $r -or -not $r.SignerCertificate) { $r = Set-AuthenticodeSignature -LiteralPath $File -Certificate $cert -HashAlgorithm SHA256 }
    if (-not $r.SignerCertificate) { throw "nao assinou: $File ($($r.StatusMessage))" }
}
