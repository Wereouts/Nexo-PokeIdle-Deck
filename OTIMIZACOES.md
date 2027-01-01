# Otimizações e limites

| Perfil | Coleta de métricas | Meta de memória do WebView2 |
|---|---:|---|
| Normal | 2 s | Baixa só nas contas fora da tela (opção ligada por padrão) |
| Econômico | 5 s | Baixa em todas, menos na selecionada e visível |
| Máximo (`UltraEconomico`) | 15 s | Baixa em todas |
| AFK | 30 s | Baixa em todas; o botão AFK também envia à bandeja |

Com a janela na bandeja, a coleta nunca roda em menos de 15 s. A regra está em `MemoryPolicy` e só altera `MemoryUsageTargetLevel`. Nenhum perfil suspende contas, recarrega páginas ou mexe nos timers do jogo. Os nomes não prometem percentuais de economia. O modo AFK do botão é temporário: o perfil anterior volta ao reabrir a janela ou encerrar.

"Otimizar abertas" executa `HeapProfiler.collectGarbage` e mantém a meta baixa por 15 s. Não limpa o cache em disco, porque isso não libera RAM e obriga o jogo a baixar as imagens de novo. O disparo por limite de memória exige amostra completa e espera 10 minutos entre execuções.

"Reiniciar uma por vez" recarrega apenas contas ligadas e espera cada uma conectar, falhar ou completar 30 s antes da próxima. Uma página aberta sem conexão libera a fila após 6 s.

Um ambiente compartilhado evita multiplicar navegador/GPU/serviços. Perfis continuam separados. Telemetria consulta apenas os PIDs do ambiente, deduplica com o host e não divide artificialmente memória compartilhada entre contas. GPU é indisponível. Falhas de acesso ou processo encerrado produzem amostra parcial. CPU usa delta de TotalProcessorTime dividido pelo tempo monotônico e pelos núcleos lógicos; primeira amostra não tem CPU.

Logs em memória limitados a 1.000; arquivos até 5 MB, retenção por idade e contagem (quatro arquivos por dia de retenção, limite global). Histórico SQLite armazena no máximo uma amostra a cada 30 s; limpeza horária. Gráfico consulta até aproximadamente 720 agregados, não milhões de pontos. Consultas e métricas fora do Dispatcher; uma coleta de cada vez. O único acesso periódico ao DOM do jogo verifica, a cada 5 s, se o modo ULTRA está ativo.

ResourceOptimizer usa as primeiras 30 amostras completas de RAM privada como linha de base. Reinicia a linha de base quando a quantidade/ciclo de vida das contas muda. Acima de 150% sugere otimizar. Se o usuário autorizar explicitamente, muda de Normal para Econômico. A reversão é pelos cartões de modo na página Otimizar. Isso é uma heurística, não um detector de vazamento nem garantia de liberação de memória.

Não há GC.Collect periódico, EmptyWorkingSet, redução forçada de prioridade, flags de desativação de segurança, substituição de sprites, suspensão automática de WebViews ou reprodução de protocolo do jogo. Redução de working set isolada não demonstra menor memória comprometida.

## Segundo plano

WebView2/Chromium decide throttling conforme visibilidade e estado do processo. Abas ocultas e janela minimizada podem reduzir renderização e cadência de timers. Não modificamos `document.hidden`, `visibilityState`, setTimeout ou setInterval. A existência de WebSocket não prova progressão. O supervisor espera 45 s após fechamento explícito do último socket observado para deixar o jogo tentar reconectar; silêncio de rede não desencadeia recuperação.

Benchmark sintético local caracteriza overhead somente. A comparação com 1/2/4 contas reais exige mesma máquina, Runtime, duração, atividade, resolução e condições térmicas. Validar progresso de jogo em cada cenário. Ensaio de 24 horas permanece pendente.
