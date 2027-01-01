# Histórico de versões

Os números seguem o formato maior.menor.correção. As versões de desenvolvimento anteriores à publicação no GitHub são identificadas separadamente.

## [2.4.0](https://github.com/ViniciusGama31/aurora_overlay/releases/tag/v2.4.0) · Painel modular por local

### Para quem joga

- Personalize a interface na Central ou em **Todas → Personalizar**. Campo leve e a barra compacta são as opções iniciais. Também estão disponíveis Madeira clássica, Foco, menu lateral e grade de ícones.
- Ajuste a aparência do painel ou de cada bloco. Posicione as miniaturas na grade ou no modo livre. Use encaixe automático ou agrupe blocos em abas.
- Salve perfis nomeados com tema opcional. Defina exceções por área do jogo e mantenha organizações independentes ou sincronizadas entre telas.
- Encontre fichas em **Buscar** e **Recentes**. O nome de um favorito abre os detalhes. **Ligar** e **Desligar** controlam o efeito. Há atalhos distintos para abrir uma ficha ou executar uma ação.
- Confira a próxima tarefa em **Jornada → Hoje**, veja a origem da localização dos aldeões e consulte os efeitos ativos no painel.

### Correções e testes

- Corrigida a troca do menu lateral para a grade e o retorno à tela anterior após a edição.
- Ao abrir diretamente em **Personalizar** no segundo monitor, o editor usa o perfil dessa tela.
- A Jornada reutiliza as linhas inalteradas e confere a tarefa atual ao receber um clique.
- A suíte WPF verifica combinações de temas, menus e tamanhos. O ensaio de navegação usa dados isolados. Veja a [cobertura e os limites](https://github.com/ViniciusGama31/aurora_overlay/blob/v2.4.0/docs/validacao-2.4.md).

### Atualização

Extraia o ZIP completo em uma pasta nova, separada do port. Ao salvar a interface, o Aurora usa `interface-v2.json` e preserva `visual-profiles.json` para a 2.3. A referência para partidas solo continua sendo o ReFarmed 1.22 PT-BR, build `ac93bee1`. Confira os recursos disponíveis na Central e consulte o [manual da 2.4.0](https://github.com/ViniciusGama31/aurora_overlay/releases/download/v2.4.0/Manual-Aurora-2.4.0.pdf).

## [2.3.0](https://github.com/ViniciusGama31/aurora_overlay/releases/tag/v2.3.0) · Menus personalizáveis e Jornada fiel

### Para quem joga

- Personalize o painel com os modelos Essencial, Detonado, Relacionamentos, Fazendeiro e Completo. Reordene, oculte e fixe itens em 12 seções. O menu Mais recupera destinos guardados.
- Mantenha uma organização em cada modo de tela, faça uma cópia avulsa ou sincronize os dois. Favoritos e teclas de atalho são independentes da aparência.
- Escolha entre a Jornada adaptativa já conhecida e o modo Fiel ao detonado. Os quatro roteiros têm resumos locais, atividades recorrentes próprias, notas e balanço após o último dia.
- Consulte pendências sem deslocar o calendário fiel. Ao trocar de modo, tarefas equivalentes mantêm as confirmações. Cada detonado guarda suas decisões dentro da Jornada da partida.
- A tela de comparação recupera seus controles após uma interrupção de leitura. O painel descarta confirmações de tarefas antigas quando o dia, o roteiro ou a partida mudam.

### Atualização

Extraia o ZIP completo em uma pasta nova. Não copie arquivos do Aurora para a pasta do port. Históricos antigos começam em Adaptativa. Sem preferências visuais, o painel usa Completo. Antes de retornar a uma versão anterior, preserve uma cópia de `%LOCALAPPDATA%\RefarmedTools` com o Aurora fechado. A 2.2 desconhece os campos adicionados ao histórico na 2.3.

### Cobertura e limites

As 690 datas de Normal, Expert, Master e Ultimate incluem períodos de rotina e datas livres. As fichas são interpretações editoriais em português. Uma etapa prevista pode exigir uma confirmação manual. O roteiro não garante a maturação da safra ou o disparo de eventos no port. A compatibilidade de referência permanece ReFarmed 1.22 PT-BR, build `ac93bee1`, em partida solo.

## [2.2.0](https://github.com/ViniciusGama31/aurora_overlay/releases/tag/v2.2.0)

Primeira distribuição independente no repositório do Aurora, baseada na 2.2 RC2.

### Para quem joga

- Perfil do ReFarmed 1.22 PT-BR (`ac93bee1`) com verificação separada das funções disponíveis.
- Mapa externo com camadas de animais, cultivo, objetos e cesta. A última posição observada inclui horário e expira na mudança de dia ou sessão.
- Planejador agrícola com seis estratégias, edição protegida, comparação, rascunho e publicação de previsões na Jornada.
- Economia com meta financeira, reservas de ingredientes, compromissos de presentes e estimativa de vendas ajustada às opções do port.
- Acompanhamento das opções de dificuldade, velocidade do relógio, devolução de presentes e melhorias do port. Correções de associação dos duendes nos históricos.
- No primeiro uso, o aplicativo dispensa uma pasta de instalação pessoal fixa. Escolha onde está `HarvestMoonBTN.exe`. Uma pasta válida anteriormente selecionada continua salva.

### Para quem desenvolve

- Solução independente para .NET 10 e verificação automática no Windows x64.
- Distribuição com camada Vulkan compilada, avisos de terceiros e arquivo de verificação SHA-256.
- Manual ilustrado da RC2, capítulos para leitura no GitHub e tabelas pesquisáveis.

### Limites conhecidos

A compatibilidade depende do executável. O perfil 1.22 é voltado ao modo solo. A estimativa de localização pode divergir em eventos, o mapa externo é esquemático e as projeções agrícolas dependem de rega e plantio reais. A inclusão de todas as fichas no catálogo não implica validação individual em cada versão do jogo.

## Antes da publicação independente

- **2.1** — dashboard de dois monitores, seleção de telas e retorno ao modo integrado.
- **2.0** — assistente diário, histórico por partida, roteiro adaptativo, eventos e relacionamentos.
- **Protótipos** — painel clássico, editor de diários, atalhos, mapas de mineração e integração com a janela do jogo.
