# Testes e limites de validação

[Projeto](../README.md) · [Arquitetura](arquitetura.md) · [Testes por funcionalidade](guia-do-codigo.md#navegação-por-tarefa) · [Preparar o ambiente](../CONTRIBUTING.md)

## Caminho reproduzível sem o jogo

Na raiz do repositório, em Windows x64 com .NET 10, execute

```powershell
dotnet build Aurora.slnx -c Release
dotnet run --project extras/refarmed-tools/Checks/Checks.csproj -c Release --no-build
```

O segundo comando executa a suíte de console. Uma falha encerra o processo com erro. O fluxo [ci.yml](../.github/workflows/ci.yml) também compila a camada nativa e executa a publicação. Nenhum teste de CI necessita do jogo ou de um cartão real.

| Área | Evidência local da versão 2.2.0 | O que continua dependendo do jogo |
|---|---|---|
| Fazenda | 67 verificações e 7.200 atualizações sintéticas com 32 animais e 1.200 grades | Posições próximas às portas, clima, eventos e transporte de animais |
| Planejamento | 59 verificações, incluindo áreas protegidas, estimativas e edição | Comparar os valores com uma estação real, incluindo perdas e replantio |
| Jornada | 690 datas nos quatro roteiros e 518 com etapas específicas | Oportunidades, mudanças de rotina e escolhas de história |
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
