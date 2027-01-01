# Aurora 2.4 · Jornada

A Jornada acompanha partidas solo no Windows x64, no painel integrado ou em dois monitores. A leitura ao vivo inclui o ReFarmed 1.22 **ac93bee1** e os perfis anteriores **546c8427** e **eddc19d6**. Consulte as funções disponíveis no launcher do Aurora. A leitura da Jornada, os comandos de presentes e os mapas exatos têm validações separadas. A consulta aos roteiros funciona sem o port e sem conexão.

## Primeiros passos

1. Extraia o ZIP em uma pasta nova, separada do jogo. Preserve as pastas Fonts, OverlayAssets, MineExactLayer e compatibility ao lado dos dois executáveis.
2. Abra **RefarmedCheats.exe**, confira a pasta do port e escolha **Iniciar jogo com o Aurora**. Use Vulkan se quiser incluir presentes por cheat. A opção **Conectar ao jogo aberto** permite consultar os dados quando houver um perfil compatível. Ela não inicia o canal de escrita.
3. Carregue a partida e entre em **Jornada**. Se a aba estiver recolhida, use **Todas**. Na primeira vez, escolha **Adaptativa** ou **Fiel ao detonado** em **Criar nova Jornada** e selecione um dos quatro guias. Em um diário já acompanhado, clique em **Retomar** e confira o código de seis caracteres.
4. Em **Hoje**, clique no título para ler a instrução e no círculo para marcar ou desfazer uma tarefa manual. Quando a recomendação estiver no cabeçalho, clique nela para abrir a ficha em destaque. Uma tarefa marcada como **Jogo** depende de evidência da partida.
5. No topo de **Hoje**, clique em **Adaptativa** ou **Fiel ao detonado**. O botão **Trocar detonado** abre os quatro guias. Outra opção é abrir **Jornada → Históricos → Modo e detonado**. Nas seções recolhidas da Jornada, procure **Mais…**.

## O que aparece em Hoje

| Escolha | O que entra no checklist | Se você perder um dia |
|---|---|---|
| **Adaptativa** | Etapas do detonado, rotina da fazenda, metas pessoais, alertas, oportunidades e previsões agrícolas publicadas. | O Aurora procura novas datas para tarefas recuperáveis. |
| **Fiel ao detonado** | Só as ações do guia escolhido e as rotinas que ele prescreve para o período. | Os prazos originais permanecem na Agenda. Consulte **Pendências anteriores** para conferir outras datas. |

Históricos que vieram da versão 2.2 continuam na **Adaptativa**. **Fiel ao detonado** usa resumos em português, organizados por data. A leitura da partida pode confirmar uma tarefa ou ocultar uma rotina sem pré-requisito, como escovar um cavalo ausente. O Aurora não acrescenta uma rodada de presentes, previsão agrícola ou meta pessoal ao checklist fiel. Essas ferramentas continuam disponíveis separadamente.

**Exemplo.** No dia 2 da primeira primavera, o Normal orienta plantar dois canteiros de pepino. O Expert orienta levantar 2.000 G na mina e plantar quatro pacotes de repolho. No Ultimate, ter uma galinha pode confirmar a aquisição da ave. Ainda cabe a você confirmar as três porções de ração.

### Trocar o modo ou o detonado

- **Mesmo diário, mesmo detonado.** Ao passar de Adaptativa para Fiel e voltar, tarefas equivalentes conservam as marcações. Uma confirmação antiga que agrupava várias ações não comprova automaticamente cada subtarefa nova.
- **Mesmo diário, outro detonado.** Escolha o guia em **Detonado desta partida**. A leitura atualiza as conquistas verificáveis, como a mochila que você já possui. Conclusões manuais e dispensas ficam separadas por roteiro. Ao retornar, selecione **Retomar** junto ao nome do detonado. O código da Jornada, as metas pessoais e as reservas continuam os mesmos.
- **Outro diário do jogo.** Entre em **Perfis** e selecione o histórico correspondente ou crie outro. A troca de roteiro não seleciona um save diferente.
- **Apenas comparar.** Abra **Roteiro** ou **Comparar roteiros sem trocar**. Alterne o nível de consulta e navegue de dia em dia ou de estação em estação. O detonado ativo continua o mesmo.

