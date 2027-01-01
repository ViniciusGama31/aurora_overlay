# Aurora 2.4.0 · Interface modular

Na primeira abertura sem preferências anteriores, o Aurora usa o tema **Campo leve** e a **Barra compacta**. A opção **Todas** continua à vista depois de esconder botões. A personalização fica disponível mesmo antes de abrir o jogo, em **Central → Personalizar interface**. Durante a partida, escolha **Todas → Personalizar**.

Na pasta extraída, o arquivo `Guia-Aurora-2.4.pdf` mostra os controles e exemplos de uso em dez páginas. Você também pode abrir o [manual completo em PDF](https://github.com/ViniciusGama31/aurora_overlay/releases/download/v2.4.0/Manual-Aurora-2.4.0.pdf).

## Primeiro uso

1. Extraia o pacote inteiro para uma pasta nova. Abra **RefarmedCheats.exe**. Mantenha a pasta da versão anterior para poder voltar.
2. Selecione o diretório do ReFarmed e confira a compatibilidade. A abertura pelo Aurora com Vulkan dá acesso às ações que exigem confirmação do jogo. Uma conexão posterior pode ter recursos limitados.
3. Escolha o modo integrado ou o segundo monitor. Em **Jornada**, selecione seu histórico. **Adaptativa**, **Fiel ao detonado** e **Trocar detonado** ficam perto da tarefa de Hoje.
4. A tela da partida permanece em sua área durante a edição do painel lateral. No modo expandido os atalhos continuam disponíveis. Ao fechar o Aurora, a janela do jogo é restaurada.

## Onde clicar

| Quero | Caminho |
| --- | --- |
| Consultar a Karen | Abra **Buscar**, digite **Kar** no teclado virtual e escolha a ficha, presentes ou rotina. **Voltar** recupera a consulta. |
| Rever um destino | **Todas → Recentes** abre a ficha com dados atuais. Nenhum valor é reaplicado. |
| Acessar uma ferramenta com um clique | Abra a ferramenta e use **Fixar**. Para mudar a ordem, entre em **Personalizar → Menus e seções**. |
| Guardar um cheat | Abra sua ficha e escolha **★ Favoritar**. O nome em Favoritos abre a ficha. Use o controle **Ligar** ou **Desligar** ao lado para mudar um efeito. |
| Interromper um efeito | Abra **Efeitos** no alto do painel. Confira o estado confirmado. No mapa exato, aguarde a saída do andar para voltar ao sorteio normal. |
| Configurar teclas | Em **Todas → Teclas de atalho**, escolha entre abrir uma tela e executar uma ação. Revise o valor antes de gravar um atalho de execução. |
| Consultar o mapa da fazenda | Clique em **Ampliar**. A consulta preserva o formulário aberto. |

## Personalizar sem perder a organização

**Navegação.** A barra compacta mantém as primeiras ferramentas e o acesso a **Todas**. O menu lateral pode ser recolhido para liberar espaço. A grade exibe ícones com rótulos. Em **Menus e seções**, escolha um modelo como **Essencial** ou **Detonado** e ajuste a ordem. A primeira aba visível abre com o Aurora. As ferramentas ocultadas continuam em **Todas** e deixam de abrir automaticamente.

**Aparência.** Selecione Campo leve, Madeira clássica ou Foco. Ajuste tamanho de letra e espaçamento. Em Foco, expanda a lista para consultar o restante do dia. Abra as opções avançadas para ajustar fonte, peso, cores, contraste, opacidade do fundo, bordas, ícones, sombras, ilustração, textura e movimento. Use **Ajustar um bloco** para fazer uma exceção. **Usar base** remove só a escolha indicada. Use **Aplicar** e depois **Salvar e aplicar**.

**Painel base.** Abra **Editar painel base**. Arraste uma miniatura, mova pelos botões ou ajuste a altura pela borda inferior. Em **Livre** ajuste também a posição horizontal e a largura. A prévia não envia comandos. Quando faltar espaço, confira a proposta de encaixe ou escolha agrupar os blocos em abas. Somente a aba visível recebe cliques. Use **Desfazer** para voltar ao ajuste anterior. Confirme em **Usar no rascunho** e **Salvar e aplicar**.

**Locais.** Em **Ajustes por local**, escolha **Casa**, **Fazenda**, **Galinheiro**, **Celeiro**, **Vila**, **Mina da Cachoeira**, **Mina de Inverno** ou **Outras áreas**. Selecione **Abrir ferramenta**, **Só sugerir**, **Só ajustar blocos** ou **Manter painel base**. As ruas e os interiores reconhecidos da vila formam uma só área.

**Perfis de interface.** Digite um nome pelo teclado virtual, escolha se deseja incluir o tema e use **Salvar como**. Selecione uma organização para atualizá-la, duplicá-la, renomeá-la ou excluí-la. Um perfil sem tema mantém a aparência atual. Volte à tela **Interface** e use **Salvar e aplicar**. As mudanças no espaço de trabalho ficam disponíveis ao reiniciar. Use **Atualizar** para substituir também o modelo salvo. Os históricos da Jornada continuam separados.

**Telas.** Integrado e segundo monitor têm espaços independentes. **Sincronizar telas** faz os dois modos usarem a mesma organização. Ao separar, o modo atual mantém as mudanças e o outro recupera sua organização independente anterior. Copiar importa uma única vez.

## Um mapa maior só na Mina da Cachoeira

1. Acesse **Todas → Personalizar**. Na seção **Ajustes por local**, clique em **Mina da Cachoeira**.
2. Selecione **Só ajustar blocos** para manter a ferramenta que já estava aberta.
3. Escolha **Mapa da mina**. Se estiver oculto, clique em **Mostrar**. Use **Altura +** para aumentar o espaço do mapa. Confira o encaixe na prévia.
4. Clique em **Usar no rascunho** e depois em **Salvar e aplicar**.

A Mina de Inverno continua com suas próprias regras. Para restaurar a composição da Cachoeira, volte aos ajustes dessa área e clique em **Remover ajustes deste local**. Confirme em **Salvar e aplicar**.

O ajuste muda a apresentação do painel. O sorteio exato continua dependendo de ativação manual em cada visita.

## Atualização e recuperação

Os arquivos de interface ficam em `%LOCALAPPDATA%\RefarmedTools`. O Aurora importa a organização de `visual-profiles.json` e usa `interface-v2.json` no próximo salvamento. O arquivo anterior é preservado. Uma cópia íntegra anterior fica em `interface-v2.json.bak` depois de uma nova gravação. Se outro editor tiver salvo alterações, cancele, reabra e revise antes de aplicar novamente. Para voltar à interface antiga, feche o Aurora e abra a pasta da versão 2.3.

A configuração de tela não altera o progresso, o inventário ou o roteiro. Apenas ações de jogo explicitamente solicitadas podem alterar uma partida. Preserve seus backups antes de testar cheats.
