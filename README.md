<p align="center">
  <img src="overlay/HMBTN_ReFarmed_WPF_Assets/icons/navigation/farm_128.png" alt="" width="82">
</p>

<h1 align="center">Aurora · ReFarmed</h1>

<p align="center">
  Um painel para cuidar da fazenda, acompanhar a vila e planejar o dia sem tirar o foco do jogo.
</p>

<p align="center">
  <a href="https://github.com/ViniciusGama31/aurora_overlay/releases/latest"><img alt="Baixar a última versão" src="https://img.shields.io/github/v/release/ViniciusGama31/aurora_overlay?label=vers%C3%A3o&amp;color=29664d"></a>
  <a href="https://github.com/ViniciusGama31/aurora_overlay/actions/workflows/ci.yml"><img alt="Build e testes" src="https://github.com/ViniciusGama31/aurora_overlay/actions/workflows/ci.yml/badge.svg"></a>
  <a href="LICENSE"><img alt="Licença MIT" src="https://img.shields.io/badge/licen%C3%A7a-MIT-29664d"></a>
  <img alt="Windows x64" src="https://img.shields.io/badge/Windows-x64-225d69">
  <img alt="C# e WPF com .NET 10" src="https://img.shields.io/badge/.NET_10-WPF-674661">
</p>

<p align="center">
  <a href="https://github.com/ViniciusGama31/aurora_overlay/releases/latest"><strong>Baixar para Windows</strong></a> ·
  <a href="docs/manual/README.md">Ler o manual</a> ·
  <a href="docs/catalogo.md">Catálogo</a> ·
  <a href="docs/arquitetura.md">Arquitetura</a> ·
  <a href="docs/guia-do-codigo.md">Guia do código</a> ·
  <a href="CONTRIBUTING.md">Contribuir</a>
</p>

