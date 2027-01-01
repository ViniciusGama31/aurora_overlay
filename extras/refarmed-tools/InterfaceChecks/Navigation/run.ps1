#requires -Version 7.0
# A janela WPF real é exercitada fora da tela, sem ativar o launcher nem abrir o ReFarmed.
# Cada execução parte de um diretório novo para testar o primeiro uso e a releitura das teclas.
$ErrorActionPreference = 'Stop'
if (-not $IsWindows) { throw 'Este ensaio utiliza WPF e requer Windows.' }
$tools = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$repo = (Resolve-Path -LiteralPath (Join-Path $tools '../..')).Path
$trial = Join-Path $repo 'scratch/refarmed-tools/ui/navigation' ([guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $trial | Out-Null
Write-Host "Ensaio isolado em $trial"
Copy-Item -LiteralPath (Join-Path $tools 'Directory.Build.props') -Destination $trial

# A cópia usa a mesma aplicação. Apenas a pasta de preferências e o ponto de entrada
# são trocados para não consultar o perfil pessoal nem inicializar o controlador da partida.
foreach ($module in 'Core', 'Desktop', 'Cheats', 'compatibility') {
    $root = Join-Path $tools $module
    Get-ChildItem -LiteralPath $root -Recurse -File | Where-Object {
        $_.FullName -notmatch '\\(bin|obj)\\' -and $_.Extension -in '.cs','.csproj','.xaml','.json','.ttf','.otf','.manifest'
    } | ForEach-Object {
        $name = [IO.Path]::GetRelativePath($root, $_.FullName)
        $path = Join-Path $trial $module $name
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $path) | Out-Null
        if ($_.Extension -eq '.cs') {
            $source = Get-Content -LiteralPath $_.FullName -Raw
            $source = $source.Replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)',
                'System.IO.Path.Combine(AppContext.BaseDirectory, "sandbox")')
            if ($source -match 'SpecialFolder\.LocalApplicationData') {
                throw "Arquivo com acesso não redirecionado a preferências pessoais: $name"
            }
            Set-Content -LiteralPath $path -Value $source -Encoding utf8NoBOM
        } else {
            Copy-Item -LiteralPath $_.FullName -Destination $path
        }
    }
}

$project = Join-Path $trial 'Cheats/Cheats.csproj'
[xml]$xml = Get-Content -LiteralPath $project -Raw
$output = $xml.SelectSingleNode('/Project/PropertyGroup/OutputType')
$output.InnerText = 'Exe'
$startup = $xml.CreateElement('StartupObject')
$startup.InnerText = 'Refarmed.Tools.Cheats.Companion'
$output.ParentNode.AppendChild($startup) | Out-Null
$xml.Save($project)
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Navigation.cs.txt') -Destination (Join-Path $trial 'Cheats/Navigation.cs')

dotnet build $project --configuration Release --nologo --verbosity quiet
if ($LASTEXITCODE -ne 0) { throw 'A compilação do ensaio de navegação falhou.' }
$folder = Join-Path $trial 'Cheats/bin/Release/net10.0-windows'
$library = Join-Path $folder 'RefarmedCheats.dll'
$assets = Join-Path $repo 'overlay/HMBTN_ReFarmed_WPF_Assets'
Get-ChildItem -LiteralPath $assets -Recurse -File -Filter '*.png' | ForEach-Object {
    $destination = Join-Path $folder 'OverlayAssets' ([IO.Path]::GetRelativePath($assets, $_.FullName))
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $destination) | Out-Null
    Copy-Item -LiteralPath $_.FullName -Destination $destination
}
dotnet $library | Tee-Object -FilePath (Join-Path $trial 'navigation.log')
if ($LASTEXITCODE -ne 0) { throw 'Uma verificação de navegação falhou.' }
