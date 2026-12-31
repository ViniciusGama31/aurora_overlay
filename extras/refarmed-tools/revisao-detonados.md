# Jornada fiel • revisão dos quatro detonados

O Aurora consulta um catálogo local em português. As fichas são resumos editoriais próprios, com orientações, tarefas e estimativas separadas. A consulta funciona sem conexão. Não há reprodução das páginas, imagens ou mapas do site. O jogador pode conferir uma divergência pelo detonado, ano, estação e dia indicados na ficha.

## Fontes e cobertura

Foram consultados os quatro guias publicados pelo site Harvest Moon Back to Nature, incluindo blocos de tarefas diárias, narrativas datadas, panoramas e encerramentos. A coluna de etapas conta datas com pelo menos uma ação específica, inclusive as janelas de execução. As colunas seguintes excluem as datas já contadas à esquerda. O primeiro dia da primeira primavera é a apresentação em todos os níveis.

| Fonte | Duração | Com etapa | Só rotina ou rotina com nota | Só notas | Sem entradas |
|---|---:|---:|---:|---:|---:|
| [Normal](https://harvestmoonbtn.com.br/detonado-normal) | 360 | 255 | 104 | 0 | 1 |
| [Expert](https://harvestmoonbtn.com.br/detonado-expert) | 120 | 115 | 4 | 0 | 1 |
| [Master](https://harvestmoonbtn.com.br/detonado-master) | 120 | 88 | 31 | 0 | 1 |
| [Ultimate](https://harvestmoonbtn.com.br/detonado-ultimate) | 90 | 57 | 1 | 21 | 11 |
| **Total** | **690** | **515** | **140** | **21** | **14** |

Esses totais descrevem o catálogo fiel antes de considerar o que já existe na fazenda. O catálogo anterior da Jornada adaptativa tem 518 datas com etapas específicas, 168 só com rotina e quatro apresentações. O modo fiel não usa essa distribuição para preencher os dias vazios.

## Como ler o catálogo

- **Etapa de data única.** A colheita de tomates do Normal aparece no dia 11 do primeiro verão. A data do guia não garante que já existam tomates maduros na partida.
- **Janela.** Uma compra com datas alternativas tem um só identificador e uma confirmação. No Normal, a mochila média pode ser comprada na janela entre os dias 11 e 17 da primeira primavera. O último dia ainda está dentro do prazo.
- **Repetição.** No Normal e no Master, os seis turnos na vinícola, de 15 a 20 do outono, são compromissos independentes. O intervalo de entrada termina antes das 17h. Os contratos dos duendes no Ultimate são pedidos em dias específicos. Uma semana de trabalho não cria sete contratações.
- **Rotina.** Cada ação recorrente tem uma ocorrência por data. O Aurora verifica pré-requisitos conhecidos no dia atual. As outras datas mantêm o texto condicional. Tarefas genéricas de cuidados não recebem confirmação automática a partir de um único gesto.
- **Nota.** Uma estimativa, uma alternativa indicada pelo autor ou um conselho de contexto não recebe caixa de seleção. Sem instruções, a data fica livre. Depois do último dia, as sugestões do epílogo ficam no balanço.
- **Pendência.** Um prazo passado continua vinculado à data de origem. Uma observação posterior registra o momento da leitura. Uma fazenda observada pela primeira vez no meio do ano não comprova que as recomendações anteriores foram descumpridas.

### Critérios nos pontos de divergência

| Guia e período | Decisão de edição |
|---|---|
| Normal, primavera do ano 1 | O passeio do prefeito é uma sugestão. TV, calendário, ferramentas, terreno e plantio podem ser conferidos separadamente. O machado de cobre aparece nos dias 15 e 16 com a mesma chave porque o índice e o corpo diferem. |
| Normal, verão, outono e inverno do ano 1 | A mochila maior, o liquidificador e o forno preservam as datas alternativas indicadas pelo texto e pelo panorama. O leite, a ração, a venda e as opções de festival dependem da partida. |
| Normal, primavera do ano 2 | A lista final e a narrativa divergem sobre o tamanho de alguns lotes. A ficha de sementes indica a diferença. Os gastos com rebanho, pasto e casa permanecem metas da estação quando o autor não dá dia único. |
| Normal, inverno do ano 2 e últimas duas estações do ano 3 | As seções sem metas ainda prescrevem cuidados diários. O inverno inclui os troncos, sem rega externa. A avaliação do ano 4 está no balanço. |
| Expert, primeira primavera | No dia 2 a meta é levantar 2.000 G na mina e semear quatro pacotes de repolho. O guia detalha outras compras ao longo da quinzena. Não se presume uma venda a partir do saldo. |
| Expert, verão e outono | A primeira safra pode financiar compras que faltaram. A construção da estufa tem referências em 21 e 22 do outono. A rega dos abacaxis internos exige conferir a estufa e o plantio. As ovelhas e os pacotes de capim têm confirmações independentes. |
| Master, primavera e verão | A orientação de duas Moondrops para Karen começa no dia 3 e é reiterada no 14. Essa é a janela editorial usada para as ocorrências. A narrativa e o resumo indicam lotes diferentes de cebola. O guia é conservado mesmo quando o calendário de um festival pode divergir da partida. |
| Master, inverno | O panorama menciona o pedido de casamento no dia 15. O texto também admite o dia 14 se a pretendente puder ser encontrada até as 15h. O aviso não toma a decisão pelo jogador. A estimativa financeira do fim do ano não cria uma meta. |
| Ultimate, primavera | A agenda inicial distingue os períodos antes e depois das 17h. A entrega do regador no dia 10 antecipa a rega. O retorno está previsto para o dia 13. A referência de mineração e as projeções de ganho são informativas. |
| Ultimate, verão e outono | Não se estende a agenda da primavera por analogia. O dia 15 do verão não tem ação datada. O dia 2 do outono tem apenas a orientação de pesca nas horas vagas. A nomenclatura do utensílio do dia 10 é a do autor e requer conferência da oferta no jogo. |
| Ultimate, último dia | Tentar obter a vara aprimorada é a ação datada. O saldo de 500 mil G é uma estimativa. O epílogo sobre máquinas, receitas e pesca não cria compromissos no inverno. |

## Progresso e manutenção

A implementação fica em [FaithfulCatalog](Core/FaithfulCatalog.cs), [Normal](Core/FaithfulNormal.cs), [Expert e Master](Core/FaithfulExpertMaster.cs) e [Ultimate](Core/FaithfulUltimate.cs). Cada livro aceita explicitamente os identificadores revisados de [JourneyRoutes](Core/JourneyRoutes.cs). Incluir uma ficha no catálogo adaptativo não a adiciona automaticamente ao modo fiel.

1. Mantenha a chave de uma etapa equivalente. Uma ficha antiga que agrupa ações não comprova todas as subtarefas.
2. Em Ultimate, uma marca antiga de `ultimate-212a` não deve confirmar as duas compras. A posse da galinha pode confirmar `ultimate-212a-chicken`. A ração exige confirmação independente em `ultimate-212a-feed`. O mesmo cuidado vale para as rações do Normal e do Master e para as novas etapas da casa no Normal.
3. Vincule uma rotina à chave da Jornada adaptativa somente quando uma mesma evidência comprovar a ação. Coletar erva azul e vendê-la são decisões diferentes. Uma marca única de `master-103e` não se propaga por todos os dias de presentes.
4. Revise o artigo, a narrativa do dia e o panorama antes de mudar um intervalo. Preserve a referência editorial, sinalize conflitos e atualize as expectativas em [FaithfulCatalogChecks](Checks/FaithfulCatalogChecks.cs). Use [FaithfulJourneyChecks](Checks/FaithfulJourneyChecks.cs) para validar a integração com as duas modalidades.

## Limites da revisão

A matriz automatizada percorre as 690 datas, verifica identificadores, condições, rotinas, limites, datas de controle e exceções. Não é uma reprodução integral dos guias nem uma prova de que o ReFarmed aceita toda ação descrita para o jogo original. O início e o fim de algumas janelas são decisões editoriais quando o autor usa expressões aproximadas. O desafio Ultimate inclui antecipação de sementes e previsões de ganho que variam conforme o port e a partida. Festivais, gatilhos, horários reais, equipamento, disponibilidade de lojas e eventos de história exigem conferência no jogo. A revisão não utilizou saves pessoais.