**Aurora** é um aplicativo independente para o port nativo [HMBTN ReFarmed](https://github.com/d4rksp4rt4n/HMBTN-ReFarmed) de *Harvest Moon: Back to Nature*. Acompanhe o cachorro no mapa, descubra se uma moradora está em uma sala privada ou veja quais canteiros ainda precisam de água. O painel funciona ao lado do jogo ou em um segundo monitor. O guia também funciona offline.

| Mapa da fazenda | Jornada diária | Planejamento agrícola |
|:---:|:---:|:---:|
| [![Localização dos animais e cuidados pendentes](docs/imagens/mapa.png)](docs/manual/fazenda.md) | [![Tarefas do dia com progresso](docs/imagens/jornada.png)](docs/manual/jornada.md) | [![Comparação de planos de cultivo](docs/imagens/planos.png)](docs/manual/fazenda.md#pagina-33) |

## Começar em cinco minutos

1. Configure o ReFarmed no launcher do port. Para usar comandos ao vivo e mapas exatos, selecione **Vulkan** e encerre o jogo.
2. Baixe o ZIP **Aurora** para **win-x64** em [Releases](https://github.com/ViniciusGama31/aurora_overlay/releases/latest). Extraia tudo para uma pasta separada, de preferência sem acentos. O ZIP inclui o runtime do .NET.
3. Abra `RefarmedCheats.exe`. Em **Escolher pasta do port…**, selecione a pasta que contém `HarvestMoonBTN.exe` e confira a Central de compatibilidade.
4. Selecione **Integrado** ou **Dois monitores**. Clique em **Iniciar jogo com o Aurora** e carregue sua partida solo.
5. Abra **Jornada** e crie um histórico ou retome o código de seis caracteres da partida.

**Já está jogando?** Use **Conectar ao jogo aberto** para consultar as funções compatíveis. A camada Vulkan dos comandos ao vivo precisa ser carregada na inicialização pelo Aurora.

> [!IMPORTANT]
> O jogo é adquirido e instalado separadamente. Use uma cópia do cartão antes de editar valores. Alterações na partida podem ficar registradas ao salvar pelo diário. O editor oferece prévia e exportação de uma cópia antes de substituir o original.

## O que mudou na 2.3

Quer ver só as tarefas do detonado? Abra **Jornada → Hoje**, clique em **Fiel ao detonado** no alto da tela e use **Trocar detonado** para escolher o guia. Se ainda não tiver um histórico, escolha o modo ao criar a Jornada. As atividades atrasadas ficam separadas. Para voltar a receber sugestões conforme a fazenda, selecione **Adaptativa**.

Para reduzir os botões, abra **Ajustes → Personalizar**, escolha **Essencial** ou **Detonado** e clique em **Salvar e aplicar**. A aparência pode ser diferente em cada tela. Trocar de perfil visual preserva a Jornada e os favoritos.

[Guia ilustrado da 2.3](docs/manual/Guia-Aurora-2.3.pdf) · [Personalizar o painel](extras/refarmed-tools/PERSONALIZACAO.md) · [Como os roteiros foram revisados](extras/refarmed-tools/revisao-detonados.md)

## O que o Aurora faz

| Área | Como funciona |
|---|---|
| [Painel e atalhos](docs/manual/primeiros-passos.md) | Nove abas, favoritos, busca e teclado virtual. A janela do jogo mantém o foco durante o uso integrado. |
| [Jornada](docs/manual/jornada.md) | Normal, Expert, Master e Ultimate nos modos Adaptativa e Fiel. Tarefas, agenda, revisão de pendências e controle de spoilers. |
| [Vila e presentes](docs/manual/vila.md) | Local observado ou previsto, alertas de acesso restrito, preferências por pessoa e item e acompanhamento dos corações. |
| [Fazenda](docs/manual/fazenda.md) | Mapa do terreno externo, animais, rega, colheita, seis estratégias de plantio, edição manual protegida e reservas. |
| [Mineração](docs/manual/fazenda.md#pagina-35) | Mapa informativo nas duas minas. O modo exato opcional sorteia uma grade por andar e encerra a ativação ao sair da visita. |
| [Comandos](docs/catalogo.md) | 265 entradas, incluindo sete efeitos contínuos e a ação de rega. Permite associar teclas a valores escolhidos. |
| [Editor de saves](docs/manual/manutencao.md) | `RefarmedSaveEditor.exe` edita 225 fichas em cartões .mcd compatíveis, com prévia e cópia de segurança. |

<details>
<summary>Ver aldeões, mineração e catálogo em funcionamento</summary>

| Aldeões | Mina da Cachoeira | Catálogo |
|:---:|:---:|:---:|
| ![Acompanhamento de aldeões](docs/imagens/aldeoes.png) | ![Mapa informativo da mina](docs/imagens/mina.png) | ![Categorias do painel](docs/imagens/catalogo.png) |

As capturas são de sessões de teste. Clique nas imagens para ampliá-las.
</details>

## Teclas do modo integrado

| Atalho | Ação |
|---|---|
| Ctrl esquerdo + M | Abrir Cheats |
| Ctrl esquerdo + Shift + I | Expandir ou recolher o jogo no Integrado |
| Ctrl esquerdo + Shift + M | Abrir Mineração |
| Ctrl esquerdo + Shift + L | Abrir Aldeões |
| Ctrl esquerdo + L | Mostrar ou ocultar o acompanhamento |
| Ctrl esquerdo + Shift + F | Abrir Fazenda |

Altere as combinações em **Ajustes**. Veja também [o painel clássico com pausa](docs/manual/comandos.md#pagina-16).

## Manual ilustrado

<a href="docs/manual/README.md"><img align="right" width="148" src="docs/manual/paginas/p-01.jpg" alt="Capa do manual"></a>

Leia o [manual por capítulo](docs/manual/README.md) ou baixe o [manual da versão 2.3.0 em PDF](https://github.com/ViniciusGama31/aurora_overlay/releases/download/v2.3.0/Manual-Aurora-2.3.0.pdf). O [guia da 2.3](docs/manual/Guia-Aurora-2.3.pdf) traz os menus e a Jornada atuais. O [manual anterior de 57 páginas](docs/manual/Manual-Aurora-2.2-RC2.pdf) preserva as telas da 2.2 RC2 para consulta.

- [Exemplo de uma visita a Karen](docs/manual/jornada.md#pagina-26)
- [Como desligar o mapa exato](docs/manual/fazenda.md#pagina-36)
- [Restaurar um cartão](docs/manual/manutencao.md#pagina-38)
- [Solução de problemas](docs/manual/manutencao.md#pagina-40)

<br clear="right">

## Engenharia do projeto

O [guia do código](docs/guia-do-codigo.md) liga cada funcionalidade à sua implementação e aos testes relacionados. Para acompanhar um clique da interface até a confirmação no jogo, siga o [exemplo de rega](docs/contratos.md#exemplo-de-rega). Os [contratos de dados](docs/contratos.md) também explicam a integração entre C# e C, os calendários da Jornada e a persistência local.

A solução combina **C# e WPF no .NET 10**, integração com janelas via **Win32**, histórico local em **SQLite** e uma camada nativa em **C17 e Vulkan**. O trabalho de integração abrange três problemas que aparecem durante uma partida real.

- **Foco e múltiplas telas.** O Aurora coordena as janelas do painel e do jogo. Se o segundo monitor desaparecer, o jogo continua em tela cheia.
- **Dados que podem ficar desatualizados.** O mapa identifica a última posição conhecida e a Jornada pede revisão quando um estado carregado invalida parte do progresso.
- **Atualizações do port.** Os perfis vinculam o executável a funções validadas. Em uma build desconhecida, a interface e a consulta ao guia continuam disponíveis enquanto os recursos incompatíveis permanecem bloqueados.

Veja [como os módulos se comunicam](docs/arquitetura.md), [o que é testado](docs/testes.md) e [como compilar](CONTRIBUTING.md). Os testes principais usam dados sintéticos e dispensam o jogo.

## Compatibilidade e colaboração

O alvo da versão **2.3.0** é o **ReFarmed 1.22 PT-BR para Windows x64**, build `ac93bee1`, em modo solo. A Central informa o suporte disponível nos outros perfis. Um executável novo pode exigir revisão de compatibilidade.

Para colaborar, [relate um problema](https://github.com/ViniciusGama31/aurora_overlay/issues/new/choose), envie uma correção ou ajude a conferir as rotinas e tabelas do jogo. Consulte o [guia de contribuição](CONTRIBUTING.md), o [código de conduta](CODE_OF_CONDUCT.md) e a [política de segurança](SECURITY.md).

Desenvolvido por [Vinícius Gama Brasilio](https://github.com/ViniciusGama31). Projeto independente de fãs, sem vínculo oficial com os titulares do jogo ou com a equipe do port. Código original sob [MIT](LICENSE). [Créditos, fontes e demais licenças](THIRD_PARTY_NOTICES.md).
