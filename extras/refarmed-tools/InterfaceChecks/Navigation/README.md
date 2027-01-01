# Ensaio de navegação do Aurora

No Windows, com PowerShell 7 e o SDK do .NET 10, execute a partir da raiz do repositório.

```powershell
pwsh -NoProfile -File ./extras/refarmed-tools/InterfaceChecks/Navigation/run.ps1
```

O script prepara uma cópia de teste do Aurora em `scratch/refarmed-tools/ui/navigation`. Redireciona as preferências para uma pasta nova e compila a cópia com o ponto de entrada de `Navigation.cs.txt`. O sufixo `.txt` mantém o ensaio fora dos executáveis distribuídos e da matriz de capturas. Cada execução produz seu próprio `navigation.log`.

A janela integrada abre fora da tela. O ensaio usa os botões e as listas do WPF para verificar a busca, a consulta de Karen e de seus presentes, o retorno ao ponto de leitura, os favoritos, os efeitos indisponíveis, os atalhos independentes de consulta e execução e o acesso às abas nos dois modos de exibição. Uma divergência encerra o script com erro.

Essas verificações cobrem a interação local sem uma partida. A continuidade dos comandos físicos, o desligamento de efeitos no jogo e a reconexão dos monitores precisam de ensaios próprios.
