<#
.SYNOPSIS
Gera e valida a distribuição portátil do Aurora para Windows x64.
.DESCRIPTION
Usa uma pasta exclusiva por execução. Nenhum executável do jogo ou arquivo de
partida entra na preparação. Os artefatos anteriores permanecem em dist.
.PARAMETER MineLayerCompiler
Caminho do compilador Clang encaminhado ao script de MineExactLayer.
.PARAMETER VulkanHeaders
Raiz dos cabeçalhos do Vulkan, com o subdiretório vulkan.
.EXAMPLE
./extras/refarmed-tools/publish.ps1 -MineLayerCompiler C:\msys64\clang64\bin\clang.exe
.OUTPUTS
O último caminho impresso aponta para o ZIP validado. A soma SHA-256 fica em um arquivo adjacente.
#>
[CmdletBinding()]
param(
    [string]$MineLayerCompiler,
    [string]$VulkanHeaders
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$dist = Join-Path $repository 'dist'
# Compartilhe a versão com os projetos gerenciados para que o nome do pacote identifique
# a mesma entrega exibida nos metadados dos aplicativos.
$version = ([xml](Get-Content -Raw -LiteralPath "$PSScriptRoot/Directory.Build.props")).Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+(-[a-z0-9.]+)?$') { throw 'Versão de distribuição inválida.' }
$archive = Join-Path $dist "Aurora-$version-win-x64.zip"
if ((Test-Path -LiteralPath $archive) -or (Test-Path -LiteralPath "$archive.sha256")) {
    throw "O pacote $archive já existe. Preserve a versão anterior antes de gerar outra."
}
$stage = Join-Path $repository ('build/refarmed-tools/' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dist -Force | Out-Null
New-Item -ItemType Directory -Path $stage -Force | Out-Null

# Gera a camada local de comandos. As dependências de compilação ficam fora do ZIP.
$layerOptions = @{ OutputDirectory = (Join-Path $stage 'MineExactLayer') }
if ($MineLayerCompiler) { $layerOptions.Compiler = $MineLayerCompiler }
if ($VulkanHeaders) { $layerOptions.VulkanHeaders = $VulkanHeaders }
& (Join-Path $PSScriptRoot 'MineExactLayer/build.ps1') @layerOptions

# Os dois programas compartilham o runtime e as bibliotecas na mesma pasta.
# Isole os intermediários para não reaproveitar DLLs da compilação de testes com
# referências locais a símbolos de depuração. O ZIP contém somente a pasta de entrega.
$artifacts = $stage + '-artifacts'
foreach ($project in @('Cheats', 'SaveEditor')) {
    $projectFile = Join-Path $PSScriptRoot "$project/$project.csproj"
    $options = @('-p:PublishSingleFile=false', '-p:DebugType=None', '-p:DebugSymbols=false')
    dotnet publish $projectFile --configuration Release --runtime win-x64 --self-contained true -m:1 @options --artifacts-path $artifacts --output $stage
    if ($LASTEXITCODE -ne 0) { throw "Falha ao publicar $project." }
}

# A própria verificação do pacote deve impedir o envio de caminhos da máquina do autor.
foreach ($assembly in 'Core.dll','Desktop.dll','RefarmedCheats.dll','RefarmedSaveEditor.dll') {
    $bytes = [IO.File]::ReadAllBytes((Join-Path $stage $assembly))
    foreach ($encoding in [Text.Encoding]::UTF8, [Text.Encoding]::Unicode) {
        if ($encoding.GetString($bytes).Contains($repository, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Caminho do repositório encontrado em $assembly."
        }
    }
}

# A suíte usa dados sintéticos. O catálogo completo contém spoilers e serve para auditoria.
# O exportador resolve os arquivos de referência a partir da raiz do repositório. O finally
# restaura a pasta do chamador mesmo quando uma verificação falha.
Push-Location $repository
try {
    $checks = Join-Path $PSScriptRoot 'Checks/Checks.csproj'
    dotnet run --project $checks -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Falha nos testes do complemento.' }
    dotnet run --project $checks -c Release --no-build -- --export-journeys (Join-Path $stage 'jornada.json')
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao exportar o catálogo.' }
}
finally { Pop-Location }

# A lista explícita evita levar a pasta de desenvolvimento ou informações do jogador.
foreach ($document in 'README.md','JORNADA.md','revisao-guia.md','revisao-aldeoes.md','revisao-detonados.md','PERSONALIZACAO.md') {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot $document) -Destination $stage
}
Copy-Item -LiteralPath (Join-Path $repository 'docs/manual/Guia-Aurora-2.4.pdf') -Destination $stage
Copy-Item -LiteralPath (Join-Path $repository 'docs/manual/interface.md') -Destination (Join-Path $stage 'Interface.md')
foreach ($document in 'LICENSE','THIRD_PARTY_NOTICES.md','CHANGELOG.md','licenses') {
    Copy-Item -LiteralPath (Join-Path $repository $document) -Destination $stage -Recurse
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'compatibility') -Destination $stage -Recurse
Copy-Item -LiteralPath (Join-Path $repository 'overlay/HMBTN_ReFarmed_WPF_Assets') -Destination (Join-Path $stage 'OverlayAssets') -Recurse

# Obtenha as licenças dos runtimes publicados, inclusive se o SDK receber outra atualização.
$packages = $env:NUGET_PACKAGES
if (-not $packages) {
    $assets = Get-Content -Raw -LiteralPath "$PSScriptRoot/Cheats/obj/project.assets.json" | ConvertFrom-Json
    $packages = $assets.project.restore.packagesPath
}
$frameworks = (Get-Content -Raw -LiteralPath "$stage/RefarmedCheats.runtimeconfig.json" | ConvertFrom-Json).runtimeOptions.includedFrameworks
foreach ($framework in $frameworks) {
    $name = $framework.name.ToLowerInvariant()
    $pack = Join-Path $packages "$name.runtime.win-x64/$($framework.version)"
    $notices = @(Get-ChildItem -LiteralPath $pack -File | Where-Object { $_.Name -match '^(LICENSE|THIRD-PARTY-NOTICES)(\.txt)?$' })
    if (-not $notices) { throw "Faltou licença de $name." }
    foreach ($notice in $notices) {
        Copy-Item -LiteralPath $notice.FullName -Destination "$stage/licenses/$name-$($notice.Name)"
    }
}

# Inspecione o conteúdo real do ZIP antes de disponibilizá-lo em dist.
$temporary = Join-Path (Split-Path $stage -Parent) ((Split-Path $stage -Leaf) + '.zip')
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $temporary)
$zip = [IO.Compression.ZipFile]::OpenRead($temporary)
try {
    $entries = @($zip.Entries | ForEach-Object { $_.FullName.Replace('\','/') })
    foreach ($required in 'RefarmedCheats.exe','RefarmedSaveEditor.exe','MineExactLayer/RefarmedMineExact.dll',
        'MineExactLayer/VK_LAYER_REFarmed_MineExact.json','compatibility/ac93bee1.json','jornada.json',
        'Guia-Aurora-2.4.pdf','Interface.md','PERSONALIZACAO.md','JORNADA.md','revisao-detonados.md',
        'LICENSE','THIRD_PARTY_NOTICES.md','Fonts/OFL-Nunito.txt','Fonts/OFL-Baloo2.txt',
        'Fonts/AuroraCampo.ttf','Fonts/AuroraTexto.ttf','OverlayAssets/icons/navigation/farm_128.png') {
        if ($entries -notcontains $required) { throw "Falta $required no pacote." }
    }
    if ($entries -match '(^|/)(HarvestMoonBTN.*\.exe|hmbtn\.ini|ui-settings\.json|visual-profiles\.json|interface-v[0-9]+\.json.*|live-shortcuts\.json|display\.json|saves/)|\.(mcd|mcr|sav|state|iso|bin|pdb|sqlite3|log)$') {
        throw 'O pacote contém um arquivo alheio à distribuição.'
    }
}
finally { $zip.Dispose() }
# O ZIP já está fechado. Calcule a soma a partir do arquivo definitivo em dist.
Move-Item -LiteralPath $temporary -Destination $archive
$digest = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$archive.sha256", "$digest  $([IO.Path]::GetFileName($archive))" + [Environment]::NewLine, [Text.Encoding]::ASCII)
Write-Output $archive
