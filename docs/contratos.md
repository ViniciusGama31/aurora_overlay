# Contratos de dados do Aurora

[Guia do código](guia-do-codigo.md) · [Arquitetura](arquitetura.md) · [Testes](testes.md) · [Catálogo](catalogo.md)

Este guia descreve o que precisa continuar verdadeiro quando uma alteração atravessa mais de um módulo. Os valores numéricos abaixo correspondem ao código da série 2.3. Ao revisar uma build do port, confirme cada capacidade separadamente.

## Exemplo de rega

O comando **Regar plantações externas** é um bom ponto de entrada para conhecer o projeto. A tela apresenta um único botão e a execução pode atingir muitos canteiros. Para reproduzir a contagem sem o jogo, comece pelos casos de [OverlayChecks](../extras/refarmed-tools/Checks/OverlayChecks.cs) e [LiveCheatChecks](../extras/refarmed-tools/Checks/LiveCheatChecks.cs).

1. [PanelCatalog.OutdoorWater](../extras/refarmed-tools/Cheats/PanelCatalog.cs) identifica a ação coletiva. A ficha não tem um campo escalar para preencher.
2. [FarmOverlay.Decode](../extras/refarmed-tools/Core/FarmOverlay.cs) calcula o total pendente. [OutdoorWatering.WateredGround](../extras/refarmed-tools/Core/OutdoorWatering.cs) considera o tipo de plantação, o solo e o estágio. Zero significa que a célula deve ficar intacta.
3. A leitura contém 45 colunas × 25 linhas × 8 bytes, ou 9.000 bytes. Dentro de cada célula, o item começa no byte 0, o solo no 2 e o estágio no 4. `Plan` propõe apenas os dois bytes do solo de cada posição elegível.
4. No [painel clássico](../extras/refarmed-tools/Cheats/CheatPanel.cs), `PreviewWatering` registra quadro, estado, data e terreno durante a pausa. `ApplyWatering` refaz a prévia na confirmação. Uma mudança exige uma nova consulta.
5. No [modo integrado](../extras/refarmed-tools/Cheats/CompanionIntegrated.cs), `PrepareLiveWatering` inclui o terreno observado e as condições de contexto no lote. Após a resposta positiva, `ClearSurvey` invalida a amostra para que o mapa volte a consultar o jogo.

Exemplo para revisar uma mudança na regra de rega. Um nabo maduro no estágio 2 pode estar em solo seco. Ele deve continuar disponível para colheita sem gerar uma alteração de rega. Confira a célula, os contadores e o lote preparado. Um teste apenas do número de botões não detectaria essa divergência.

## Do clique à confirmação

O diagrama acompanha uma edição pontual pelo modo integrado. Efeitos como stamina infinita são controlados separadamente por `GameSession.Tick`. O mapa exato também tem um ciclo próprio.

```mermaid
sequenceDiagram
    participant UI as Companion
    participant S as GameSession
    participant V as MineExactConnection
    participant G as Camada nativa
    UI->>S: Preparar a partir da seleção e da partida
    S-->>UI: LiveBatch com condições e alterações
    alt Sem alterações necessárias
        UI-->>UI: Informar que o valor já está aplicado
    else Há alterações
        UI->>V: Enviar lote
        V-->>UI: Revisão pendente
        G->>G: Conferir contexto e comparar todas as entradas
        alt Todas as condições conferem
            G->>G: Aplicar substituições
            G-->>V: Confirmar revisão com resultado 1
        else Estado divergente ou lote inválido
            G-->>V: Confirmar revisão com resultado 2
        end
        UI->>V: Consultar resultado da revisão
        V-->>UI: Pendente ou resultado correspondente
    end
```

