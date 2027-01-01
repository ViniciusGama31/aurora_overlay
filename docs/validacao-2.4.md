# Aurora 2.4 · Cobertura e limites da interface

[Manual da versão](manual/interface.md) · [Comandos para testar](testes.md) · [Cenários visuais](../extras/refarmed-tools/InterfaceChecks/README.md)

O Aurora separa a configuração da interface dos comandos do jogo. Mover um bloco, revisitar uma busca ou carregar um perfil deve mudar a apresentação sem reaplicar ações. O conjunto de testes abaixo verifica essa separação.

## O que pode ser reproduzido sem o ReFarmed

| Componente | Verificações | Comportamento esperado |
| --- | --- | --- |
| Preferências | Vínculo e separação das telas, modelos da 2.3, nomes com acentos, perfis com e sem tema, gravação concorrente e arquivo truncado | A migração preserva a versão anterior. Uma gravação concorrente exige recarregar a configuração. |
| Blocos | Grade, posições livres, tamanho mínimo, colisões, abas, ocultação e herança por local | O bloco oculto não recebe cliques e a posição da janela do jogo permanece intacta. |
| Rotas e ações | Busca, histórico, favoritos, retorno da ficha, atalhos, cancelamento e troca de sessão | Consultar uma ficha não executa um cheat. Uma ação obsoleta não pode recuperar um efeito. |
| Jornada | Tarefas recalculadas, confirmação manual, nova leitura e encerramento | A linha reaproveitada confirma a tarefa atual. Controles que ficaram para trás perdem a capacidade de concluir tarefas. |
| Interface | Três temas, três estilos de navegação e quatro tamanhos de área útil | A matriz WPF produz 36 combinações e uma série de imagens de casos especiais, sem disparar comandos de partida. |
| Publicação | Arquivos exigidos, fontes, licenças, guia rápido e conteúdo do ZIP | Ficam de fora arquivos do jogo, preferências do jogador, históricos e arquivos de teste. |

O [roteiro de navegação](../extras/refarmed-tools/InterfaceChecks/Navigation/README.md) explica como executar os cenários WPF com armazenamento temporário. Os testes sintéticos não exigem uma cópia do jogo.

## O que depende de uma partida de teste

O alvo de integração é o ReFarmed 1.22 para Windows x64, em modo solo, com Vulkan e perfil compatível. Verifique a disponibilidade indicada na Central para a sua versão. Ao conectar depois de iniciar o jogo, alguns comandos podem ficar indisponíveis.

- **Foco e entrada.** Mantenha uma direção pressionada e arraste uma miniatura no editor. Repita com teclado e controle. Confira o movimento no jogo e se a pausa continua inativa. O painel clássico tem uma pausa intencional.
- **Telas.** Alterne entre integrado, expandido e segundo monitor. Confira a barra de tarefas e o retorno do formulário de edição. Teste a perda da tela secundária e a reconexão.
- **Fazenda e vila.** Confira acesso restrito, previsão de rotina e posição desatualizada. Compare os canteiros secos antes e depois da rega em uma partida de teste. Um recálculo agrícola deve manter as edições protegidas.
- **Minas.** Em cada mina, confirme a escada e pelo menos um achado do andar intacto. Solicite o desligamento. O mapa já confirmado continua válido até descer ou sair. A escavação do próximo andar deve usar o sorteio do jogo.
- **Histórico.** Recarregue uma partida anterior e revise o que foi detectado. Confirme a separação entre histórico da Jornada e perfil visual.

## Limites da validação

O arraste com movimento do personagem foi conferido com teclado e controle no monitor secundário vertical. A simulação de indisponibilidade de tela e as variações de área lógica não cobrem todas as combinações de desconexão física, DPI, escalas e drivers. A medição de uma janela WPF fora da tela mede o processamento da interface. O impacto gráfico durante a partida depende de uma medição separada com o jogo visível.

O monitoramento de leitura não comprova a disponibilidade de todos os eventos, rotinas e interiores. Use o horário e a origem exibidos no cartão. Ao relatar uma divergência, indique a versão do Aurora, a versão do port, a área, o horário do jogo, o tema e o modo de exibição. Oculte nomes e caminhos pessoais de capturas públicas.
