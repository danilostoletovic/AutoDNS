param([Parameter(Mandatory)][string[]] $Files,[Parameter(Mandatory)][string] $Output)
$ErrorActionPreference='Stop'
$lines=foreach($file in $Files){
    $item=Get-Item -LiteralPath $file
    if(!$item.Length){throw "Empty asset $file"}
    (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash+'  '+$item.Name
}
$lines | Set-Content -Encoding ascii -LiteralPath $Output
$check=Get-Content -LiteralPath $Output
foreach($file in $Files){
    $item=Get-Item -LiteralPath $file
    if($check -notcontains ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash+'  '+$item.Name)){
        throw "Hash verification failed for $file"
    }
}
Write-Host "Verified $Output"