### Jogar com menos elementos na tela

Em **Todas → Personalizar → Menus e seções**, escolha **Detonado** e clique em **Salvar e aplicar**. Ele põe **Hoje**, **Agenda**, **Progresso**, **Roteiro** e **Pendências** no menu principal. O perfil organiza a tela. A escolha de **Fiel ao detonado** continua no botão de modo da Jornada.

O integrado e o painel do segundo monitor podem ter organizações diferentes. **Copiar do…** importa uma organização uma só vez. **Sincronizar telas** usa a configuração visual atual nos dois modos. Nenhuma dessas opções troca a partida ou o detonado. Para configurar uma tecla, abra **Ajustes → Atalhos do painel → Jornada**.

### Consultar sem abrir o jogo

Abra **Jornada offline** no launcher do Aurora. Escolha Normal, Expert, Master ou Ultimate. Use **−1** e **+1** para mudar de dia, ou **−30** e **+30** para andar uma estação. A consulta local não acompanha a partida nem registra conclusões. As informações ocultas podem ser reveladas individualmente. Abrir o site de referência exige conexão e pode mostrar spoilers.

## Datas e pendências no modo fiel

**Agenda** mostra até sete dias a partir da data da partida e permite avançar por semanas até o último dia do guia. Uma mesma compra pode aparecer em dias alternativos. Uma confirmação vale para a janela inteira. Já os seis turnos na vinícola no Normal e no Master têm marcações independentes.

Em **Hoje → Pendências anteriores**, examine **Recuperáveis** e **Para conferir**. O segundo grupo inclui prazos encerrados, períodos sem acompanhamento e confirmações em revisão. Use **Ver guia**, **Concluir** ou **Dispensar** quando disponíveis. A data da confirmação é a data acompanhada pelo Aurora. As rotinas diárias não viram dívida.

- Uma orientação ou projeção pode aparecer como **Guia**, sem caixa de seleção. Um dia sem tarefas não corresponde a um dia concluído.
- No Normal, o inverno do ano 3 ainda inclui cuidados com os animais e corte de troncos. No Ultimate, o dia 15 do verão não possui uma ação datada.
- O Normal cobre três anos. Expert e Master cobrem o primeiro ano. O Ultimate termina em 30 do primeiro outono. No dia seguinte ao fim do guia, **Balanço final** mostra o progresso e mantém as pendências disponíveis. Use **Continuar na Jornada adaptativa** se quiser receber outras sugestões. Voltar a um save anterior volta a exibir o calendário correspondente após uma leitura válida.

## O que muda no ReFarmed 1.22

O Aurora lê o arquivo `hmbtn.ini` da pasta do executável ao conectar. Configure primeiro o launcher do ReFarmed e inicie o jogo em seguida. Se abrir o Aurora com uma partida em andamento, confira se as opções salvas são as mesmas usadas ao iniciar o jogo. Quando uma opção relevante mudar, **Economia** sinaliza a pendência. Salve a partida e reinicie o jogo para adotar os novos valores. O Aurora não modifica esse arquivo.

