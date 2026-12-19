# Registro de validação

## Retomada em 19/12/2026

Build Release sem avisos ou erros, 10/10 testes do núcleo e 13/13 de integração em duas execuções independentes. O relatório atualizado fica em artifacts/selftest-results.json. A extensão MV3 de teste executou na primeira conta e seu marcador permaneceu ausente nas outras três após recarga. O coletor passou a interromper o ensaio se perder o WebView2 ou detectar uma lacuna prolongada.

O usuário realizou os logins manualmente. O log de 18/12 confirma handshakes nas quatro contas entre 22h42 e 22h45. Às 22h52 os quatro controles fecharam. Após a reabertura às 22h53, o segundo CSV registrou um único processo até 22h59. Nenhum dos dois ensaios comprova 24 horas de operação.

Os dois erros das 22h46 registravam somente InvalidDataException. A ativação individual podia salvar uma preferência inválida antes de conferir a pasta. O fluxo corrigido verifica a pasta antes da alteração e registra o motivo da recusa. O teste adicional cobre a preferência no banco e o teste MV3 verifica também os outros três perfis.

## Fases

1. Pesquisa/arquitetura: seis repositórios consultados, revisões fixadas em REFERENCIAS.md; um snapshot continha só README. Código novo.
2. MVP: perfis independentes, inicialização uma/quatro contas, cookies/localStorage e persistência entre processos verificados em fixture local.
3. Segundo plano: minimizar/X preservaram controles; retomada testada; queda real do renderizador via CDP Page.crash na fixture recuperada. Nunca executado contra conta real.
4. Otimização: intervalos/perfis, CPU/RAM reais e heurística testados; runner de 12 cenários sintéticos. Atividade de jogo não validada.
5. Interface: seis layouts preservaram identidades de WebViews; grade e dashboard foram renderizados pelo WPF, inspecionados e tiveram contraste corrigido. Imagens em `artifacts/validation/ui-shell.png` e `ui-dashboard.png`. Essas capturas da árvore visual não capturam superfícies HWND do WebView2. Controle nativo de inspeção visual indisponível nesta sessão (pipe ausente).
6. Extensões: MV3 local de teste carregou e executou. /hunt real pendente por necessidade de cópia autorizada e conta autenticada.
7. Robustez: SQLite, backup, retenção, quarentena, JSON, limites de slots, backoff e manifesto verificados. Logs com rotação e buffer limitado.
8. Publicação: distribuição Windows x64 portátil; teste 24 h, bloqueio do Windows e login real permanecem pendentes.

## Testes executáveis

`Deck.Tests` usa runner próprio (sem test adapter), saída JSON em `artifacts/unit-tests.json`. Dez testes de núcleo passaram na execução inicial; os resultados finais ficam em `artifacts/validation`.

`PokeIdleDeck --self-test` usa pasta separada `selftest-data`, host virtual local e não usa perfis normais. Em duas execuções independentes, confirma cookies em disco. `scripts/test-desktop.ps1` exige todos PASS. Runtime do primeiro ensaio aprovado: WebView2 159.0.4402.55.

| Requisito de teste | Evidência / limite |
|---|---|
| Uma e quatro contas | PASS em páginas locais |
| Isolamento de cookies/localStorage | PASS, valores diferentes por perfil |
| Persistência após reinício | PASS, segundo processo leu cookies anteriores |
| Minimização e X | PASS, controles preservados e janela oculta |
| Queda WebView2 | PASS, Page.crash na fixture; renderizador recriado |
| Falha temporária da internet/reconexão | PASS para eventos de rede simulados; corte físico não feito |
| Layouts e perfis | PASS, identidade dos controles preservada |
| Extensão | PASS MV3 própria; /hunt não testado |
| Preferências/backup/retomada | PASS SQLite/JSON |
| Windows bloqueado | Pendente, requer sessão de teste apropriada |
| Execução ≥24 h | Pendente; runner disponível |
| OAuth popup/jogo autenticado | Pendente |

Compilação final: zero erros/avisos. **10/10 testes de núcleo e 12/12 testes de integração aprovados**, incluindo segundo processo do pacote self-contained. Os resultados finais estão em `artifacts/validation/unit-tests.json` e `selftest-results.json`. Os 12 cenários do benchmark sintético concluíram com 20 amostras completas cada; veja BENCHMARKS.md para versões e limites. Auditoria NuGet depois da atualização da dependência SQLite: nenhum pacote vulnerável nas fontes consultadas. Isso não equivale a auditoria completa de segurança do aplicativo/Runtime. O Runtime .NET da distribuição está fixado no patch 10.0.16, indicado pelos [metadados oficiais](https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json).

## Aceitação

Este artefato é uma prévia funcional. Os critérios de ausência de crescimento injustificado de memória em 24 h e atividade efetiva das quatro contas em segundo plano **não estão aprovados**. GPU por processo, atualização automática e janelas OAuth completas não foram implementadas. A ausência dessas medições/funcionalidades é explícita na UI/documentação, sem dados simulados.
