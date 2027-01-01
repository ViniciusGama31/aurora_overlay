# Por dentro do Aurora

[Projeto](../README.md) · [Guia do código](guia-do-codigo.md) · [Contratos de dados](contratos.md) · [Compilar](../CONTRIBUTING.md) · [Testes](testes.md)

O projeto tem dois executáveis WPF. O launcher acompanha uma instância do ReFarmed enquanto a partida está aberta. O editor trabalha com uma imagem de cartão selecionada pelo usuário. Esses dois caminhos compartilham o catálogo, mas têm permissões, validações e ciclos de gravação distintos.

```mermaid
flowchart LR
    Player[Jogador] --> UI[Launcher e painel WPF]
    Player --> Editor[Editor WPF]
    UI --> Profile[Identidade e perfil]
    Profile --> Session[Sessão de jogo]
    Session -->|Leituras| Game[ReFarmed]
    Session -->|Comandos compatíveis| Layer[Camada Vulkan]
    Layer --> Game
    Session -->|Observações| Plan[Jornada e Fazenda]
    Plan -->|Sugestões| UI
    Plan --> Data[(SQLite e JSON locais)]
    UI --> Choices[(Preferências locais)]
    Editor --> Card[Diário e prévia]
    Card -->|Exportar ou substituir| MCD[(Cartão .mcd)]
```

## Painel modular da versão 2.4

O [guia da interface](manual/interface.md) descreve os controles. No núcleo, `VisualProfiles` mantém as organizações de cada tela e os modelos salvos. O editor trabalha sobre um rascunho. Ao aplicar, o Aurora valida a revisão lida e grava `interface-v2.json` por substituição, preservando `visual-profiles.json` para a versão 2.3.

`VisualLayout.ResolveBoard` mescla a configuração geral com os ajustes explícitos da área. Por isso uma altura própria da Mina da Cachoeira pode acompanhar uma mudança de posição no painel base. A grade, o modo livre e as abas usam a mesma organização. O WPF traduz o resultado em blocos visuais e mantém o jogo com o foco de entrada.

A busca e o histórico guardam destinos de consulta. Ao voltar a uma ficha, a interface lê o estado atual. Executar um cheat requer uma ação separada. A prévia usa miniaturas e não encaminha cliques aos controles da partida.

## Onde começar no código

| Área | Entrada e responsabilidade |
|---|---|
| Aplicação | [Program.cs](../extras/refarmed-tools/Cheats/Program.cs) inicia o launcher e a classe parcial `Companion`. Os arquivos `Companion*.cs` reúnem as interações de cada tela. |
| Apresentação | [IntegratedWindow.cs](../extras/refarmed-tools/Cheats/IntegratedWindow.cs), [Dashboard](../extras/refarmed-tools/Cheats/IntegratedWindow.Dashboard.cs) e [estilos](../extras/refarmed-tools/Cheats/PanelStyles.xaml) criam controles, navegação e cartões. [Desktop](../extras/refarmed-tools/Desktop) fornece componentes WPF compartilhados. |
| Telas e foco | [AuroraDisplays.cs](../extras/refarmed-tools/Cheats/AuroraDisplays.cs) resolve a disposição. [CompanionIntegrated.cs](../extras/refarmed-tools/Cheats/CompanionIntegrated.cs) guarda a geometria original da janela e coordena expansão e restauração. [Native.cs](../extras/refarmed-tools/Cheats/Native.cs) concentra a integração Win32. |
| Identidade | [ProfileStore.cs](../extras/refarmed-tools/Cheats/ProfileStore.cs) e [PortProfile.cs](../extras/refarmed-tools/Cheats/PortProfile.cs) conferem a identidade com os [perfis JSON](../extras/refarmed-tools/compatibility). |
| Sessão | [GameSession.cs](../extras/refarmed-tools/Cheats/GameSession.cs) contém as operações de uma instância. As partes [Journey](../extras/refarmed-tools/Cheats/GameSessionJourney.cs) e [Survey](../extras/refarmed-tools/Cheats/GameSessionSurvey.cs) organizam as leituras específicas. |
| Catálogos | [Catalog.cs](../extras/refarmed-tools/Core/Catalog.cs) define campos do diário. [PanelCatalog.cs](../extras/refarmed-tools/Cheats/PanelCatalog.cs) reúne campos, ações e efeitos da interface. |
| Dados do jogador | [JourneyHistory.cs](../extras/refarmed-tools/Core/JourneyHistory.cs) mantém o histórico e a revisão. [AgricultureStore.cs](../extras/refarmed-tools/Core/AgricultureStore.cs) preserva planos por Jornada e estação. |
| Editor | [SaveEditor](../extras/refarmed-tools/SaveEditor/Program.cs) coordena a seleção, as pendências e a substituição. [DiaryCard.cs](../extras/refarmed-tools/Core/DiaryCard.cs) valida a organização do cartão. |
| Código nativo | [MineExactLayer](../extras/refarmed-tools/MineExactLayer) contém a camada C17 para a sessão Vulkan. O script de publicação a compila com Clang e MinGW. |
| Verificação | [Checks](../extras/refarmed-tools/Checks/Program.cs) é uma suíte executável que compartilha código real e usa cenários sintéticos. |

## Acompanhar um aldeão sem interromper o jogo