- **Identidade.** [PortProfile](../extras/refarmed-tools/Cheats/PortProfile.cs) confere o executável e identifica as capacidades da build. [ProfileStore](../extras/refarmed-tools/Cheats/ProfileStore.cs) prioriza os [perfis incorporados](../extras/refarmed-tools/compatibility). A importação de um perfil local não substitui um perfil incorporado nem habilita por si só as funções que exigem revisão do binário.
- **Estado.** [GameSession](../extras/refarmed-tools/Cheats/GameSession.cs) separa a base da imagem do port da RAM lógica do jogo. Uma alteração em `Field` usa o endereço relativo da RAM. Os deslocamentos no arquivo do cartão são resolvidos por [DiaryData.Offset](../extras/refarmed-tools/Core/DiaryCard.cs).
- **Validação.** [GameFields.Prepare](../extras/refarmed-tools/Core/GameFields.cs) pode produzir mais de uma alteração. Por exemplo, reduzir a energia máxima pode exigir reduzir a energia atual no mesmo pedido. Se houver máscara, os bits alheios ao campo precisam sobreviver à edição.
- **Confirmação.** `SubmitLive` permite um pedido pendente. `PollLive` descarta uma sessão encerrada ou substituída. Só executa a confirmação específica se a resposta corresponder à revisão enviada e indicar sucesso. Ao editar a previsão, uma nova leitura ainda precisa confirmar a data e o clima resultante.

## Comunicação entre C# e C

O [lado gerenciado](../extras/refarmed-tools/Cheats/MineExactConnection.cs) cria um mapeamento para a instância iniciada pelo Aurora. A [camada nativa](../extras/refarmed-tools/MineExactLayer/mine_exact.c) compartilha o mesmo contrato. Altere as duas representações em conjunto e confira as asserções de tamanho em C quando uma estrutura mudar.

| Parte do formato v3 | Responsabilidade |
|---|---|
| Primeiros 256 bytes | `MineMapping` carrega a identificação, a proposta de grade e a resposta da camada. As revisões de pedido e resposta são independentes. |
| Cabeçalho seguinte de 48 bytes | `LiveMapping` identifica a revisão do lote, a resposta, o contexto da cena, o número de entradas, o tamanho e a disponibilidade do canal. |
| Até 65.536 bytes de conteúdo | [LiveBatch.Encode](../extras/refarmed-tools/Cheats/LiveBatch.cs) grava três inteiros de 32 bits em ordem little-endian por entrada, seguidos dos bytes esperados e, se houver alteração, de igual quantidade de bytes novos. |
| Confirmação | Zero representa ausência de publicação inicial. Uma revisão ímpar ainda está em preparação. O leitor aceita uma revisão par estável. O resultado é publicado antes da confirmação de que o espaço pode ser reutilizado. |

Uma condição sem substituição compara os bytes observados. Uma entrada com substituição compara e propõe o novo valor. A rotina `consume_live` percorre o lote em duas passagens. A primeira confere os limites, o contexto, as áreas permitidas e as comparações. A segunda realiza as substituições. Uma comparação falha impede que o começo do lote seja aplicado isoladamente.

### Minas e mudança de andar

| Identificador | Quando perde a validade |
|---|---|
| Visita | Ao sair, trocar de mina ou carregar um estado. A ativação manual pertence à visita. |
| Estágio | Quando muda o andar, a mina ou a linha do tempo. A revisão de uma grade só serve para o estágio de origem. |
| Revisão | Quando uma nova solicitação passa a ocupar o mesmo canal. Uma resposta antiga não confirma o pedido atual. |

O [mapa informativo](../extras/refarmed-tools/Core/MineMap.cs) opera sobre uma grade de 10 × 10. O jogo registra as células por coluna. O minimapa usa `linha × 10 + coluna`. Para testar a conversão, use uma escada fora da diagonal, por exemplo linha 2 e coluna 7. Ela ocupa o índice 72 no registro do andar e o 27 na grade visual, com índices iniciados em zero.

O [gerador](../extras/refarmed-tools/Core/MineExactLayout.cs) usa a tabela da mina e do andar. O mesmo número pode designar prêmios diferentes nas duas minas. `Empty` indica uma escavação sorteada sem prêmio. `Unchanged` preserva uma posição fora da grade de intervenção. A [sessão](../extras/refarmed-tools/Cheats/MineExactSession.cs) apresenta apenas a grade confirmada. Ao desligar, ela interrompe a geração para os próximos andares e preserva o que já foi anunciado no atual.

## Leituras, calendário e persistência