- **Relógio.** Horários da Jornada e da agenda respeitam o formato de 12 ou 24 horas. A Jornada acompanha o minuto da simulação mesmo quando o relógio do jogo mostra intervalos de dez minutos. A velocidade indicada é nominal. O modo difícil acelera o relógio em 25% sobre o ritmo escolhido. Pausas, interiores e arredondamento do jogo alteram o tempo real.
- **Modo difícil.** A Jornada adaptativa avisa sobre pouca energia mais cedo. O gasto de energia dobra, a recuperação na fonte fica mais lenta e os ganhos positivos de amizade e romance dos moradores caem pela metade, com frações acumuladas pelo jogo. Os guias mantêm os valores originais de referência.
- **Animais.** Com acompanhamento do cachorro habilitado, três assobios seguidos alternam o acompanhamento. O chamado só é confirmado quando o cão responde. Brincar com a bola ou manter o cachorro acompanhando você na mesma área pode registrar o treino. Com a proteção de lã ativa, de 14 a 21 do outono a rotina adaptativa recomenda preservar a lã para o festival. A proteção do jogo vale para os duendes, e a sua tesoura continua funcionando.
- **Compras pela TV.** Se as opções estiverem ativas, a Jornada adaptativa sinaliza ofertas de sábado de geladeira maior (8.000 G) e cama de casal (10.000 G). A geladeira tem prioridade. Uma encomenda leva três dias até a data prevista. Confira a entrega no jogo. As condições seguem a versão 1.22. A sugestão de cama não confirma o estado civil nem o nascimento do bebê.

## Economia e reservas

Abra **Fazenda → Economia** ou **Jornada → Economia**. Na Adaptativa, também há um atalho em **Hoje**. Confira o dinheiro em mãos, a receita e os gastos da estação. O resultado da estação é a diferença entre os dois registros. O caixote é dinheiro a receber e a cesta ainda precisa ser descarregada. A estimativa após o pagamento soma apenas o caixote ao saldo atual. A lista de produtos do caixote só aparece se o total dos itens coincidir com o saldo lido.

Use **+1.000** e **−1.000** para ajustar a meta. Em **Estoque e reservas**, use **+1**, **−1** e **Liberar** por item. O Aurora separa primeiro os ingredientes reservados manualmente, depois os presentes da rodada e por último o excedente para venda. Se você tiver três nabos, reservar um para cozinhar e usar outro na rodada de presentes, só um entrará na projeção de venda. O painel indica quando faltar estoque. As reservas persistem na Jornada até você ajustá-las e não bloqueiam o uso do item no jogo.

No modo difícil, a estimativa de venda usa 70% do preço por unidade, arredondado para baixo, com mínimo de 1 G para itens de valor positivo. Compras pela tabela de lojas recebem acréscimo de 50%. Encomendas e contratação pelo Chef têm regras próprias. Com contratação em grupo habilitada, cada duende custa 200 G por semana ou 450 G por 30 dias no modo normal, e 1.000 G ou 1.500 G no difícil. O Aurora sinaliza cotações ausentes. A projeção de excedentes é separada do que já entrou no caixote.

## Plano agrícola

No planejador da fazenda, salve um rascunho para testar alternativas. Ao clicar em **Usar na Jornada**, o plano escolhido envia as previsões de semeadura, rega e colheita para **Hoje** e **Agenda** da Jornada adaptativa. Na modalidade fiel, o plano fica guardado e pode ser consultado em **Fazenda**. Regas e colheitas previstas se juntam à tarefa correspondente da rotina. Um rascunho posterior preserva o plano ativo. **Retirar previsões da Jornada** remove o planejamento da agenda e mantém o rascunho.

As previsões usam a data de escolha e pressupõem que você plante e regue conforme o plano. Apenas a leitura do campo ou sua confirmação conclui uma tarefa. Se o plantio mudar, revise a seleção. Cada plano pertence a uma Jornada, fazenda, ano e estação. Nenhuma dessas ações planta ou vende produtos no jogo.

## Checklist da fazenda na Jornada adaptativa

Na Jornada **Adaptativa**, **Hoje** reúne as tarefas do roteiro, compromissos e recomendações. **Rotina** mostra cuidados diários, produção, coleta, vendas e metas recorrentes. Em **+ Objetivo**, use o teclado virtual e escolha **Só hoje** ou **Todos os dias**. Remova metas em **Metas**.

