# Ensaio visual do Aurora

Execute o comando abaixo na raiz do repositório, em uma sessão gráfica do Windows x64 com o SDK do .NET 10.

```powershell
dotnet run --project extras/refarmed-tools/InterfaceChecks -c Release
```

As imagens são gravadas em `scratch/refarmed-tools/ui/renders`. Para escolher outra pasta local, acrescente `-- "caminho da pasta"` ao comando. Uma nova execução atualiza os arquivos de mesmo nome. A suíte retorna um código diferente de zero se uma asserção falhar.

## O que o ensaio exercita

- A janela WPF integrada é aberta fora da tela, com ativação desabilitada. A pasta temporária de preferências é exclusiva deste processo.
- O seletor de modo da Jornada é o mesmo usado na partida. Tarefas, dados de moradores, efeitos e favoritos são exemplos sintéticos. As ações apontam para um contador de comandos inesperados.
- As 36 combinações cruzam os três temas e os três menus com quatro tamanhos lógicos. O ensaio confere o acesso a **Todas**, o indicador de efeitos, a área de jogo e o ponto central clicável da primeira tarefa de exemplo.
- As demais capturas cobrem os editores de blocos e aparência, abas, alto contraste, locais longos, carregamento, informação indisponível e estado vazio.
- O teste de blocos fornece coordenadas à mesma lógica usada pelo mouse. Exercita movimento, redimensionamento, cancelamento, desfazer e agrupamento. Ao voltar à aba da ferramenta, verifica a posição da rolagem.
- O teste das preferências usa um arquivo antigo sintético para conferir a navegação com todos os destinos ocultos.

A suíte também verifica a primeira tarefa do dia com o tema Madeira clássica e a grade em 1024 × 768 e 819 × 768. O log mostra o tamanho solicitado e a área real da janela, pois o Windows pode limitar a área em um monitor virtual menor.

## Limites

As dimensões 1366 × 720, 1092 × 576, 1024 × 1232 e 819 × 985 representam áreas úteis em unidades lógicas. A renderização por software fora da tela não mede o custo gráfico de jogar. Confirme em monitores físicos o DPI, a alternância de telas, o foco do ReFarmed, a captura e perda do mouse, o teclado e o controle. Examine também as capturas para detectar cortes e problemas de legibilidade. A suíte não abre a instalação do jogo.

Os testes de geometria e persistência do núcleo continuam em `Checks` e podem ser executados separadamente.
