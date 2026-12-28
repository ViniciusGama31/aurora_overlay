# Colaborar com o Aurora

Você pode contribuir testando a interface, corrigindo uma rotina de aldeão, revisando o manual ou enviando código. Comece pelas [issues](https://github.com/ViniciusGama31/aurora_overlay/issues) e pelo [código de conduta](CODE_OF_CONDUCT.md).

## Um relato que ajuda a reproduzir

Escolha [Relatar falha ou Sugerir melhoria](https://github.com/ViniciusGama31/aurora_overlay/issues/new/choose). Inclua a versão do Aurora e a identificação curta do ReFarmed exibida pelo launcher. Para problemas de foco, indique Windows, renderizador, escala, monitores e sequência exata de teclas. Para uma rotina, inclua a área, estação, dia da semana, hora, clima, evento e se o painel indicava **Jogo** ou **Rotina**.

Não envie executáveis do jogo, imagens de disco, cartões, históricos pessoais ou memória de processos. Remova o caminho da instalação de qualquer captura. Relatos de segurança seguem [SECURITY.md](SECURITY.md).

## Preparar o ambiente

Use Windows x64, [Git](https://git-scm.com/downloads), [PowerShell 7](https://github.com/PowerShell/PowerShell/releases) e o [SDK .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0). Visual Studio com suporte a .NET 10 e à carga de desenvolvimento para desktop é opcional.

Faça um fork e clone sua cópia. Troque `SEU-USUARIO` pelo seu nome no GitHub.

```powershell
git clone https://github.com/SEU-USUARIO/aurora_overlay.git
Set-Location aurora_overlay
git switch -c correcao/horario-aldeao
dotnet build Aurora.slnx -c Release
dotnet run --project extras/refarmed-tools/Checks/Checks.csproj -c Release --no-build
```

A solução gerenciada e a suíte de testes funcionam sem o port. A pasta `extras/refarmed-tools` faz parte da estrutura deste repositório. Execute os comandos na raiz para manter os caminhos esperados pelo exportador da Jornada.

Para abrir o launcher no desenvolvimento, use `dotnet run --project extras/refarmed-tools/Cheats/Cheats.csproj`. Para testar o conjunto com a arte, a camada Vulkan e os dois executáveis prontos para distribuição, use o processo de empacotamento abaixo.

## Compilar o pacote completo

1. Instale [MSYS2](https://www.msys2.org/) e abra o terminal **CLANG64**. Atualize o ambiente conforme as instruções do MSYS2.
2. Instale o compilador e os cabeçalhos nesse terminal.

```sh
pacman -S --needed mingw-w64-clang-x86_64-clang mingw-w64-clang-x86_64-vulkan-headers
```

3. Na raiz do clone, execute em PowerShell 7. Ajuste a primeira linha se o MSYS2 estiver em outra pasta.

```powershell
$clang = 'C:\msys64\clang64'
$env:PATH = "$clang\bin;$env:PATH"
./extras/refarmed-tools/publish.ps1 -MineLayerCompiler "$clang\bin\clang.exe" -VulkanHeaders "$clang\include"
```

A publicação prepara uma pasta exclusiva em `build/refarmed-tools`. Compila a camada C17 e os dois aplicativos, roda os testes, exporta os dados de auditoria, recolhe as licenças e valida o arquivo ZIP. O resultado e o SHA-256 ficam em `dist`. Mova um pacote anterior para outro local antes de gerar novamente a mesma versão. A camada nativa é compilada pelo script, separadamente da solução .NET.

Para conferir um download, rode na pasta dos arquivos.

```powershell
$zip = 'Aurora-2.2.0-win-x64.zip'
$esperado = (Get-Content "$zip.sha256" -Raw).Split(' ')[0]
if ((Get-FileHash $zip -Algorithm SHA256).Hash -ne $esperado) { throw 'Arquivo divergente.' }
```

## Alterar o projeto

- Localize os arquivos e seus testes no [guia do código](docs/guia-do-codigo.md). Consulte o [mapa de arquitetura](docs/arquitetura.md) e os [contratos de dados](docs/contratos.md) antes de alterar uma integração.
- Escreva os resumos XML em português e documente as unidades, condições de validade e efeitos colaterais relevantes. Para conferir o XML durante a compilação, execute `dotnet build Aurora.slnx -c Release -p:GenerateDocumentationFile=true`. Use a [matriz de testes](docs/testes.md) para escolher os cenários de regressão.
- Mantenha as regras de domínio independentes da apresentação sempre que possível. Documente decisões e condições de validade no código. Prefira explicar o motivo de um limite à tradução literal de cada instrução.
- Ao incluir uma ficha, confira categoria, pesquisa, favoritos, atalhos, edição, conflitos e disponibilidade no editor de saves. Atualize o [catálogo](docs/catalogo.md).
- Correções do guia devem identificar fonte, região e método de verificação. Use textos próprios. Indique o que foi observado em jogo e o que ainda é previsão.
- Ao atualizar o manual, preserve a correspondência entre o PDF, as páginas renderizadas e os links de capítulo. Confira a licença e a privacidade das imagens.
- Um novo perfil de build precisa passar pela revisão da identidade do executável e das capacidades individuais. Não habilite uma operação só por semelhança com outra versão.

## Enviar a contribuição

Revise `git diff` e `git status --short`. Faça commits pequenos e descreva no pull request o problema, o comportamento esperado e os testes que executou. Informe os cenários que faltaram. Para interfaces, inclua capturas com dados fictícios.

O fluxo de integração contínua executa no Windows. Pull requests não publicam releases. Ao contribuir, você concorda com a distribuição da sua contribuição original sob a [MIT](LICENSE). Preserve as demais [atribuições](THIRD_PARTY_NOTICES.md).
