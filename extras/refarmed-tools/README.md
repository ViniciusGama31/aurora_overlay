# Ferramentas para HMBTN ReFarmed

**Aurora 2.4.0** · Acesse **Todas → Personalizar** no painel ou **Personalizar interface** na Central. Na pasta extraída, consulte `Interface.md` e `Guia-Aurora-2.4.pdf`. O [manual completo em PDF](https://github.com/ViniciusGama31/aurora_overlay/releases/download/v2.4.0/Manual-Aurora-2.4.0.pdf) também está disponível na página da versão.

Extraia o pacote em uma pasta nova, separada do jogo. Os dois aplicativos são portáteis e usam a instalação existente do HMBTN ReFarmed.

**Local de extração no Windows.** Para usar a camada Vulkan do Aurora, prefira um caminho sem acentos, como `C:\Jogos\Aurora`. O Aurora tenta usar o nome curto do Windows. Se precisar, mantém uma cópia verificada da DLL e do manifesto da camada em `%LOCALAPPDATA%\RefarmedTools\vulkan`, desde que esse caminho também não tenha acentos. Em alguns volumes o jogo abre, mas a camada pode ficar indisponível em caminhos com acentos. Se acontecer, mova a pasta completa do Aurora para um caminho sem acentos e inicie o jogo pelo Aurora com Vulkan. A instalação original e os saves podem permanecer onde estão.

## Aurora 2.4.0 · ReFarmed 1.22

Abra **RefarmedCheats.exe** na pasta extraída. **Personalizar interface** permite preparar os dois modos de exibição antes de iniciar o jogo.

- **Reduzir os menus** — em **Todas → Personalizar → Menus e seções**, escolha **Essencial** e **Salvar e aplicar**. Use **Todas** para recuperar uma ferramenta ou restaurar a aparência.
- **Organizar a tela** — em **Personalizar**, use **Aparência** para escolher o tema e **Editar painel base** para posicionar ou agrupar blocos. Em **Ajustes por local**, defina exceções para uma área. Guarde suas escolhas em **Perfis de interface**, volte a **Interface** e confirme em **Salvar e aplicar**.
- **Seguir o detonado** — em **Jornada → Hoje**, clique em **Fiel ao detonado** no alto da tela. Use **Trocar detonado** para escolher o guia. O guia [Jornada](JORNADA.md) explica a troca de roteiro e o [registro editorial](revisao-detonados.md) identifica as fontes e as datas sem instruções.
- **Atualizar a partir da 2.3** — o Aurora importa a organização anterior na primeira abertura e usa `interface-v2.json` ao salvar. A versão anterior continua lendo `visual-profiles.json`. O arquivo [PERSONALIZACAO.md](PERSONALIZACAO.md) descreve os menus da 2.3.

Esta versão reconhece a build PT-BR **ac93bee1**. Extraia em uma pasta nova e use **RefarmedCheats.exe**. Na **Central de compatibilidade**, confira a pasta do jogo e os recursos da sua build. O launcher valida de novo ao iniciar. As próximas builds podem exigir outro perfil. Os guias continuam disponíveis quando as funções de leitura ou escrita estiverem bloqueadas.

### Mapa e atalhos de uso

- Clique na miniatura ou em **Ampliar**, acima das ferramentas ou ao lado da recomendação da Jornada. **← Voltar** preserva a edição, a aba e a rolagem. No modo de jogo expandido, o painel visual fica oculto.
- No mapa externo, **P** é o jogador, **D** o cachorro, **C** o cavalo, **G** uma ave, **V** um bovino, **O** um ovino e **B** a cesta. Clique no número de um grupo para alternar entre os animais ou escolha o nome na lista. As casas indicam referências aproximadas de entrada. O mapa é um esquema, sem reprodução do cenário.
- Um relógio e **Última posição** indicam histórico daquele animal, com a hora da observação. O histórico vale para a mesma sessão e o mesmo dia. Abrigo, colo, montaria e eventos substituem o marcador quando detectados. Fim do dia e mau tempo são avisos de risco. Desative-os no fim da lista. Volte à fazenda para renovar a leitura.
- As quatro camadas mostram animais, cultivo, objetos e cesta. Clique no canteiro para saber a cultura, o estágio e a tarefa. A grade de 45 × 25 cobre o terreno externo. A estufa fica de fora.
- **Fazenda → Regar** é uma ação manual que molha canteiros secos em crescimento. Ela exige a sessão Vulkan iniciada pelo Aurora. A aparência do solo pode atualizar ao sair e voltar. **Economia** abre a página da Jornada com saldos e reservas.
- Em **Cheats**, combine a categoria e o teclado virtual com **★ Favoritos**. **Limpar** desfaz os filtros. Clique na linha para abrir a ficha. **★ Favoritar** guarda a ficha. Consulte os efeitos em andamento em **Efeitos**.

### Planejamento agrícola

Abra **Fazenda → Planejar** no exterior em partida solo. Compare as seis estratégias e escolha uma para editar. Selecione uma célula no mapa, use as setas para ajuste fino e edite canteiros ou passagens. As edições manuais ficam protegidas nos recálculos até **Desproteger**. Acompanhe conflitos de espaço, data e saldo. Para retomar, vincule uma Jornada à partida e clique em **Salvar rascunho**. Os planos ficam em `%LOCALAPPDATA%\RefarmedTools\agricultura`, separados por Jornada e estação.

**Usar na Jornada** publica previsões no assistente adaptativo. A simulação não planta, gasta sementes ou altera o jogo. Use **Retirar previsões da Jornada** para remover as previsões e manter o desenho. Receita e lucro estimados consideram uma semeadura por canteiro, rega diária e as colheitas previstas sem perdas ou replantio. Os preços dependem das opções lidas na conexão. Os planos são sugestões e podem coincidir em condições restritas.

### Referências de interface e do campo

A hierarquia de ações, os fundos escuros e a navegação seguem como referências de projeto o [contraste do Xbox](https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/102), a [combinação de sinais visuais](https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/103) e a [navegação consistente](https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/112). O [critério de tamanho de alvos da WCAG 2.2](https://www.w3.org/WAI/WCAG22/Understanding/target-size-minimum.html) orientou o espaçamento. A interface nativa usa unidades do Windows. A lista por nome oferece alternativa aos marcadores pequenos.

Cruzamos a [lógica do terreno](https://github.com/coalslav/hmbtn-decomp/blob/a2dd23e4554154bb34a4c8a09d1a74b4039028dc/src/overlay/11_GF_FARM/field/field.c#L570) e as [tabelas agrícolas](https://github.com/coalslav/hmbtn-decomp/blob/a2dd23e4554154bb34a4c8a09d1a74b4039028dc/src/main/game/farm_tables.c#L499) com os arquivos locais `runtime/marks.c`, `runtime/dog.c`, `runtime/shipbin.c` e `runtime/hard.c`. O [guia de produção](https://harvestmoonbtn.com.br/guia-de-producao) serve de referência complementar.

### Primeiros passos

Abra **RefarmedCheats.exe** na pasta extraída e carregue a partida usando **Iniciar jogo com o Aurora**. Clique em **Jornada** ou procure a ferramenta em **Todas** e escolha um roteiro ou retome seu histórico. Para ler as etapas sem abrir o jogo, use **Jornada offline** no launcher.

Em **Jornada → Hoje**, use **Mais…** para ver as seções recolhidas. Em **Rotina**, acompanhe o serviço do dia. Em **Pendências**, confira o que pode ser retomado. Só a Jornada adaptativa transfere metas para a agenda. Use uma Jornada por partida. Confira o código de seis caracteres antes de retomar uma delas.

Mantenha todas as DLLs e demais arquivos extraídos junto dos executáveis. Consulte [Jornada e recuperação](JORNADA.md) para configurar o assistente, desfazer a previsão de amanhã e voltar à versão anterior. O arquivo de auditoria `jornada.json` contém spoilers.

## Usar dois monitores

1. No Windows, use **Estender** para ter duas áreas de trabalho distintas. Abra **RefarmedCheats.exe** e selecione **Dois monitores** em **Exibição**.
2. Confira **Jogo em tela cheia** e **Dashboard do Aurora**. Se necessário, escolha primeiro o monitor do jogo e depois o do painel. **Atualizar telas** refaz a detecção. Clique em **Aplicar exibição** ou diretamente em **Iniciar jogo com o Aurora**.
3. Em uma partida, use o mouse na segunda tela. Os atalhos, o teclado e o controle permanecem no jogo. A seleção de valores e a pesquisa usam os botões e o teclado virtual. O painel respeita a área útil do Windows.
4. Abra **Jornada** para escolher o histórico. **Detalhes** abre a próxima tarefa e **Concluir** a marca manualmente. Escolha os moradores em **Aldeões**. Abra um cheat e clique em **★ Favoritar**. Em **Favoritos**, o nome abre a ficha. Use **Ligar** ou **Desligar** para controlar um efeito contínuo.
5. Ao entrar na fazenda ou em uma mina, o Aurora pode abrir o mapa. Se houver uma edição ou consulta em andamento, use **Ver mapa**. Abrir o mapa não ativa o sorteio exato. Uma ferramenta escolhida manualmente permanece até a mudança de área.
6. Para alternar durante a partida, abra **Ajustes → Exibição** e aplique o modo ou clique em **Integrado** no topo do dashboard. Configure **Alternar Integrado e Dois monitores** em **Todas → Teclas de atalho → Atalhos do painel** ou no launcher. Essa ação começa sem tecla atribuída. A combinação padrão Ctrl esquerdo + Shift + I continua reservada para expandir e recolher o jogo no modo Integrado.

**Se o painel desaparecer**, coloque o jogo em foco e confirme que está em tela cheia sem bordas na tela escolhida. Ao desconectar a tela do painel, o Aurora preserva a sessão. Volte a conectar a mesma tela ou escolha Integrado no launcher. Durante a ausência, com o jogo em foco, os atalhos de ação continuam disponíveis. Só o último pedido de navegação fica guardado. Se trocar cabos ou adaptadores e o Windows atribuir novos identificadores, selecione as telas novamente.

**Fechar** encerra o Aurora e deixa o ReFarmed aberto. Ao fechar pelo launcher, pode ser preciso voltar ao jogo para que ele restaure a janela de origem. A importação de perfil e o editor de saves abrem janelas próprias pelo launcher. A seleção de monitores fica em `%LOCALAPPDATA%\RefarmedTools\display.json`.

## Overlay integrado · Aurora

1. Mantenha as pastas do pacote junto de `RefarmedCheats.exe`. Abra esse executável e selecione a pasta do port.
2. Para editar valores ao vivo e usar o mapa exato, escolha Vulkan no ReFarmed e clique em **Iniciar jogo com o Aurora** no complemento. **Conectar ao jogo aberto** não carrega a camada Vulkan em uma sessão já iniciada.
3. Em **Cheats**, filtre por categoria ou use **Teclado de busca**. Abra **Item na mochila 1**, busque por **pizza**, clique no resultado e use **Aplicar agora**. Isso substitui o conteúdo do espaço. Clique em **★ Favoritar** para guardar a ficha. Ao configurar um atalho, o complemento salva o valor escolhido.
4. Em **Mineração**, aguarde a confirmação de um andar intacto. Clique em **Ativar mapa exato nesta visita**. Para encerrar, use **Desligar mapa exato**. Ao desligar, a grade atual permanece até a saída do andar. A escada para descer fica em amarelo e a posição do jogador em verde.
5. Em **Aldeões**, escolha quem acompanhar no rodapé. Em **Presentes**, escolha a pesquisa por personagem ou item. Em **Todas → Teclas de atalho**, revise as teclas e os valores salvos.

O catálogo ao vivo recebeu 71 opções de itens, incluindo 53 pratos de 0xAD a 0xE1, produtos de animais, joias e chá. As opções de geladeira e armário são filtradas por tipo. A lista do editor de saves permanece independente. Referências para os códigos de item incluem [GameShark em português](https://harvestmoonbtn.com.br/codigos-de-gameshark), [identificadores do jogo](https://github.com/coalslav/hmbtn-decomp/blob/main/src/include/items.h) e [tabelas da fazenda](https://github.com/coalslav/hmbtn-decomp/blob/main/src/main/game/farm_tables.c).

O painel integrado usa **Aurora Campo** nos títulos e **Aurora Texto** nos controles, derivadas de [Baloo 2](https://github.com/google/fonts/tree/main/ofl/baloo2) e [Nunito](https://github.com/google/fonts/tree/main/ofl/nunito), respectivamente. Os arquivos ficam em `Fonts` com os créditos e licenças SIL OFL 1.1. Não é necessário instalar fontes no Windows.

## Painel clássico com pausa

1. Abra `RefarmedCheats.exe`.
2. Abra o jogo e entre numa partida. Com a janela principal do jogo em foco, pressione **Ctrl esquerdo + M**.
3. Use os atalhos de **Início**, abra o **Catálogo** ou digite na busca. A ficha mostra o valor atual, o editor e o motivo de eventual indisponibilidade. Use **Adicionar aos favoritos** para fixar um cheat na aba Início.
4. Confirme uma edição pontual com **Aplicar** ou abra um dos sete efeitos na aba **Efeitos**. Os efeitos contínuos entram em vigor ao retomar a partida. Quando uma edição conflitar com um efeito ligado, use **Desligar e aplicar** para encerrar o efeito e gravar o valor escolhido.
5. Pressione **Ctrl esquerdo + M** ou **Esc** para fechar. Se o painel F7 já estava pausado antes do atalho, feche-o com **F7** quando quiser retomar.

O painel abre na lateral direita, inclusive em tela cheia sem bordas. Use **Ctrl+F** para focar a busca, **↓** para entrar nos resultados e **Enter** para abrir a ficha selecionada. Em telas menores, role a ficha para alcançar todos os controles. Os favoritos são salvos em `%LOCALAPPDATA%\RefarmedTools\ui-settings.json`.

Em tela cheia, abrir o painel mantém o foco do jogo. Clique na busca ou no controle que deseja usar. **Esc** fecha o painel ao soltar a tecla. Se um seletor estiver aberto, o primeiro **Esc** fecha o seletor. **Alt+Tab** oculta o painel enquanto outro aplicativo estiver em foco. Ao voltar ao mesmo jogo, o painel reaparece se a pausa ainda estiver ativa.

Se o F7 aparecer mas o painel de cheats ficar invisível com Vulkan, salve e feche o jogo. Na janela do complemento, clique em **Iniciar jogo com o Aurora**. O botão mantém a configuração do ReFarmed e usa a opção de apresentação por cópia do Vulkan apenas para essa execução.

A aba **Guia** tem estratégias, dicas, falhas, mitos e exemplos de presentes pesquisáveis por personagem ou item. Cheats relacionados oferecem um atalho para a ficha correspondente. Em **Configurar atalhos…**, na janela do complemento, você pode trocar as teclas do painel e do minimapa ou definir atalhos para Presentes e Estratégias. A consulta usa a pausa do painel. [Relatório da revisão](revisao-guia.md)

O mesmo arquivo guarda os ajustes dos efeitos e da mina. Ao reiniciar o complemento ou carregar uma partida, os efeitos começam desligados. Desligar um efeito contínuo mantém o valor que já estiver na partida. No relógio, travar em 05:59 se encerra se a passagem para as 06:00 já tiver iniciado um novo dia.

O painel clássico usa a pausa do F7. Se ela estiver desligada, ative a opção de pausar no próprio F7. Os perfis incluídos são para executáveis Windows x64 das builds `d5d09827`, `74b2b49b`, `82798c7f`, `eddc19d6`, `546c8427` e `ac93bee1`. Use o modo solo nas cinco builds mais novas enquanto o co-op local aguarda validação. O perfil legado inclui suporte a co-op local. A demonstração da tela inicial e a reprodução de gravações ficam bloqueadas. As alterações de inventário são para o jogador 1.

- Em **Cargas e sementes**, escolha o espaço que contém o item. **Regador sempre cheio** reabastece os regadores na mão e na mochila do jogador 1 enquanto o efeito estiver ligado.
- Na área externa da fazenda, abra **Fazenda → Regar plantações externas**. O painel mostra quantos canteiros secos podem ser regados. Clique em **Regar canteiros** para aplicar uma vez. O painel confirma a quantidade na hora. A terra pode aparecer molhada ao sair e voltar à fazenda.
- Na categoria **Armazenamento**, abra **Caixa de ferramentas**, **Armário** ou **Geladeira**. Selecione a caixa quando houver e escolha o espaço a editar. A geladeira e os utensílios exigem a cozinha. **Construções e cozinha** também permite concluir as expansões da casa, celeiro e galinheiro e construir a estufa. Depois da alteração, mude de área para recarregar o mapa.
- Altere **Gastos da estação** em **Fazenda e produção**, ative **Mystic Berry** em **Jogador** e ajuste a hora no formato de 24 horas em **Calendário e clima**. Ajustar o relógio não executa os eventos do intervalo pulado.
- Na **mina de inverno**, abra **Mineração**, selecione mystrile, oricalco e/ou adamantita e escolha do primeiro ao último andar afetado. **Ligado** aplica a escolha à visita atual. Trocar de andar mantém o cheat, e voltar à mina exige ligá-lo novamente. **Desligado** restaura as chances originais para as próximas escavações. Os itens já coletados ficam com você.
- O **HUD da mina** mostra o andar. Na mina de inverno, informa também o estado dos minérios extras. Use **Mostrar HUD nas minas** na janela principal para ocultá-lo. Ao abrir o painel dentro da mina de inverno, há um atalho para a ficha de mineração em **Início**.
- Na **Mina da Cachoeira** ou na **Mina de Inverno**, use **Ctrl esquerdo + Shift + M** para mostrar ou esconder o minimapa no canto inferior esquerdo. A partida segue rodando e os cliques passam para o jogo. No modo informativo, o mapa mostra sua posição, onde vale tentar, os buracos já cavados e as escadas descobertas. O sorteio acontece no momento da escavação. O mapa acompanha a descida, some ao trocar de janela ou abrir o painel e começa oculto a cada visita. Na Mina de Inverno, a consulta informativa usa somente leitura. O sorteio exato e os minérios extras são opções separadas.
- Para usar o **mapa exato** no painel integrado, inicie o ReFarmed com **Iniciar jogo com o Aurora** em Vulkan. Em uma partida solo, entre na mina e abra **Mineração**. Antes de cavar, use **Ativar mapa exato nesta visita**. Espere a confirmação da grade. Ao desativar, a grade atual permanece até sair do andar ou descer. No próximo andar o jogo volta ao sorteio original.
- Em **Festivais**, aplique o cheat de natação durante a corrida, antes que alguém termine. No sumô, aplique o cheat durante cada rodada que quiser vencer. Feche o painel para que o próprio minijogo registre o resultado.

Se a gravação estiver ligada, o replay pode divergir. O port grava os comandos da partida, mas não as alterações do complemento. Para guardar os efeitos na partida, use o diário do jogo.

### Após atualizar o ReFarmed

1. Abra o complemento e clique em **Revalidar instalação**. A janela mostra o executável verificado, a build, o resultado e o horário da última checagem.
2. Se faltar um perfil, use **Copiar diagnóstico** para obter a build, o SHA-256 e o resultado. Use **Importar perfil…** para selecionar um JSON revisado para esse executável. A verificação e a instalação do perfil funcionam offline. O complemento guarda perfis aceitos em `%LOCALAPPDATA%\RefarmedTools\profiles`.
3. Reabra a partida se ela ainda estava usando o executável anterior. Volte ao jogo e use **Ctrl esquerdo + M**.

Enquanto uma build nova aguarda perfil, o F5 do próprio ReFarmed continua oferecendo os cheats nativos. Os arquivos do jogo e a instalação permanecem intactos durante a importação.

**Mapa exato da Mina de Inverno.** Em um andar intacto da visita, use os mesmos controles do mapa exato da Cachoeira. O sorteio usa a tabela original de cada andar. Desligue o cheat de minérios extras antes de ativar o mapa. Ao desativar o mapa, a grade atual continua valendo até a saída do andar, e o próximo volta a usar o sorteio do jogo.

**Compatibilidade do mapa exato.** A camada Vulkan é carregada na inicialização pelo complemento. O modo exato está habilitado nas builds `eddc19d6`, `546c8427` e `ac93bee1` com o SHA-256 correspondente ao perfil. O minimapa informativo continua disponível nas demais builds com perfil compatível. Mantenha a pasta `MineExactLayer` ao lado de `RefarmedCheats.exe`.

Para revisar um perfil futuro, use os JSONs em `compatibility` como referência. Identifique a build pelo marcador `HMBTN-BUILD` do executável e calcule o SHA-256 do arquivo exato. Comprove o deslocamento de `Config.input_script` e confirme os campos de pausa e os guardas de modo de jogo no binário e na sessão. O esquema atual aceita o layout `slus-01115-refarmed-v1`. Mudanças nesse layout ou a remoção dos símbolos COFF exigem revisão do complemento antes de habilitar alterações. Marque `localCoopValidated` somente após testar uma sessão local. Os efeitos contínuos e a mineração por visita exigem que o complemento reconheça os dados consultados por `savestate_status`. Se o indicador estiver indisponível, as edições pontuais compatíveis continuam acessíveis.

## Editor de saves

Abra `RefarmedSaveEditor.exe`, selecione um cartão e um diário e aplique as alterações. O aplicativo procura os cartões em `saves` e aceita imagens de cartão PlayStation `.mcd` compatíveis. Use **Salvar cópia** para exportar. Com o jogo fechado, **Substituir cartão original** atualiza o cartão e guarda uma cópia de recuperação em `%LOCALAPPDATA%\RefarmedTools\backups`.

Espaços além da capacidade da mochila e animais ausentes ficam indisponíveis. Efeitos de sessão, como congelar o relógio, pertencem ao complemento ao vivo.

## Overlay de aldeões e plantações

- **Ctrl esquerdo + Shift + L** abre a busca por aldeão. A partida pausa enquanto você digita. Escolha um nome com Enter ou clique em **Acompanhar**. O jogo retoma e o cartão continua visível. Esc cancela a busca e a pausa que o próprio overlay abriu.
- **Ctrl esquerdo + L** mostra ou oculta o cartão. Ele indica **Observado agora** quando a leitura confirma presença na área atual. Em outras áreas, **Previsto pela rotina** identifica a agenda como fonte. Horários sem cobertura e dias de festival sem regra individual aparecem como **Local desconhecido**. Consulte [Aldeões](https://harvestmoonbtn.com.br/aldeoes), [Garotas](https://harvestmoonbtn.com.br/garotas) e [Festivais](https://harvestmoonbtn.com.br/festivais).
- **Ctrl esquerdo + Shift + F** mostra ou oculta a grade quando você está do lado de fora na fazenda. A grade usa a ordem dos canteiros do jogo e mostra os totais de rega e colheita. Os símbolos distinguem os estados mesmo sem depender das cores. Os controles continuam no jogo.
- Você pode mudar os atalhos em **Configurar atalhos…**. **Abrir Guia** na janela do complemento permite a consulta independente da versão do jogo. Para Vulkan em tela cheia, se necessário, abra **Iniciar jogo com o Aurora**.
- O perfil da build `eddc19d6` inclui o layout `outdoor-v1`. Builds futuras precisam de um perfil correspondente ao executável e revisão dos campos de atores, calendário, área e plantações antes de indicar esse layout. O overlay não edita a RAM dos aldeões ou da fazenda, nem grava saves.

## Compilação e testes

A publicação do complemento inclui a DLL x64 do modo exato. Use `-MineLayerCompiler` em `publish.ps1` para indicar o Clang Windows x64, acompanhado do toolchain MinGW, se ele estiver fora do `PATH`. No projeto independente, informe os cabeçalhos Vulkan pelo parâmetro -VulkanHeaders. A compilação usa esses cabeçalhos e gera um pacote separado do ReFarmed.

Os aplicativos usam o SDK .NET 10. A partir desta pasta, execute `./publish.ps1` para gerar o ZIP Windows x64 em `dist` na raiz do repositório. Execute `dotnet run --project Checks` para verificar o catálogo, a integridade do diário, as escritas em RAM simulada, a busca, os favoritos e o posicionamento do painel.

Para conferir um executável que tenha perfil incorporado, execute `dotnet run --project Checks -- --verify-port "C:\pasta\HarvestMoonBTN.exe"`. Esse teste também verifica a importação de um perfil novo a partir de uma cópia de teste, sem executar a cópia modificada. O comando `--probe-port "C:\pasta\HarvestMoonBTN.exe" PID` lê o estado de uma instância aberta usando acesso somente leitura.

Na build `74b2b49b`, foi verificado o atalho em uma partida solo, a edição de dinheiro e stamina, o efeito contínuo de stamina e a retomada da pausa. Os testes de escrita usaram um cartão separado. Também foi verificado o bloqueio de replay, da demonstração inicial e do co-op local ainda em validação.

Os efeitos do catálogo têm como referência os [Códigos de GameShark do Harvest Moon BTN](https://harvestmoonbtn.com.br/codigos-de-gameshark). O formato dos diários segue as rotinas SLUS-01115 do módulo `saveload` e o [formato de cartões PlayStation](https://psx-spx.consoledev.net/dev/ps1/sio/controllersandmemorycards/memory-card-data-format/).
# Janela integrada

A edição integrada reúne o jogo e a central de controle no monitor, preservando a proporção configurada no launcher oficial. O jogo continua em sua própria janela SDL, posicionada no espaço reservado pela moldura. As ferramentas ficam fora da área de jogo.

No modo integrado, a interface ocupa a área útil informada pelo Windows para o monitor do jogo, respeitando a barra de tarefas e outras áreas reservadas. O modo expandido continua usando a tela cheia do ReFarmed.

1. Extraia o pacote completo em uma pasta própria, incluindo `OverlayAssets` e `MineExactLayer`.
2. Configure gráficos, controles e proporção no launcher oficial. Para todos os recursos ao vivo, selecione Vulkan.
3. Abra `RefarmedCheats.exe`, escolha a pasta do ReFarmed e use o botão para iniciar o jogo com o complemento.
4. No painel, clique em **Todas** para acessar as ferramentas que não aparecem na barra. Os controles do painel usam mouse, seletores e teclados virtuais.
5. Use **Expandir jogo** ou `Ctrl esquerdo + Shift + I` para alternar entre a janela integrada e o jogo expandido. Os atalhos de efeitos e valores salvos continuam disponíveis com o jogo em foco.
6. Para configurar um atalho direto, abra o cheat, defina seu valor e escolha a combinação na própria ficha. Em **Todas → Teclas de atalho**, revise as combinações e altere os atalhos gerais.

Na aba **Cheats**, clique diretamente em um resultado para abrir sua ficha de edição. **‹ Voltar** mantém a busca anterior. Use **★ Favoritar** para incluir o cheat em seus favoritos, com acesso à mesma ficha a partir da aba Início.

Use **Todas as categorias ▾** para filtrar o catálogo por categoria. O filtro pode ser combinado com a busca por texto e é mantido ao voltar de uma ficha. O seletor de horário usa horas e minutos, com AM/PM ou formato de 24 horas conforme a configuração do jogo.

### Acompanhamento de aldeões no modo integrado

Abra **Aldeões** pelo painel lateral, pelo botão **Acompanhar aldeões** abaixo do jogo ou por `Ctrl esquerdo + Shift + L`. Clique nos personagens que deseja acompanhar. Os cartões permanecem abaixo da janela do jogo quando você navega por outras ferramentas. Use a rolagem horizontal para acessar todos os cartões e o botão × de cada cartão para remover o personagem.

A faixa de aldeões usa um rodapé de altura fixa. Adicionar, remover ou ocultar aldeões mantém o mesmo tamanho e posição da janela do jogo. Os indicadores da partida ficam na aba Início.

`Ctrl esquerdo + L` alterna a faixa de aldeões sem perder as escolhas. O modo expandido oculta a faixa. Ao retornar ao integrado, os cartões são restaurados. Cada localização distingue presença observada, previsão da rotina e dados indisponíveis. A seleção permanece durante a sessão do complemento.

Ao fechar a central, os efeitos são desativados e a janela do jogo é restaurada. Salve a partida normalmente pelo próprio jogo.

O botão **Conectar ao jogo aberto** permite usar a interface mesmo se o jogo já estiver em execução. As escritas transacionais ao vivo e o mapa exato exigem que a camada Vulkan seja carregada na inicialização, pelo complemento, e uma build validada. Uma build desconhecida mantém a interface e os guias disponíveis, com os comandos incompatíveis desabilitados. Use a importação guiada de perfis quando necessário.

As atualizações do complemento são distribuídas separadamente. Não é necessário substituir o executável, configurar DLLs dentro da instalação do port ou mover os saves. A aparência usa os assets fornecidos em `overlay/HMBTN_ReFarmed_WPF_Assets`. Os retratos adicionais em `overlay/portraits` ainda precisam de associação segura entre personagem e arquivo e não integram esta distribuição.
