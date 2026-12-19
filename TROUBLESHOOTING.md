# Diagnóstico

## Não abre / WebView2 falha

Instale/atualize o WebView2 Evergreen por fonte Microsoft. Confirme Windows x64 e pasta gravável. O pacote portátil contém vários arquivos: não mova apenas o EXE. Logs em `data/logs` (portátil) ou LocalAppData/PokeIdleDeck/logs. Exceções de inicialização mostram tipo/HRESULT sem registrar URL, cookies ou senha.

Se outra instância usa os mesmos dados, procure o ícone na bandeja. O mutex por diretório impede abrir o mesmo perfil duas vezes. Não encerre todos os processos msedgewebview2.exe do computador: podem pertencer a outros aplicativos.

## Página carregou, mas não está caçando

Página carregada não autentica nem confirma atividade. Faça login e confira o jogo diretamente. “WebSocket conectado” só confirma transporte. Uma conexão em domínio diferente de pokeidle.io não será inferida pelo observador atual. Conteúdo de frames não é examinado. Ausência de mensagens não causa reinício. Fechamento explícito do socket tem período de 45 s para reconexão nativa antes do backoff.

A conta suspensa foi fechada manualmente e não está trabalhando. Clique Iniciar. Em janela oculta o Runtime pode reduzir timers; valide a progressão antes de usar AFK por horas. Não desative proteções do navegador para corrigir login. Popups OAuth que exigem opener não estão cobertos; use login direto do site quando disponível.

## Falhas e reconexão

Falhas transitórias: backoff exponencial com jitter, até cinco tentativas por 15 min. Limite atingido exige reinício manual. Falhas de certificado ou outras falhas não transitórias não são recarregadas automaticamente. Renderizador sem resposta exibe Falha, pois o Runtime pode se recuperar; usuário pode reiniciar. GPU/utilitários ficam a cargo do Runtime. A queda do navegador compartilhado pode afetar as quatro contas.

## Dados, cache e backup

Backup SQLite inclui preferências e histórico, não cookies. Importação cria backup prévio; não habilita extensões nem início automático de contas vindo de arquivo. Reinicie para aplicar totalmente. Banco corrompido é preservado como `.corrupt-<timestamp>` com sidecars; um banco limpo é criado e a UI avisa. Para recuperar backup, encerre completamente, preserve o banco atual e substitua-o pelo backup verificado. Nunca sobrescreva SQLite aberto.

Limpar cache usa apenas `DiskCache` e não apaga cookies/storage. Logs exportados pelo painel limitam-se ao buffer filtrado de até 1.000 entradas; os arquivos rotacionados permanecem no diretório de logs. Alterar retenção de logs requer reiniciar. Não compartilhe o diretório WebView2 como diagnóstico.

## Consumo

Confira memória privada e tendência, não apenas working set. GPU e consumo por conta podem estar indisponíveis por ausência de atribuição confiável. CPU normalizada: 100% equivale a todos os processadores lógicos. Primeira amostra é “—”. Alterar perfil só reduz trabalho auxiliar, não estabelece redução do consumo do jogo. Use Exportar diagnóstico local para registrar versões, PIDs, amostra, estados e logs sem credenciais.

## Atualização e inicialização com Windows

Atualização é manual; feche o aplicativo e substitua binários preservando dados. Não há download/executável remoto automático. “Iniciar com Windows” só altera HKCU/Run quando o usuário muda a caixa e salva. Se mover a pasta do programa, desmarque/salve e marque/salve novamente. Para desinstalar, desative essa opção, encerre o deck e remova a pasta do aplicativo; preserve os dados se quiser manter sessões.
