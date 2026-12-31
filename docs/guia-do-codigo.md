# Guia de leitura do código do Aurora

[Projeto](../README.md) · [Arquitetura](arquitetura.md) · [Contratos de dados](contratos.md) · [Testes](testes.md) · [Como contribuir](../CONTRIBUTING.md)

Se você quer entender como uma função aparece na tela, comece pela tarefa mais próxima na tabela. Os arquivos estão agrupados por responsabilidade. Cada nome leva à implementação e a última coluna indica onde exercitar a regra.

## Primeira leitura

1. Abra [Aurora.slnx](../Aurora.slnx) e execute a [suíte sem o jogo](testes.md). A solução tem dois aplicativos, duas bibliotecas e um verificador de console.
2. Siga a ação **Regar plantações externas** no [exemplo de ponta a ponta](contratos.md#exemplo-de-rega). A mesma regra aparece na contagem do HUD, no painel com pausa e na execução ao vivo.
3. Em uma classe `partial`, use **Ir para definição** e **Localizar todas as referências**. O construtor de `Companion` está no launcher. As outras partes da classe usam a mesma sessão, janela e fila de eventos.
4. Ao alterar uma regra, escreva um caso em `Checks` que reproduza a divergência. Confira o resultado no domínio antes de mexer no desenho do painel.

## Aplicativos e bibliotecas

| Projeto | Responsabilidade e dependências |
|---|---|
| [Core](../extras/refarmed-tools/Core/Core.csproj) | Tipos, catálogos, decodificadores, planejamento e persistência. Referencia o .NET sem depender dos controles WPF. |
| [Desktop](../extras/refarmed-tools/Desktop/Desktop.csproj) | Controles WPF e seleção da instalação. Consome Core. |
| [Cheats](../extras/refarmed-tools/Cheats/Cheats.csproj) | Gera `RefarmedCheats.exe`. Consome Desktop, incorpora os perfis de compatibilidade e distribui as fontes do painel. |
| [SaveEditor](../extras/refarmed-tools/SaveEditor/SaveEditor.csproj) | Gera `RefarmedSaveEditor.exe`. Usa Desktop para editar uma cópia do diário selecionado. |
| [Checks](../extras/refarmed-tools/Checks/Checks.csproj) | Referencia Core e compila uma seleção de arquivos de Cheats diretamente no verificador. Isso permite testar lógica da interface sem abrir janelas. |
| [MineExactLayer](../extras/refarmed-tools/MineExactLayer/build.ps1) | DLL nativa compilada separadamente com Clang. O carregador Vulkan a encontra pelo [manifesto da camada](../extras/refarmed-tools/MineExactLayer/VK_LAYER_REFarmed_MineExact.json). |

## Navegação por tarefa

Os links abaixo são relativos a [extras/refarmed-tools](../extras/refarmed-tools). Nos testes, `Run` costuma ser a entrada do cenário. [Checks/Program.cs](../extras/refarmed-tools/Checks/Program.cs) chama as suítes e cria o cartão sintético. Algumas verificações entram por outra suíte, como `OverlayChecks` por `PanelChecks` e `JourneyPortChecks` por `JourneyReadingChecks`.

### Abrir, conectar e posicionar

| Tarefa | Código | O que conferir | Testes relacionados |
|---|---|---|---|
| Inicialização e instalação | [Program](../extras/refarmed-tools/Cheats/Program.cs) · [DesktopUi](../extras/refarmed-tools/Desktop/DesktopUi.cs) | A escolha da pasta identifica o arquivo. A inspeção do perfil decide que recursos oferecer. | [Compatibility](../extras/refarmed-tools/Checks/CompatibilityChecks.cs) |
| Reconhecimento da build | [ProfileStore](../extras/refarmed-tools/Cheats/ProfileStore.cs) · [PortProfile](../extras/refarmed-tools/Cheats/PortProfile.cs) · [PortOptions](../extras/refarmed-tools/Core/PortOptions.cs) | Separe identidade do executável, capacidades revisadas e opções capturadas ao conectar. | [Compatibility](../extras/refarmed-tools/Checks/CompatibilityChecks.cs) · [JourneyPort](../extras/refarmed-tools/Checks/JourneyPortChecks.cs) |
| Encaixe e foco | [CompanionIntegrated](../extras/refarmed-tools/Cheats/CompanionIntegrated.cs) · [Native](../extras/refarmed-tools/Cheats/Native.cs) · [IntegratedWindow](../extras/refarmed-tools/Cheats/IntegratedWindow.cs) | Siga a captura da geometria, a ativação sem troca de foco e a restauração. Confira o resultado com teclado e controle físico. | [Display](../extras/refarmed-tools/Checks/DisplayChecks.cs) |
| Escala e telas | [AuroraDisplays](../extras/refarmed-tools/Cheats/AuroraDisplays.cs) · [CompanionDisplays](../extras/refarmed-tools/Cheats/CompanionDisplays.cs) · [CompanionDisplaysPicker](../extras/refarmed-tools/Cheats/CompanionDisplaysPicker.cs) | Diferencie o monitor escolhido, sua área útil e as coordenadas na tela virtual. | [Display](../extras/refarmed-tools/Checks/DisplayChecks.cs) |
| Dashboard | [CompanionDashboard](../extras/refarmed-tools/Cheats/CompanionDashboard.cs) · [DashboardContext](../extras/refarmed-tools/Cheats/DashboardContext.cs) · [IntegratedWindow.Dashboard](../extras/refarmed-tools/Cheats/IntegratedWindow.Dashboard.cs) | A cena pode sugerir uma aba. Preserve a navegação manual e a edição em curso. | [DashboardContext](../extras/refarmed-tools/Checks/DashboardContextChecks.cs) |
| Abas e favoritos | [CompanionCatalog](../extras/refarmed-tools/Cheats/CompanionCatalog.cs) · [CompanionIntegratedViews](../extras/refarmed-tools/Cheats/CompanionIntegratedViews.cs) · [PanelCatalog](../extras/refarmed-tools/Cheats/PanelCatalog.cs) | Siga a ficha pelo identificador. As posições na lista mudam com filtros e favoritos. | [Panel](../extras/refarmed-tools/Checks/PanelChecks.cs) |
| Painel clássico e atalhos | [CheatPanel](../extras/refarmed-tools/Cheats/CheatPanel.cs) · [PanelStyles.xaml](../extras/refarmed-tools/Cheats/PanelStyles.xaml) · [ShortcutSettingsWindow](../extras/refarmed-tools/Cheats/ShortcutSettingsWindow.cs) | Confira o proprietário da pausa, o foco do controle e a prioridade de Esc em seletores abertos. | [Panel](../extras/refarmed-tools/Checks/PanelChecks.cs) |

### Consultar ou modificar uma partida

| Tarefa | Código | O que conferir | Testes relacionados |
|---|---|---|---|
| Sessão e efeitos | [GameSession](../extras/refarmed-tools/Cheats/GameSession.cs) · [EffectSettings](../extras/refarmed-tools/Cheats/EffectSettings.cs) | Leia primeiro as restrições de sessão. Compare as condições de edição com pausa e a execução de efeitos por quadro. | [LiveCheat](../extras/refarmed-tools/Checks/LiveCheatChecks.cs) |
| Valores e inventário | [Catalog](../extras/refarmed-tools/Core/Catalog.cs) · [GameFields](../extras/refarmed-tools/Core/GameFields.cs) · [LiveCheats](../extras/refarmed-tools/Core/LiveCheats.cs) | O campo descreve largura e máscara. A preparação valida dependências como capacidade, espécie e conteúdo do espaço. | [LiveCheat](../extras/refarmed-tools/Checks/LiveCheatChecks.cs) · [Panel](../extras/refarmed-tools/Checks/PanelChecks.cs) |
| Ações de cenário | [SceneCheats](../extras/refarmed-tools/Core/SceneCheats.cs) | Minérios de inverno e festivais dependem de contexto específico. A disponibilidade muda com a cena. | [LiveCheat](../extras/refarmed-tools/Checks/LiveCheatChecks.cs) |
| Execução ao vivo | [LiveBatch](../extras/refarmed-tools/Cheats/LiveBatch.cs) · [MineExactConnection](../extras/refarmed-tools/Cheats/MineExactConnection.cs) · [mine_exact.c](../extras/refarmed-tools/MineExactLayer/mine_exact.c) | Compare a serialização com a leitura do lote no código nativo. O painel só confirma a revisão enviada. | [LiveCheat](../extras/refarmed-tools/Checks/LiveCheatChecks.cs) · [Compatibility](../extras/refarmed-tools/Checks/CompatibilityChecks.cs) |
| Inicialização Vulkan | [layer.c](../extras/refarmed-tools/MineExactLayer/layer.c) · [layer.def](../extras/refarmed-tools/MineExactLayer/layer.def) | A negociação expõe a interface da camada. A conexão é iniciada após criar a instância Vulkan. | [Compatibility](../extras/refarmed-tools/Checks/CompatibilityChecks.cs) |
| Editor de cartões | [Program](../extras/refarmed-tools/SaveEditor/Program.cs) · [FieldPicker](../extras/refarmed-tools/Desktop/FieldPicker.cs) · [DiaryCard](../extras/refarmed-tools/Core/DiaryCard.cs) | Acompanhe seleção, prévia e exportação. A cópia de segurança preserva todos os diários do cartão. | [Cartão](../extras/refarmed-tools/Checks/Program.cs) |

### Acompanhar a fazenda e as minas

| Tarefa | Código | O que conferir | Testes relacionados |
|---|---|---|---|
| Contadores e rega | [FarmOverlay](../extras/refarmed-tools/Core/FarmOverlay.cs) · [OutdoorWatering](../extras/refarmed-tools/Core/OutdoorWatering.cs) · [FarmOverlayWindow](../extras/refarmed-tools/Cheats/FarmOverlayWindow.cs) | A indicação de rega e a proposta de alteração precisam concordar sobre a mesma célula. | [Overlay](../extras/refarmed-tools/Checks/OverlayChecks.cs) · [LiveCheat](../extras/refarmed-tools/Checks/LiveCheatChecks.cs) |
| Terreno, jogador e animais | [GameSessionSurvey](../extras/refarmed-tools/Cheats/GameSessionSurvey.cs) · [FarmSurvey](../extras/refarmed-tools/Core/FarmSurvey.cs) · [FarmBoard](../extras/refarmed-tools/Cheats/FarmBoard.cs) · [IntegratedWindow.Survey](../extras/refarmed-tools/Cheats/IntegratedWindow.Survey.cs) | Siga o quadro lido, a transformação de coordenadas e a distinção entre posição atual e última observação. | [FarmSurvey](../extras/refarmed-tools/Checks/FarmSurveyChecks.cs) |
| Plano agrícola | [Agriculture](../extras/refarmed-tools/Core/Agriculture.cs) · [AgriculturePlanning](../extras/refarmed-tools/Core/AgriculturePlanning.cs) · [AgricultureStore](../extras/refarmed-tools/Core/AgricultureStore.cs) · [CompanionAgriculture](../extras/refarmed-tools/Cheats/CompanionAgriculture.cs) | Compare critérios das estratégias, orçamento, proteção de edições, rascunho e publicação na Jornada. | [Agriculture](../extras/refarmed-tools/Checks/AgricultureChecks.cs) |
| Mapa informativo | [MineMap](../extras/refarmed-tools/Core/MineMap.cs) · [MineHud](../extras/refarmed-tools/Cheats/MineHud.cs) · [MineMapWindow](../extras/refarmed-tools/Cheats/MineMapWindow.cs) | Confira a ordem das linhas, a posição da entrada e a diferença entre terreno escavável e prêmio confirmado. | [LiveCheat](../extras/refarmed-tools/Checks/LiveCheatChecks.cs) · [MineExactLayout](../extras/refarmed-tools/Checks/MineExactLayoutChecks.cs) |
| Mapa exato | [MineExactLayout](../extras/refarmed-tools/Core/MineExactLayout.cs) · [MineExactSession](../extras/refarmed-tools/Cheats/MineExactSession.cs) | A seleção da mina muda o sentido dos índices. A visita, o estágio e a confirmação delimitam a grade em uso. | [MineExactLayout](../extras/refarmed-tools/Checks/MineExactLayoutChecks.cs) |

### Entender a Jornada e o guia

| Tarefa | Código | O que conferir | Testes relacionados |
|---|---|---|---|
| Localização e acesso | [VillagerOverlay](../extras/refarmed-tools/Core/VillagerOverlay.cs) · [VillagerLocation](../extras/refarmed-tools/Core/VillagerLocation.cs) · [CompanionFarmOverlay](../extras/refarmed-tools/Cheats/CompanionFarmOverlay.cs) | Diferencie ator observado, local atribuído e previsão. Um estabelecimento pode conter uma área privada. | [Overlay](../extras/refarmed-tools/Checks/OverlayChecks.cs) |
| Guia de consulta | [GuideCatalog](../extras/refarmed-tools/Cheats/GuideCatalog.cs) · [GuideView](../extras/refarmed-tools/Cheats/GuideView.cs) | Uma mesma reação alimenta as fichas por pessoa e por item. Preserve a ordem das colunas de presentes. | [Panel](../extras/refarmed-tools/Checks/PanelChecks.cs) |
| Leitura diária | [GameSessionJourney](../extras/refarmed-tools/Cheats/GameSessionJourney.cs) · [JourneySnapshot](../extras/refarmed-tools/Core/JourneySnapshot.cs) · [JourneyHistory](../extras/refarmed-tools/Core/JourneyHistory.cs) | Confira quais dados foram lidos juntos e qual evidência ficou persistida na Jornada correspondente. | [JourneyReading](../extras/refarmed-tools/Checks/JourneyReadingChecks.cs) · [Journey](../extras/refarmed-tools/Checks/JourneyChecks.cs) |
| Prioridades e tarefas | [CompanionJourney](../extras/refarmed-tools/Cheats/CompanionJourney.cs) · [JourneyPlanner](../extras/refarmed-tools/Cheats/JourneyPlanner.cs) · [JourneyRoutine](../extras/refarmed-tools/Cheats/JourneyRoutine.cs) · [JourneyReschedule](../extras/refarmed-tools/Cheats/JourneyReschedule.cs) | Distinga rotina diária, etapa de roteiro e pendência recuperável. Verifique as datas depois de saltos e retrocessos. | [Journey](../extras/refarmed-tools/Checks/JourneyChecks.cs) · [JourneyRoutine](../extras/refarmed-tools/Checks/JourneyRoutineChecks.cs) · [JourneyReschedule](../extras/refarmed-tools/Checks/JourneyRescheduleChecks.cs) |
| Roteiros | [JourneyRoutes](../extras/refarmed-tools/Core/JourneyRoutes.cs) · [Normal](../extras/refarmed-tools/Core/Routes/Normal.cs) · [Expert](../extras/refarmed-tools/Core/Routes/Expert.cs) · [Master](../extras/refarmed-tools/Core/Routes/Master.cs) · [Ultimate](../extras/refarmed-tools/Core/Routes/Ultimate.cs) | Preserve as chaves das metas já gravadas e teste os limites das janelas de calendário. | [JourneyRoute](../extras/refarmed-tools/Checks/JourneyRouteChecks.cs) |
| Agenda e personagens | [JourneyBook](../extras/refarmed-tools/Cheats/JourneyBook.cs) · [JourneyBookCalendar](../extras/refarmed-tools/Cheats/JourneyBookCalendar.cs) · [CompanionJourneyGuide](../extras/refarmed-tools/Cheats/CompanionJourneyGuide.cs) | Separe os dados de cada evento das regras de visibilidade e da revelação de spoilers. | [JourneyBook](../extras/refarmed-tools/Checks/JourneyBookChecks.cs) |
| Presentes | [JourneyBookGifts](../extras/refarmed-tools/Cheats/JourneyBookGifts.cs) · [JourneyBookSearch](../extras/refarmed-tools/Cheats/JourneyBookSearch.cs) · [CompanionJourneyGifts](../extras/refarmed-tools/Cheats/CompanionJourneyGifts.cs) | A busca aceita nomes alternativos. A inclusão opcional na mochila usa o ID do produto e uma prévia validada. | [JourneyBook](../extras/refarmed-tools/Checks/JourneyBookChecks.cs) · [JourneyReading](../extras/refarmed-tools/Checks/JourneyReadingChecks.cs) |
| Economia | [CompanionJourneyEconomy](../extras/refarmed-tools/Cheats/CompanionJourneyEconomy.cs) | Valores em caixa, receitas a receber e projeções têm momentos de confirmação diferentes. | [JourneyPort](../extras/refarmed-tools/Checks/JourneyPortChecks.cs) |

As suítes da coluna final cobrem regras relacionadas. A execução real do Vulkan, o foco das janelas e a interação física com monitores exigem a [validação manual](testes.md#roteiro-de-aceitação-manual).

### Acompanhar as decisões da versão 2.3

| Pergunta | Onde procurar | Teste |
|---|---|---|
| Qual tarefa pertence a um detonado? | [FaithfulCatalog](../extras/refarmed-tools/Core/FaithfulCatalog.cs) reúne as listas de Normal, Expert, Master e Ultimate. Uma edição explícita autoriza reutilizar uma etapa adaptativa. | [Cobertura editorial](../extras/refarmed-tools/Checks/FaithfulCatalogChecks.cs) |
| Quando uma leitura confirma a tarefa? | [JourneyFaithful](../extras/refarmed-tools/Cheats/JourneyFaithful.cs) produz as tarefas e o resumo usado em Hoje e no painel. [JourneyRouteProgress](../extras/refarmed-tools/Core/JourneyRouteProgress.cs) guarda as decisões de cada roteiro. | [Progresso e calendário](../extras/refarmed-tools/Checks/FaithfulJourneyChecks.cs) |
| Como esconder uma ferramenta sem perder o acesso? | [VisualProfiles](../extras/refarmed-tools/Core/VisualProfiles.cs) define visibilidade, ordem e sincronização. [CompanionVisualProfiles](../extras/refarmed-tools/Cheats/CompanionVisualProfiles.cs) reúne a edição e a recuperação por Mais. | [Perfis e navegação](../extras/refarmed-tools/Checks/VisualProfileChecks.cs) |

## Documentação que acompanha o código

Os comentários `///` aparecem ao consultar os símbolos no editor. Os blocos `//` explicam decisões locais, como a precedência de uma leitura do jogo sobre uma previsão. Em classes parciais, o resumo do tipo fica na declaração principal e o cabeçalho de cada parte indica a sua responsabilidade.

Para verificar os comentários e gerar os arquivos XML, execute na raiz do repositório com o SDK .NET 10.

```powershell
dotnet build Aurora.slnx -c Release -p:GenerateDocumentationFile=true
dotnet run --project extras/refarmed-tools/Checks/Checks.csproj -c Release --no-build
```

Cada projeto coloca o XML ao lado do assembly correspondente em `bin/Release`, na pasta do seu destino .NET. Por exemplo, o catálogo do núcleo aparece em `extras/refarmed-tools/Core/bin/Release/net10.0/Core.xml`. O compilador verifica a sintaxe XML e alerta sobre membros públicos sem documentação. As verificações do domínio continuam a cargo de Checks.

## Da solução ao pacote

- [Directory.Build.props](../extras/refarmed-tools/Directory.Build.props) concentra os metadados e a versão dos cinco projetos. Os executáveis usam o [manifesto de DPI](../extras/refarmed-tools/Desktop/dpi.manifest).
- [publish.ps1](../extras/refarmed-tools/publish.ps1) coordena a compilação da camada, a publicação dos aplicativos, os testes, a exportação do catálogo e a revisão do ZIP. O comando `Get-Help ./extras/refarmed-tools/publish.ps1 -Full` descreve os parâmetros.
- [ci.yml](../.github/workflows/ci.yml) executa a validação no Windows e guarda o pacote de teste temporariamente. A criação de uma release é uma decisão separada. Consulte [como preparar uma distribuição](../CONTRIBUTING.md#compilar-o-pacote-completo).
