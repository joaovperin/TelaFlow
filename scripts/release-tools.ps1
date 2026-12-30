# Funções sem efeitos de rede, compartilhadas entre o workflow e os testes.
function Get-TelaFlowVersion {
    param([string]$Requested, [string[]]$Occupied)

    $pattern = '(?:0|[1-9][0-9]{0,4})'
    $triple = "$pattern\.$pattern\.$pattern"
    if ($Requested -cnotmatch "^$triple$") { throw "Versão inválida no projeto: $Requested" }
    $next = [version]$Requested
    foreach ($tag in $Occupied) {
        if ($tag -cnotmatch "^v$triple$") { continue }
        $used = [version]$tag.Substring(1)
        if ($used -ge $next) {
            $next = [version]::new($used.Major, $used.Minor, ($used.Build + 1))
        }
    }
    if ([Math]::Max($next.Major, [Math]::Max($next.Minor, $next.Build)) -gt 65534) {
        throw 'A versão excede o limite do assembly. Aumente o componente superior.'
    }
    return $next.ToString()
}

function Assert-TelaFlowAsset {
    param($Release, [string]$Tag, [string]$Sha, [string]$Hash, [long]$Size, [switch]$Prerelease)
    $assets = @($Release.assets | Where-Object name -CEQ 'TelaFlow.exe')
    if ($Release.tag_name -cne $Tag -or $Release.target_commitish -ne $Sha -or ([bool]$Release.prerelease -ne [bool]$Prerelease) -or
        $assets.Count -ne 1 -or $assets[0].state -ne 'uploaded' -or $assets[0].size -ne $Size -or
        $assets[0].digest -ne "sha256:$Hash") {
        throw "O arquivo ou o destino da release $Tag não corresponde ao build."
    }
}
