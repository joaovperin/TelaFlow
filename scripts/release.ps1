param([Parameter(Mandatory)][ValidateSet('Plan', 'Publish')][string]$Stage)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/release-tools.ps1"

$repo = 'joaovperin/TelaFlow'
$sha = $env:GITHUB_SHA
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:GITHUB_REPOSITORY -ne $repo -or
    $env:GITHUB_REF -ne 'refs/heads/main' -or $sha -notmatch '^[0-9a-f]{40}$' -or
    !$env:GH_TOKEN -or (git rev-parse HEAD) -ne $sha) {
    throw 'Este script requer o checkout do push na main do TelaFlow no GitHub Actions.'
}

function Invoke-TelaFlowGitHub {
    $result = & gh @args
    if ($LASTEXITCODE) { throw 'A operação no GitHub falhou.' }
    return $result
}

# A lista autenticada inclui rascunhos, que também reservam versões.
$pages = Invoke-TelaFlowGitHub api "repos/$repo/releases?per_page=100" --paginate --slurp
$releases = @(foreach ($page in (ConvertFrom-Json -InputObject ($pages -join "`n") -NoEnumerate)) {
    foreach ($item in $page) {
        if ($item.tag_name -cmatch '^v[0-9]+\.[0-9]+\.[0-9]+$') { $item }
    }
})
$own = @($releases | Where-Object { $_.target_commitish -eq $sha -and !$_.prerelease })
if ($own.Count -gt 1) { throw 'Há várias releases para o mesmo commit.' }
if ($own.Count -eq 1 -and !$own[0].draft) {
    Write-Host "Commit já publicado em $($own[0].tag_name)."
    return
}

if ($Stage -eq 'Plan') {
    $tags = @(git tag --list 'v*')
    if ($LASTEXITCODE) { throw 'Falha ao listar tags.' }
    # Uma reexecução antiga não deve publicar uma regressão como atualização nova.
    $descendants = @(git tag --contains $sha --list 'v*')
    if ($LASTEXITCODE) { throw 'Falha ao conferir histórico de versões.' }
    foreach ($release in $releases) {
        if (!$release.draft -and !$release.prerelease -and $descendants -contains $release.tag_name) {
            throw "O commit já foi incluído em $($release.tag_name). Publicação interrompida."
        }
    }

    $project = 'src/TelaFlow/TelaFlow.csproj'
    $content = Get-Content $project -Raw
    $requested = [string]([xml]$content).Project.PropertyGroup.Version
    $occupied = $tags + @($releases | ForEach-Object { $_.tag_name })
    $version = Get-TelaFlowVersion $requested $occupied
    if ($own.Count -eq 1) {
        $version = $own[0].tag_name.Substring(1)
        if ((Get-TelaFlowVersion $version @($occupied | Where-Object { $_ -ne "v$version" })) -ne $version) {
            throw 'Há uma versão posterior ao rascunho. Revise o histórico antes de publicar.'
        }
    }

    # Apenas o checkout temporário recebe o ajuste. O build e a publicação usam a mesma versão.
    if (!$content.Contains("<Version>$requested</Version>")) { throw 'Version não encontrada no projeto.' }
    $content.Replace("<Version>$requested</Version>", "<Version>$version</Version>") |
        Set-Content -LiteralPath $project -Encoding utf8NoBOM -NoNewline
    "version=$version" | Add-Content -LiteralPath $env:GITHUB_OUTPUT -Encoding utf8NoBOM
    Write-Host "Versão do projeto $requested. Artefato v$version."
    return
}

$version = $env:RELEASE_VERSION
if ((Get-TelaFlowVersion $version @()) -ne $version) { throw 'Versão incompatível.' }
$tag = "v$version"
$file = Get-Item 'artifacts/TelaFlow/TelaFlow.exe'
if ($file.VersionInfo.FileVersion -ne "$version.0" -or $file.Length -le 0) {
    throw "Versão do executável inválida para $tag."
}
$hash = (Get-FileHash $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()

if (!$own.Count) {
    if ($releases.tag_name -contains $tag) { throw "A versão $tag já está reservada." }
    $draft = Invoke-TelaFlowGitHub api "repos/$repo/releases" -X POST -f "tag_name=$tag" -f "target_commitish=$sha" -f "name=TelaFlow $tag" -F draft=true -F generate_release_notes=true | ConvertFrom-Json
} else {
    $draft = $own[0]
}
if (!$draft.draft -or $draft.target_commitish -ne $sha -or $draft.tag_name -cne $tag) {
    throw 'O rascunho diverge do commit ou da versão solicitada.'
}
$endpoint = "repos/$repo/releases/$($draft.id)"
Invoke-TelaFlowGitHub release upload $tag $file.FullName --repo $repo --clobber
$uploaded = Invoke-TelaFlowGitHub api $endpoint | ConvertFrom-Json
Assert-TelaFlowAsset $uploaded $tag $sha $hash $file.Length
if (!$uploaded.draft) { throw 'O rascunho já foi publicado.' }
$keepDraft = $env:RELEASE_DRAFT -eq 'true'
$isPrerelease = $env:RELEASE_PRERELEASE -eq 'true'
if ($keepDraft) {
    Write-Host "Rascunho $tag mantido sem publicação ($($uploaded.html_url)) com SHA-256 $hash."
    return
}
$makeLatest = if ($isPrerelease) { 'false' } else { 'true' }
$prereleaseFlag = if ($isPrerelease) { 'true' } else { 'false' }
$published = Invoke-TelaFlowGitHub api $endpoint -X PATCH -F draft=false -F "prerelease=$prereleaseFlag" -f "make_latest=$makeLatest" | ConvertFrom-Json
Assert-TelaFlowAsset $published $tag $sha $hash $file.Length -Prerelease:$isPrerelease
$ref = Invoke-TelaFlowGitHub api "repos/$repo/git/ref/tags/$tag" | ConvertFrom-Json
if ($published.draft -or $ref.object.sha -ne $sha) { throw 'Verifique a tag publicada.' }
Write-Host "Publicada $($published.html_url) com SHA-256 $hash."