O jogo continua em sua janela SDL. O modo integrado calcula a área útil do monitor e reserva regiões para o jogo e para a interface lateral. Em dois monitores, a janela do jogo ocupa a tela escolhida e o dashboard usa a outra. As interações usam controles que evitam ativar a janela sobre o jogo. Seletores, teclado numérico e teclado virtual dispensam o foco de um campo de texto comum.

Ao trocar de área, o [contexto do dashboard](../extras/refarmed-tools/Cheats/DashboardContext.cs) considera se há uma consulta ou edição em curso. Se a segunda tela sumir, o dashboard fica oculto. O último pedido de navegação pode ser retomado quando a tela reaparecer.

A [localização](../extras/refarmed-tools/Core/VillagerLocation.cs) separa presença observada, localização atribuída e previsão de rotina. Uma loja pode ter uma residência privada no mesmo prédio. A apresentação precisa informar a origem e o acesso, mesmo que o nome da área pareça suficiente.

## Um dia que volta no tempo

[JourneyPlanner](../extras/refarmed-tools/Cheats/JourneyPlanner.cs) organiza o plano diário. [JourneyRoutine](../extras/refarmed-tools/Cheats/JourneyRoutine.cs) acompanha observações e [JourneyReschedule](../extras/refarmed-tools/Cheats/JourneyReschedule.cs) trata oportunidades perdidas. O checklist mantém separadas as conclusões observadas, as confirmações do jogador e as pendências de revisão.

```mermaid
flowchart TD
    A[Partida carregada] --> B{Histórico corresponde?}
    B -->|Não| C[Solicitar outra Jornada]
    B -->|Sim| D[Comparar relógio e carregamentos]
    D -->|Retrocesso| E[Revisar marcações]
    D -->|Dias pulados| F[Recalcular atrasos]
    D -->|Continuidade| G[Aplicar evidências do dia]
    E --> H[Hoje e Agenda]
    F --> H
    G --> H
    H --> I[Salvar histórico local]
```

O [planejador agrícola](../extras/refarmed-tools/Core/AgriculturePlanning.cs) recebe o terreno, os recursos e os limites escolhidos. Áreas editadas à mão ficam protegidas. Publicar previsões na Jornada muda o planejamento local. A rega real passa por uma [ação separada](../extras/refarmed-tools/Core/OutdoorWatering.cs).

## Uma Jornada e quatro roteiros

O diário aberto define a partida. A escolha entre Adaptativa e Fiel pertence a esse diário. Uma troca de detonado guarda as marcações, dispensas, dias observados e confirmações automáticas da rota anterior. A aplicação consulta novamente a fazenda e recalcula as evidências. O identificador da Jornada permanece o mesmo para que reservas e planos agrícolas continuem associados à partida.

Na opção fiel, o calendário editorial determina o conteúdo de Hoje e da Agenda. A leitura atual filtra atividades cujo pré-requisito conhecido está ausente. O resumo reúne a próxima ação e o total de tarefas. O cabeçalho e o segundo monitor reutilizam esse resultado. Uma mudança de contexto invalida cliques antigos, inclusive ao mudar de dia com uma tarefa de mesmo nome.

## Aparência independente da partida

O editor trabalha em um rascunho. O jogador aplica a organização ao integrado, ao segundo monitor ou a ambos. A cópia usa a ordem lógica dos itens. A sincronização mantém uma organização compartilhada e permite recuperar a anterior ao separar as telas. Ocultar uma ferramenta restringe a abertura por contexto, mas o usuário ainda pode chamá-la pelo atalho. A preferência visual não contém comandos, valores de cheats nem identificadores de partidas.

## Limites entre consulta, comando e gravação

1. **Consulta.** O launcher identifica o executável e a disponibilidade das funções. Uma sessão sem perfil compatível continua permitindo o uso das páginas offline.
2. **Comando ao vivo.** Na partida iniciada pelo Aurora com Vulkan, [LiveBatch](../extras/refarmed-tools/Cheats/LiveBatch.cs) reúne condições e substituições vinculadas ao estado observado. Troca de área, recarga de estado ou conteúdo divergente invalidam uma prévia. Confirme o resultado antes de repetir.
3. **Efeito contínuo.** A sessão mantém o efeito enquanto estiver ativo. Uma edição pontual pode encerrar o efeito conflitante. As preferências gravam a configuração, sem reativá-la automaticamente ao carregar.
4. **Mapa exato.** [MineExactLayout](../extras/refarmed-tools/Core/MineExactLayout.cs) calcula a grade e [MineExactSession](../extras/refarmed-tools/Cheats/MineExactSession.cs) coordena a visita. A grade aceita permanece até a troca de andar mesmo se o usuário pedir para desligar.
5. **Cartão.** O editor reúne alterações em uma prévia antes de exportar. Para substituir, verifica se o jogo foi fechado e se o cartão ainda corresponde ao arquivo aberto. A recuperação abrange o cartão inteiro.

## Dados locais e diagnóstico

A pasta `%LOCALAPPDATA%\RefarmedTools` contém a seleção de instalação, preferências, perfis importados, backups de cartões, histórico SQLite e planos agrícolas. Seus dados pertencem à máquina do jogador. O ZIP de distribuição recolhe apenas os documentos, recursos, componentes compilados e licenças especificados em [publish.ps1](../extras/refarmed-tools/publish.ps1).

Para investigar uma falha de instalação, compare primeiro o diagnóstico da Central e o modo de inicialização. Consulte a [matriz de testes](testes.md) antes de ampliar a compatibilidade.
