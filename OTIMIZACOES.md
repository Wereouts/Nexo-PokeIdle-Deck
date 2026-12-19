# Otimizações e limites

| Perfil | Coleta de métricas/UI | Efeito sobre sessões |
|---|---:|---|
| Normal | 2 s | Nenhuma suspensão |
| Econômico | 5 s | Nenhuma suspensão |
| Ultra Econômico | 15 s | Nenhuma suspensão |
| AFK | 30 s | Mantém controles; ação AFK envia à bandeja |

Os nomes expressam a política dos componentes auxiliares. Não prometem percentuais de economia no jogo. Selecionar AFK no combo altera o intervalo; o botão AFK também oculta a janela. Animações decorativas não são usadas em nenhum modo.

Um ambiente compartilhado evita multiplicar navegador/GPU/serviços. Perfis continuam separados. Telemetria consulta apenas os PIDs do ambiente, deduplica com o host e não divide artificialmente memória compartilhada entre contas. GPU é indisponível. Falhas de acesso ou processo encerrado produzem amostra parcial. CPU usa delta de TotalProcessorTime dividido pelo tempo monotônico e pelos núcleos lógicos; primeira amostra não tem CPU.

Logs em memória limitados a 1.000; arquivos até 5 MB, retenção por idade e contagem (quatro arquivos por dia de retenção, limite global). Histórico SQLite armazena no máximo uma amostra a cada 30 s; limpeza horária. Gráfico consulta até aproximadamente 720 agregados, não milhões de pontos. Consultas e métricas fora do Dispatcher; uma coleta de cada vez. Não há polling do DOM do jogo.

ResourceOptimizer usa as primeiras 30 amostras completas de RAM privada como linha de base. Reinicia a linha de base quando a quantidade/ciclo de vida das contas muda. Acima de 150% sugere observação e redução da coleta. Se o usuário autorizar explicitamente, muda apenas Normal → Econômico. A reversão é pelo seletor de perfil. Isso é uma heurística, não um detector de vazamento nem garantia de liberação de memória.

Não há GC.Collect periódico, EmptyWorkingSet, redução forçada de prioridade, flags de desativação de segurança, substituição de sprites, suspensão automática de WebViews ou reprodução de protocolo do jogo. Redução de working set isolada não demonstra menor memória comprometida.

## Segundo plano

WebView2/Chromium decide throttling conforme visibilidade e estado do processo. Abas ocultas e janela minimizada podem reduzir renderização e cadência de timers. Não modificamos `document.hidden`, `visibilityState`, setTimeout ou setInterval. A existência de WebSocket não prova progressão. O supervisor espera 45 s após fechamento explícito do último socket observado para deixar o jogo tentar reconectar; silêncio de rede não desencadeia recuperação.

Benchmark sintético local caracteriza overhead somente. A comparação com 1/2/4 contas reais exige mesma máquina, Runtime, duração, atividade, resolução, extensões e condições térmicas. Validar progresso de jogo em cada cenário. Ensaio de 24 horas permanece pendente.