| Fonte | Convenção | Erro a evitar |
|---|---|---|
| [JourneyReading](../extras/refarmed-tools/Cheats/GameSessionJourney.cs) | A leitura bruta usa ano e dia iniciados em zero. [JourneySnapshot](../extras/refarmed-tools/Core/JourneySnapshot.cs) expõe ano e dia a partir de 1 e estações de 0 a 3. | Somar um dia pela segunda vez ao montar a agenda. |
| [JourneyHistory](../extras/refarmed-tools/Core/JourneyHistory.cs) | O índice absoluto segue `(ano - 1) × 120 + estação × 30 + dia - 1`. A comparação de horários considera a madrugada antes de 06h como continuação do dia de trabalho. | Tratar a passagem da meia-noite como restauração automática de um estado. |
| [JourneyRoutes](../extras/refarmed-tools/Core/JourneyRoutes.cs) | Datas inicial e final inclusivas. Horários em minutos com fim exclusivo. As etapas têm chaves usadas pelo histórico. | Trocar o identificador de uma meta ao revisar apenas seu texto. |
| [Localização](../extras/refarmed-tools/Core/VillagerLocation.cs) | Presença observada, área atribuída e previsão têm graus diferentes de certeza. O acesso é classificado à parte. | Prometer que o morador está na área pública de uma loja só porque a rotina aponta para o prédio. |
| [Mapa da fazenda](../extras/refarmed-tools/Cheats/GameSessionSurvey.cs) | Terreno e animais têm intervalos de atualização distintos. A trilha usa a geração da partida, data e hora. | Apresentar a última posição conhecida como uma leitura atual ou misturar duas partidas. |

### Arquivos locais

A raiz padrão fica em `%LOCALAPPDATA%\RefarmedTools`. Os planos e históricos pertencem ao jogador e devem ficar fora do controle de versão. Para reproduzir falhas, prefira dados sintéticos.

| Caminho relativo | Conteúdo e responsável |
|---|---|
| `port-path.txt` e `profiles/` | [DesktopUi](../extras/refarmed-tools/Desktop/DesktopUi.cs) lembra a instalação. ProfileStore guarda definições locais por hash do executável. |
| `display.json` e `mapa-avisos.txt` | Escolha de telas e preferência de avisos de clima e fim de dia no mapa. |
| `visual-profiles.json` | [VisualProfiles](../extras/refarmed-tools/Core/VisualProfiles.cs) conserva as organizações do integrado e do segundo monitor. Não armazena posições físicas nem alterações da partida. |
| `ui-settings.json` e `live-shortcuts.json` | [PanelPreferences](../extras/refarmed-tools/Cheats/PanelCatalog.cs) guarda favoritos, parâmetros e atalhos gerais. O modo integrado mantém à parte a ficha, o endereço, o valor e as teclas de cada ação direta. |
| `journeys.sqlite3` | JourneyStore associa cada ID de Jornada ao conteúdo serializado e à cópia anterior. Uma marca em revisão não conta como conclusão confirmada. O campo Faithful ausente equivale a Adaptativa. OtherRoutes preserva os demais roteiros do diário. ObservedDates separa datas acompanhadas de lacunas. |
| `agricultura/` | [AgricultureStore](../extras/refarmed-tools/Core/AgricultureStore.cs) separa planos por Jornada e estação absoluta. O rascunho pode mudar sem substituir as previsões já publicadas. |
| `backups/` | O [editor](../extras/refarmed-tools/SaveEditor/Program.cs) preserva o cartão antes da substituição. A recuperação afeta o cartão inteiro. |
| `vulkan/` | Cache opcional da DLL e do manifesto para carregadores com limitações de caminho. A identificação depende do conteúdo dos dois arquivos. |

## Revisão antes de alterar um contrato

- **Novo campo.** Confira a largura, os limites, os bits compartilhados, os efeitos conflitantes e a disponibilidade no cartão. Teste o valor mínimo, o máximo e uma escolha inválida.
- **Nova tarefa.** Dê uma chave estável à etapa. Defina como distinguir uma falta de leitura de uma tarefa pendente. Simule avanço normal, dia pulado e retorno a um estado anterior.
- **Novo perfil.** Verifique a identificação no arquivo e a compatibilidade na sessão. Documente separadamente as capacidades que dependem da camada nativa. Use o [diagnóstico do executável](testes.md#diagnóstico-opcional-do-executável).
- **Mudança no painel.** Confira escala, barra de tarefas, fluxo de Esc e retorno da janela original. Uma simulação de monitor não comprova o comportamento do foco com controle físico.