- **Animais.** Pegue o cachorro e coloque-o no chão. Para os chamados do cão e do cavalo, aguarde o animal responder. A escovação entra quando há cavalo e escova. O Aurora também acompanha a montaria, comedouros, cuidados com o rebanho, ovos, ordenha, lã, peixes e colmeia conforme a fazenda.
- **Campo.** Visite a área externa. A tarefa de rega é atendida quando não restam canteiros secos e há evidência de cultivo. O mesmo vale para uma colheita antes observada como madura. O Aurora guarda a pendência ao sair e pode reabri-la se encontrar trabalho novo. A estufa e a conferência de saúde exigem confirmação manual.
- **Montanha.** Na primavera procure bambu e erva azul. No verão procure erva vermelha. No outono confira a árvore, o bosque e a montanha. A contagem indica quantos objetos foram retirados dos lugares disponíveis no dia. Se a tabela de objetos estiver ausente, vale uma coleta observada na mão na área indicada. A leitura não informa o destino dado a cada unidade.
- **Minas e caixa.** Recolha ao menos um minério na mina. Para reconhecê-lo, o Aurora precisa observar a entrada na mão e o aumento do estoque na mesma área. O depósito genérico acompanha o aumento do valor no caixote. O item é reconhecido pela lista reconciliada da caixa ou estimado pelo que saiu da mão com o preço correspondente. O recolhimento por Zack é outra etapa. Um depósito antigo, o saldo em dinheiro e a mochila inicial não comprovam a venda de hoje. Reserve itens para ferramentas, presentes e máquinas.
- **Marcações.** O rótulo **Jogo** identifica uma confirmação obtida das leituras. Uma ação rápida, um carregamento ou um período com o complemento fechado podem impedir a detecção. Se necessário, use o círculo para confirmar ou desfazer uma marca manual. Clique no título e em **Dispensar só hoje** para deixar a tarefa fora da contagem. Em **Rotina**, abra o título novamente para reincluir. Isso não altera o jogo.

