# Segurança e privacidade

## Relatar um problema

Se o problema envolver execução de código, um arquivo malicioso, exposição de informações privadas ou uma escrita inesperada fora do jogo selecionado, use [a comunicação privada de vulnerabilidades](https://github.com/ViniciusGama31/aurora_overlay/security/advisories/new). Se a opção estiver indisponível, abra uma issue apenas com o pedido de um canal de contato privado. Não publique detalhes que permitam explorar o problema.

Informe versão, origem do pacote, identificação curta da build, impacto observado e um exemplo mínimo com dados fictícios. Não anexe saves, conteúdo da memória, arquivos do jogo ou históricos pessoais. A análise de correções prioriza a versão 2.2.x.

## Uso local

O Aurora lê dados da partida. Efeitos contínuos e comandos podem alterar a memória do jogo. A camada Vulkan é carregada no processo iniciado pelo launcher para executar funções compatíveis. O editor pode substituir um cartão mediante confirmação explícita.

- Baixe a distribuição pela página de releases e compare o SHA-256. O checksum verifica os bytes baixados e não substitui a verificação da origem.
- Use uma cópia do cartão para testes. Salvar a partida com uma alteração aplicada pode persistir seus efeitos.
- Mantenha desabilitados comandos sem perfil validado. Importe perfis apenas de fontes que você conhece.
- Antes de compartilhar uma captura ou diagnóstico, remova nomes de usuário, pastas pessoais, informações do diário e outros dados privados.
