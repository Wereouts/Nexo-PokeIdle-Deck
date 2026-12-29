# Referências analisadas

Consulta em 18/12/2026; clones rasos em `.research` (ignorados no projeto). Análise estática, sem executar os aplicativos de terceiros. Código do deck escrito independentemente. Ganhos anunciados nos READMEs não são benchmarks deste projeto.

| Projeto / revisão | Evidências e decisões |
|---|---|
| [ThoseIdles](https://github.com/Romeu-q/ThoseIdles), `89b738db07cd42a9f7d96024b980da390a090a70` | README, csproj, BrowserSession, BrowserSessionManager: WPF/.NET 10, WebView2, ambiente compartilhado e perfis nomeados, recuperação por ProcessFailed e eventos da rede. Layouts variados, memory target e modo de cliente econômico próprio. MIT. Adotar apenas o conceito documentado de perfis; cliente de protocolo próprio e integrações extras aumentam manutenção e não serão reproduzidos. Minimização não prova atividade real. |
| [PokeIdleInstances](https://github.com/sekyrA1/PokeIdleInstances), `6948fcfcfcecfb93102c0fd8caf4ee88da5c446a` | README, MainForm, InstanceSlot, csproj: WinForms/.NET 10 e WebView2 1.0.3124.44, quatro perfis no mesmo ambiente, abas/grade, bandeja. Flags de anti-throttling, override de visibilityState, redução periódica de working set, prioridade Idle em AFK. Essas técnicas não provam redução do compromisso de memória e podem afetar latência. Não localizada política robusta de backoff nos arquivos examinados. Sem LICENSE na raiz: não reutilizar código. |
| [PokeIdleMulti](https://github.com/artbruno35/PokeIdleMulti), `9acde8ea71a5d9ebcc8c531d5a5efe8fc0ae3eef` | Snapshot contém apenas README. Descreve deck.json, perfis WebView2, controles por conta e ULTRA. Código, dependências, implementação de segundo plano, reconexão e licença não disponíveis; nenhuma conclusão sobre eficácia. |
| [multi-pokeidle-io](https://github.com/robertcristianoo/multi-pokeidle-io), `95b1b00b97ad5175225f46b10cd8fbfc6efa7109` | README, package.json, main.js: Electron 45, electron-builder, partições persist:contaN, backgroundThrottling false, tratamento render-process-gone, UI de foco/grade. MIT do aplicativo não implica licença dos componentes distribuídos. Dependência de estrutura do jogo e patch são pontos frágeis; não copiar. |
| [pokeidle-multi-accounts](https://github.com/Kmazzo/pokeidle-multi-accounts), `898e46cc1530dcf484ed1107761fc92d4f7f9fb6` | README, package.json, main.js: Electron 31, WebContentsView com persist:acc-ID, JSON, abas/grade/destaque configurável. Flags de segundo plano, coleta DOM periódica (2/5 s), CSS para reduzir painel. Número de contas aberto, diferente do requisito fixo. Não localizado supervisor com backoff nas partes examinadas. MIT, copyright ainda com placeholder. Evitar polling DOM frágil e versão antiga do runtime. |
| [pokemultidle](https://github.com/imdavidsantos/pokemultidle), `6644834849dfbbf275653cbea5ea0a30d62692b6` | README, package.json, electron/main.js e economia.js: Electron 44 + React 18/Vite 8, webviews por conta, UI de grade e foco. Modo economia permite throttling dos jogos ao ocultar, preservando a UI; isso exige validação de atividade. render-process-gone da UI oferece recuperação ao usuário. MIT. Funcionalidades de Twitch/Kick estão fora do escopo. |

## Documentação primária

- [Perfis WebView2](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/multi-profile-support): isolamento de armazenamento com ambiente compartilhado.
- [CreationProperties](https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.wpf.corewebview2creationproperties): ProfileName e opções WPF.
- [Process model](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/process-model): processos compartilhados e ciclo de vida.

Risco principal: manter transporte não garante progresso do jogo. Testes com contas autorizadas, segundo plano, bloqueio e 24 h continuam indispensáveis. Comparação de RAM exige medir processos completos, versão do Runtime e carga equivalente.
