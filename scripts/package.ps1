# Run from a clean checkout on Windows with the .NET 10 SDK and PowerShell 7.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $output = Join-Path $root 'artifacts'
    $stage = Join-Path $output ("publish-" + [Guid]::NewGuid().ToString('N'))
    $archive = Join-Path $output 'TernCue-win-x64.zip'
    dotnet publish src/TernCue/TernCue.csproj -c Release -r win-x64 --self-contained true -o $stage
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
    Copy-Item -LiteralPath 'LICENSE','README.md','README.zh-CN.md' -Destination $stage

    # Include licenses from the exact runtime packs selected by the SDK.
    $assets = Get-Content -Raw 'src/TernCue/obj/project.assets.json' | ConvertFrom-Json -AsHashtable
    $packs = $assets.project.frameworks.Values.downloadDependencies
    foreach ($pack in $packs) {
        $id = $pack.name.ToLowerInvariant()
        if ($id -notin 'microsoft.netcore.app.runtime.win-x64','microsoft.windowsdesktop.app.runtime.win-x64') { continue }
        $version = $pack.version.TrimStart('[').Split(',')[0].Trim()
        $folder = Join-Path $assets.project.restore.packagesPath "$id/$version"
        foreach ($notice in Get-ChildItem -LiteralPath $folder -File) {
            if ($notice.Name -match '^(LICENSE(\.TXT)?|THIRD-PARTY-NOTICES\.TXT)$') {
                Copy-Item -LiteralPath $notice.FullName -Destination (Join-Path $stage "$id-$($notice.Name)")
            }
        }
    }
    if (!(Test-Path "$stage/microsoft.netcore.app.runtime.win-x64-LICENSE.TXT") -or
        !(Test-Path "$stage/microsoft.windowsdesktop.app.runtime.win-x64-LICENSE")) {
        throw 'Missing runtime license'
    }
    $temp = "$stage.zip"
    [IO.Compression.ZipFile]::CreateFromDirectory($stage, $temp)
    Move-Item -LiteralPath $temp -Destination $archive -Force
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $archive).Hash.ToLowerInvariant()
    "$hash  TernCue-win-x64.zip" | Set-Content -Encoding ascii -LiteralPath "$archive.sha256"
    Write-Output "$hash  $archive"
}
finally { Pop-Location }
