# Benchmarks

O runner `--benchmark-local` executa os 12 cenários (1/2/4 contas × Normal/Econômico/Ultra/AFK) com páginas sintéticas locais, sem login e sem rede do jogo. Fixture: contador DOM atualizado uma vez por segundo. Esses resultados medem o overhead do host/WebView2, **não o consumo nem a atividade do PokeIdle autenticado**.

Metodologia: cinco segundos de aquecimento por cenário, primeira amostra descartada, vinte amostras subsequentes, coletor uniforme de um segundo. AFK oculta a janela; demais perfis mantêm grade. Mesma instância e perfis reutilizados ao longo da execução; ordem fixa e cache quente podem influenciar resultados. O coletor do benchmark adiciona carga em todos os modos, inclusive AFK. Execução curta não sustenta conclusões sobre vazamento, percentis estáveis ou economia do jogo.

Arquivos em `benchmarks/<data>/` ao lado do EXE: CSV de amostras reais e `summary.json` com mínimo, máximo, média, P50, P95 e P99 de memória privada e CPU. CPU normalizada pelos processadores lógicos. Working set, processos, threads, handles e completude também são gravados. GPU não é medida. Relatório desta execução será copiado para `artifacts/validation/benchmarks`.

## Medição executada em 18/12/2026

Windows, 16 processadores lógicos, WebView2 159.0.4402.55, runtime de desenvolvimento .NET 10.0.1. **O pacote final usa .NET 10.0.16; esta tabela é a linha de base da compilação de desenvolvimento**, não uma medição do pacote atualizado. Vinte amostras completas por cenário, nenhuma parcial. Dados brutos preservados em `artifacts/validation/benchmarks`.

| Contas | Perfil | Privada média MB | Máxima MB | P95 MB | CPU média % | CPU P95 % |
|---:|---|---:|---:|---:|---:|---:|
| 1 | Normal | 209,0 | 211,6 | 211,6 | 0,91 | 2,01 |
| 1 | Econômico | 211,4 | 212,7 | 212,7 | 0,41 | 0,84 |
| 1 | Ultra | 210,3 | 220,0 | 219,4 | 0,35 | 0,64 |
| 1 | AFK | 209,6 | 217,2 | 217,1 | 0,33 | 0,61 |
| 2 | Normal | 242,6 | 246,6 | 246,0 | 1,78 | 3,34 |
| 2 | Econômico | 242,9 | 246,2 | 246,2 | 0,42 | 0,74 |
| 2 | Ultra | 240,1 | 242,0 | 242,0 | 0,86 | 2,41 |
| 2 | AFK | 241,1 | 244,9 | 242,5 | 0,32 | 0,47 |
| 4 | Normal | 305,0 | 307,4 | 307,3 | 1,06 | 1,61 |
| 4 | Econômico | 312,5 | 322,2 | 322,2 | 0,54 | 0,91 |
| 4 | Ultra | 307,8 | 310,2 | 309,9 | 0,47 | 0,74 |
| 4 | AFK | 306,0 | 311,5 | 311,4 | 0,62 | 2,53 |

Não há redução monotônica de RAM entre os perfis e os picos de CPU variam. Não atribuímos percentuais de ganho a uma única execução curta. Mínimos, P50 e P99 estão no JSON, sem arredondamento da tabela. O cenário de quatro contas mediu aproximadamente 305–313 MB de média privada para **páginas locais**, não quatro caçadas reais.

## Ensaio autenticado e longo — pendente

Abra o aplicativo, autentique contas autorizadas e confirme atividade diretamente no jogo. Mantenha hardware, resolução, Runtime, extensões, Pokémon/caça e rede comparáveis. Repita três vezes cada cenário em ordem alternada, com pelo menos cinco minutos de aquecimento e 30 minutos de coleta. Exporte diagnóstico e histórico, anote desconexões e progresso observado. Teste abas/grade/minimizado/bloqueado. Sem isso, não generalizar a medição sintética.

Para 24 horas, use `.\scripts\soak.ps1 -Hours 24 -IntervalSeconds 30` com exatamente um deck aberto. O script monitora descendentes via Win32_Process e exporta CSV; não autentica contas nem altera suspensão do Windows. Verifique manualmente atividade em intervalos definidos, estado da rede e eventual aumento de memória. O desktop não deve estar suspenso/hibernando. Analise a inclinação após aquecimento junto com threads, handles e eventos; não confunda crescimento normal de cache com vazamento.

**Teste de 24 h não realizado nesta entrega. Nenhum resultado 24/7 é declarado.**
