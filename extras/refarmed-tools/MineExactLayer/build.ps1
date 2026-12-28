<#
.SYNOPSIS
Compila a camada Vulkan do Aurora para Windows x64.
.PARAMETER OutputDirectory
Pasta que receberá a DLL e o manifesto com referência relativa ao módulo.
.PARAMETER Compiler
Caminho para o Clang com suporte a MinGW. Se omitido, procura no PATH.
.PARAMETER VulkanHeaders
Pasta que contém vulkan/vk_layer.h. Na ausência da opção, usa VULKAN_SDK ou a árvore do compilador.
.EXAMPLE
./extras/refarmed-tools/MineExactLayer/build.ps1 -OutputDirectory ./build/refarmed-tools/camada
#>
# Compila somente a camada Vulkan x64 e coloca o manifesto junto da DLL. O executável do jogo é independente.
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $OutputDirectory,
    [string] $Compiler,
    [string] $VulkanHeaders
)

$ErrorActionPreference = 'Stop'

# Aceita uma cadeia de compilação explícita para reproduzir a build mesmo quando há vários Clang disponíveis.
if (-not $Compiler) {
    $command = Get-Command x86_64-w64-mingw32-clang, clang -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($command) {
        $Compiler = $command.Source
    }
}
if (-not $Compiler) {
    throw 'Informe -Compiler com o caminho do Clang x64 com MinGW, por exemplo C:\msys64\clang64\bin\clang.exe.'
}
# Prefira o SDK configurado pelo desenvolvedor. No MSYS2, include é irmão de bin.
if (-not $VulkanHeaders) {
    $VulkanHeaders = if ($env:VULKAN_SDK) {
        Join-Path $env:VULKAN_SDK 'Include'
    } else {
        Join-Path (Split-Path (Split-Path $Compiler -Parent) -Parent) 'include'
    }
}
$VulkanHeaders = (Resolve-Path -LiteralPath $VulkanHeaders).Path
if (-not (Test-Path -LiteralPath (Join-Path $VulkanHeaders 'vulkan/vk_layer.h'))) {
    throw 'O diretório dos cabeçalhos Vulkan precisa conter vulkan/vk_layer.h.'
}

$output = New-Item -ItemType Directory -Force -Path $OutputDirectory
$dll = Join-Path $output.FullName 'RefarmedMineExact.dll'
$source = @(
    (Join-Path $PSScriptRoot 'layer.c'),
    (Join-Path $PSScriptRoot 'mine_exact.c'),
    (Join-Path $PSScriptRoot 'layer.def')
)
# A DLL declara o próprio ponto de entrada. O arquivo .def expõe a negociação esperada pelo carregador Vulkan.
# O ponto de entrada mínimo em layer.c substitui a inicialização padrão. Se a camada passar
# a depender de inicializadores do runtime C, revise também a opção -nostartfiles.
$compileFlags = @(
    '--target=x86_64-w64-windows-gnu', '-std=c17', '-O2', '-Wall', '-Wextra', '-Werror',
    '-shared', '-nostartfiles', '-Wl,--entry,DllMainCRTStartup', '-s'
)
& $Compiler @compileFlags '-I' $VulkanHeaders @source '-o' $dll
if ($LASTEXITCODE -ne 0) {
    throw "A compilação da camada Vulkan terminou com código $LASTEXITCODE."
}
# O manifesto contém o caminho relativo da DLL e deve ser distribuído na mesma pasta.
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'VK_LAYER_REFarmed_MineExact.json') -Destination $output.FullName -Force
