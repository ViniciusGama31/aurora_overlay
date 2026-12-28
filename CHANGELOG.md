# Histórico de versões

Os números seguem o formato maior.menor.correção. As versões de desenvolvimento anteriores à publicação no GitHub são identificadas separadamente.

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
