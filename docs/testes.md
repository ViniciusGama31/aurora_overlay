# Testes e limites de validação

[Projeto](../README.md) · [Arquitetura](arquitetura.md) · [Testes por funcionalidade](guia-do-codigo.md#navegação-por-tarefa) · [Preparar o ambiente](../CONTRIBUTING.md)

## Caminho reproduzível sem o jogo

Na raiz do repositório, em Windows x64 com .NET 10, execute

```powershell
dotnet build Aurora.slnx -c Release
dotnet run --project extras/refarmed-tools/Checks/Checks.csproj -c Release --no-build
```

Para verificar a interface modular da versão 2.4, acrescente os comandos abaixo na mesma sessão.

```powershell
dotnet run --project extras/refarmed-tools/InterfaceChecks -c Release --no-build
pwsh -NoProfile -File extras/refarmed-tools/InterfaceChecks/Navigation/run.ps1
```

A matriz WPF combina três temas, três menus e quatro tamanhos de área útil. O roteiro de navegação usa uma cópia isolada e verifica, entre outros casos, o retorno da busca, o cancelamento do editor e a ausência de comandos de jogo durante consultas. Esses testes não medem o movimento com controle físico. Consulte o [escopo da validação da versão 2.4](validacao-2.4.md) para conferir a cobertura e as limitações.

O segundo comando da primeira etapa executa a suíte de console. Uma falha encerra o processo com erro. O fluxo [ci.yml](../.github/workflows/ci.yml) também compila a camada nativa e executa a publicação. Nenhum teste de CI necessita do jogo ou de um cartão real.

| Área | Cobertura automatizada da versão 2.3.0 | O que continua dependendo do jogo |
|---|---|---|
| Fazenda | 67 verificações e 7.200 atualizações sintéticas com 32 animais e 1.200 grades | Posições próximas às portas, clima, eventos e transporte de animais |
| Planejamento | 59 verificações, incluindo áreas protegidas, estimativas e edição | Comparar os valores com uma estação real, incluindo perdas e replantio |
| Personalização | Cinco modelos, reordenação, ocultação, cópia, sincronização, dados inválidos e recuperação | Navegação com atalhos e foco em duas telas |
| Jornada fiel | 690 datas, 515 com ações específicas, 140 com rotina sem ações específicas, 21 com notas isoladas e 14 vazias. Troca de roteiro, revisão, falha de gravação e balanços | Conferir evidências condicionais, interação e restauração na partida |
| Jornada adaptativa | 690 datas nos quatro roteiros e 518 com etapas específicas | Oportunidades, mudanças de rotina e escolhas de história |
| Telas | Destinos, desconexão simulada e configuração | Foco com teclado e controle físico, escala, monitores reposicionados e cabo desconectado |
| Saves e catálogo | Cartão sintético, preservação de diários, campos, filtros e efeitos | Compatibilidade de diários de outras versões |
| Minas | Geração de grades, restrições e transições de estado | Confirmar no renderizador as células entregues e a troca de andar |
| Distribuição | Arquivos essenciais, SHA-256, avisos de runtime e ausência de saves | Validação em máquinas com outras GPUs e versões do Windows |

O volume de atualizações sintéticas mede o núcleo de leitura. Ele não representa FPS, latência gráfica ou tempo de resposta do WPF.

## Diagnóstico opcional do executável

Use apenas o executável da sua própria instalação. Substitua o caminho de exemplo.

```powershell
dotnet run --project extras/refarmed-tools/Checks/Checks.csproj -c Release -- --verify-port "C:\Jogos\ReFarmed\HarvestMoonBTN.exe"
```

O diagnóstico inspeciona a identidade, verifica a capacidade do perfil e exercita cenários em cópias temporárias. Na referência **1.22 PT-BR ac93bee1**, o diagnóstico local confirmou Jornada, mapa da fazenda, comandos e os pontos de integração das duas minas. O hash do executável permaneceu o mesmo.

Não execute operações de exercício ou escrita em uma partida pessoal. Se for preciso reproduzir um problema no jogo, trabalhe em uma instalação isolada com um cartão de teste.

## Roteiro de aceitação manual

1. Abra uma Jornada 2.2 de teste. Selecione Adaptativa e Fiel no mesmo dia. Confirme o plantio do Normal e confira a mesma marca ao voltar. Uma tarefa de hoje não deve concluir outra do dia seguinte.
2. No segundo dia do Ultimate, confira a galinha e as três rações separadamente. Na virada de outono para inverno, verifique o balanço, carregue um estado anterior e revise as marcações.
3. Teste Essencial no integrado e Completo no segundo monitor. Oculte a aba ativa, recupere-a por Mais, cancele uma mudança e reinicie depois de aplicar outra. Confira a cópia, a sincronização e o retorno às configurações independentes.
4. Mantenha uma direção pressionada enquanto interage com o painel. Teste teclado e controle físico, mudança de área, desconexão e retorno do monitor, escalas de 100% e 125% e restauração da janela ao fechar.

### Demais funcionalidades

- [ ] Abrir o launcher sem o jogo e ler o Guia e o roteiro offline.
- [ ] Carregar uma partida solo e comparar hora, dinheiro, energia e fadiga.
- [ ] Manter o personagem em movimento ao alternar abas e testar o atalho de expansão.
- [ ] Alternar entre Integrado e Dois monitores. Desconectar a tela do painel e restaurá-la.
- [ ] Acompanhar uma pessoa que sai de uma área pública para uma área privada e verificar origem e acesso.
- [ ] Observar um canteiro seco, outro maduro e um animal. Conferir o mapa ao entrar e sair da fazenda.
- [ ] Proteger uma área editada, recalcular, publicar um plano e depois retirar as previsões.
- [ ] Em cada mina, ativar o mapa exato em um andar intacto, conferir um achado e a escada, desligar e descer ao próximo andar.
- [ ] Carregar um estado anterior, revisar a Jornada e conferir se os efeitos contínuos voltaram desligados.
- [ ] Editar um cartão sintético e conferir a cópia exportada antes de testar a recuperação.

A lista orienta a validação de cada versão. Os registros anteriores da RC2 incluem amostras de rega e das duas minas em cópias de teste. Não inferimos deles a validação de todas as combinações nem de cada uma das 265 fichas.
