param([string]$ConfigPath = (Join-Path $PSScriptRoot '../supabase/project.json'))
$ErrorActionPreference = 'Stop'
$config = Get-Content -LiteralPath $ConfigPath -Raw | ConvertFrom-Json
$endpoint = [uri]$config.url
if ($endpoint.Scheme -ne 'https' -or $endpoint.Host -ne "$($config.projectId).supabase.co") {
    throw 'The project URL does not match the Supabase project ID.'
}
if ($config.publishableKey -notlike 'sb_publishable_*') {
    throw 'A public Supabase publishable key is required.'
}
$headers = @{ apikey = $config.publishableKey }
$health = Invoke-WebRequest -UseBasicParsing -Uri "$($config.url)/auth/v1/health" -Headers $headers -TimeoutSec 20
if ([int]$health.StatusCode -ne 200) { throw 'Auth health check failed.' }
$denied = $false
try {
    $null = Invoke-WebRequest -UseBasicParsing -Uri "$($config.url)/rest/v1/maybi_documents?select=document_name&limit=1" -Headers $headers -TimeoutSec 20
}
catch {
    if ($_.Exception.Response -and [int]$_.Exception.Response.StatusCode -in @(401,403)) {
        $denied = $true
    } else { throw }
}
if (-not $denied) { throw 'Unauthenticated document access was not denied.' }
Write-Output "PASS: $($config.projectId): Auth healthy; unauthenticated document access denied."
Write-Output 'This does not test desktop sign-in or synchronization; neither is implemented.'