As sugestões são uma adaptação dos [cuidados da fazenda](https://harvestmoonbtn.com.br/cuidando-da-fazenda), da [criação de animais](https://harvestmoonbtn.com.br/criando-animais), do [catálogo de itens](https://harvestmoonbtn.com.br/itens) e dos detonados citados abaixo. O horário das lojas segue a [referência da vila](https://harvestmoonbtn.com.br/a-vila). A situação real pode mudar por clima ou eventos.

## Dias pulados e atrasos na Jornada adaptativa

No primeiro uso em um diário já avançado, o Aurora confere melhorias que ainda podem ser verificadas. Não cria uma fila de afazeres manuais anteriores ao começo desse acompanhamento. No histórico vindo da RC2, a última data registrada serve de referência inicial.

**Hoje → Pendências** reúne metas anteriores, o prazo original e a data sugerida ou um motivo para revisão. A rotina recomeça diariamente. Uma oportunidade de festival perdida permanece vinculada à sua data. Para as demais metas recuperáveis, o assistente examina um ciclo de estações, as previsões disponíveis e os dias de abertura. Reserva até duas retomadas diárias, ou uma quando há três ou mais etapas pendentes no roteiro do dia. Use **Já concluí**, **Dispensar sem concluir** ou **Ver original**. No original é possível reabrir uma etapa manual ou voltar a planejar uma etapa dispensada.

**Agenda** exibe a projeção ajustada. Para lotes com plantio associado, a confirmação tardia muda a estimativa de colheita pelo mesmo número de dias dentro da estação. O cálculo usa a data da confirmação, inclusive quando você marca mais tarde uma ação antiga. Confira a maturação no campo. Se a projeção ultrapassar a estação, o Aurora sinaliza a pendência. **Roteiro** mantém a referência original. Saldos posteriores não comprovam que uma meta financeira foi alcançada no prazo.

## Durante a partida

- **Agenda** mostra a semana do detonado no modo fiel. A Adaptativa acrescenta oportunidades previstas e aniversários. O botão **Roteiro** compara resumos dos quatro guias. Os saltos de 30 dias mudam de estação. Trocar o nível da consulta preserva o roteiro do seu histórico.
- **Hoje** diferencia as pendências das etapas atendidas pelo jogo, registros manuais e adiamentos. O histórico registra a data e a hora da primeira confirmação de cada etapa mensurável. As condições da rotina são conferidas de novo a cada dia. Fora da área externa, volte à plantação para atualizar rega e colheita.
- **Pessoas** busca por nome ou apelido. Em **Aldeões**, use **Ficha** ou clique no cartão do rodapé. A residência de Karen fica separada da área pública da loja. Horários do guia são previsões. Festivais, chuva, eventos e o progresso podem alterar a rotina. Em **Progresso**, confira a distância até o próximo coração. Para os duendes, consulte os pontos, as habilidades, os dias e as tarefas do contrato quando disponíveis. A presença de cada duende precisa de confirmação no jogo.
- **Rodada** agrupa visitas acessíveis e prioriza o que está com você ou guardado, descontando as reservas de ingredientes. Consulte um item para saber onde obtê-lo. A busca por item aceita português e inglês. A segunda página da geladeira entra na leitura quando habilitada e entregue. Confira os casos de estoque parcial.
- **Devolução de presentes.** Se a opção estiver ativa, a rodada evita quem já atingiu o limite. O jogo pode devolver um presente sem ganho. Um item negativo ainda pode ser aceito e reduzir os pontos. O Aurora usa o indicador diário da partida para confirmar uma entrega e evita sugeri-la novamente no dia. Ele não identifica cada tentativa, repetição ou devolução individual. Confira manualmente as entregas aos duendes.
- **Preparar presentes** é opcional. Confira a prévia e pressione **Confirmar inclusão** para usar espaços vazios. Se o jogo mudar de área ou a mochila mudar antes da confirmação, faça nova prévia. Sem resposta, inspecione o inventário antes de qualquer outro comando. A conversa e a entrega de um presente usam os indicadores diários da página de amizades do ReFarmed para os 32 moradores. Não há confirmação de qual presente foi entregue. Para duendes e bebê, confira manualmente. Um acréscimo de afeição não marca uma cena como assistida.
- **Eventos** revela história, respostas e consequências separadamente. A opção de revelar tudo afeta apenas a Jornada escolhida. Marque como incompatíveis os ramos que não se aplicam à sua partida. Isso não os registra como assistidos. As páginas externas e o catálogo de auditoria podem conter spoilers.
- **Progresso** separa estimativa da fazenda, roteiro e extras. O objetivo opcional dos cinco recordes acompanha quem já alcançou 65.535 pontos durante uma leitura válida desta Jornada. Acompanhá-lo não é uma condição para terminar o calendário fiel. O vermelho começa em 60.000. O recorde permanece mesmo após queda de afeição ou restauração de estado. Antes do pedido, confira os eventos em aberto e os requisitos atuais.

## Clima de amanhã

Em **Cheats → Clima de amanhã**, confira os dois valores lidos. A lista começa com a previsão do jogo. O atalho mantém o valor que você configurou separadamente. Para mudar a previsão, escolha um clima e clique em **Aplicar agora**. Isso só muda a previsão do dia seguinte.

**Desfazer previsão** restaura o valor anterior à primeira alteração desse dia enquanto a mesma sessão continua aberta. O botão perde a validade se a previsão mudar por outro meio, se você carregar um estado ou trocar de dia. Fechar o complemento descarta a lembrança da previsão anterior. Não é possível reconstruir a previsão que existia antes de uma alteração feita numa versão antiga.

Se você salvar após aplicar, a previsão de amanhã pode ficar registrada no diário. O jogo calcula uma nova previsão na virada do dia. Certas datas podem impor sol, inclusive quando você escolheu chuva. **Evitar tempestades** trata furacões e nevascas e não impede a chuva comum. Consulte a [lógica das estações](https://github.com/coalslav/hmbtn-decomp/blob/main/src/overlay/11_GF_FARM/world/weather.c) e a [virada do dia](https://github.com/coalslav/hmbtn-decomp/blob/main/src/overlay/11_GF_FARM/world/clock_events.c).

## Histórico, atualização e recuperação

O histórico, as metas e as reservas ficam em `%LOCALAPPDATA%\RefarmedTools\journeys.sqlite3`. Os planos ficam na subpasta `agricultura` dessa mesma pasta. Os atalhos e preferências continuam separados. Faça backup da pasta completa antes de atualizar. Não distribua seus históricos com o aplicativo.

Desde a versão 2.2, o Aurora corrige a ordem de Timid, Hoggy, Staid e Aqua nos registros do ReFarmed. Os máximos lidos na versão anterior são reatribuídos uma única vez ao duende correto. Marcações manuais, pendências de revisão, favoritos e atalhos preservam o personagem escolhido. A atualização não desfaz mudanças feitas no jogo com versões anteriores.

O Aurora não escolhe automaticamente seu diário pelos nomes ou pela data. Ao trocar de diário, retorne à tela **Perfis** e selecione o código correspondente. Duas fazendas com nomes idênticos podem ter históricos distintos. O número do estado salvo não identifica o diário. Se a identificação de jogador e fazenda divergir, a coleta será suspensa.

Ao carregar um estado, abra **Revisar após carregar** e confirme ou reabra as marcações em dúvida. Se o Aurora não testemunhou um máximo anterior, não haverá recorde retroativo. Alterações de dia, estação ou horário podem exigir revisão. Confira o aviso de gravação antes de fechar.

Para fazer backup, encerre o complemento e copie o arquivo do histórico para uma pasta segura. A base mantém a revisão anterior do registro e cria uma cópia antes de migrar do formato 1. Uma falha física da base pode exigir restaurar o backup. Para retornar ao Aurora anterior, feche a versão de teste e execute o pacote anterior na pasta original. Não é preciso mover ou substituir saves, estados ou arquivos do jogo.

## Conteúdo e limites

A matriz do catálogo local cobre 690 datas nos quatro níveis. Uma data pode ter ações específicas, apenas rotina, só notas ou nenhuma entrada. As fichas são interpretações resumidas dos textos e panoramas dos guias. Algumas datas e quantidades divergem entre esses trechos. Por exemplo, o machado de cobre do Normal aparece como uma única etapa entre 15 e 16 da primeira primavera. Confira no jogo a disponibilidade de lojas, cenas e cultivos. Uma previsão não comprova a maturação, a venda nem o saldo.

- Os roteiros usam [Normal](https://harvestmoonbtn.com.br/detonado-normal), [Expert](https://harvestmoonbtn.com.br/detonado-expert), [Master](https://harvestmoonbtn.com.br/detonado-master) e [Ultimate](https://harvestmoonbtn.com.br/detonado-ultimate).
- As fichas remetem a [eventos](https://harvestmoonbtn.com.br/eventos), [calendário](https://harvestmoonbtn.com.br/eventos-anuais), [festivais](https://harvestmoonbtn.com.br/festivais), [itens](https://harvestmoonbtn.com.br/itens) e [receitas](https://harvestmoonbtn.com.br/receitas).
- As reações por variante usam as [tabelas de referência do jogo americano](https://github.com/coalslav/hmbtn-decomp/blob/a2dd23e4/src/overlay/11_GF_FARM/picture_cells.c#L385). Os registros não comprovam que a tradução ou o port manteve cada interação.
- A nota usa as regras observadas no [ReFarmed](https://github.com/d4rksp4rt4n/HMBTN-ReFarmed/blob/main/runtime/fixes.c). Compare o valor com o placar da partida. O contador de frutas sozinho não identifica as fontes coletadas.

## Alterações desta versão

No Aurora 2.4, a tarefa atual fica destacada em Hoje. O tema Foco permite expandir ou recolher a lista. A organização do painel é separada do histórico da partida. A confirmação automática depende das informações disponíveis na partida. A validação do calendário local não confirma todas as cenas, datas de loja ou combinações de opções do ReFarmed. Use uma cópia do cartão ao testar comandos do jogo.
