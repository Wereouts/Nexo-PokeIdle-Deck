# Arquitetura — PokeIdle Deck Ultimate

O deck usa C# / .NET 10 / WPF. Um CoreWebView2Environment compartilha serviços entre quatro perfis. O login opcional usa dados cadastrados explicitamente pelo usuário, protegidos por DPAPI por diretório e slot. Não captura senhas digitadas no jogo. O formulário oficial é verificado novamente no documento principal antes do envio. A recuperação automática não repete senhas.

Deck.Core contém configurações validadas, política de recuperação, ResourceOptimizer e repositório SQLite com migração versionada. Deck.Desktop contém ViewModels observáveis, serviços de sessão e telemetria, Views WPF e adaptação da bandeja WinForms. Operações de WebView pertencem exclusivamente ao Dispatcher STA; leitura de processos e consultas históricas executam em tarefas auxiliares. Acesso SQLite serializado. Eventos assíncronos verificam a geração da sessão para ignorar callbacks obsoletos.

Conexão WebSocket não comprova caça ativa. A UI diferencia página carregada, transporte conectado e atividade de jogo não verificada. CDP observa abertura/fechamento de sockets do domínio do jogo, sem registrar payloads. Sem ausência-de-tráfego como detector de falha. Sem sobrescrever timers, visibilidade, autenticação ou proteções do navegador.

Recuperação: falha explícita de navegação/rede/processo; backoff de 5–120 s com jitter, no máximo cinco tentativas em quinze minutos. Falhas de certificado/autenticação não devem causar tempestade de reconexão. Suspender é uma ação manual que fecha o controle e interrompe a atividade; perfis econômicos jamais fazem isso automaticamente. Encerramento descarta controles e bandeja, sem matar processos compartilhados.

Telemetria: processos fornecidos pelo ambiente WebView2, deduplicados com o host. RAM privada é somável; working set pode contar páginas compartilhadas mais de uma vez. CPU por delta de tempo de processador, normalizada pelos núcleos lógicos. Atribuição por conta indisponível quando não há mapeamento confiável. GPU indisponível nesta versão. Histórico agregado para gráficos; buffer e logs limitados.

Configuração portátil opt-in por portable.flag ao lado do executável. Padrão em LocalAppData. Perfis não são exportados como configurações. Uma instância por diretório de dados. Runtime Evergreen externo obrigatório. Portátil não implica que cookies protegidos pelo Windows possam migrar entre usuários/máquinas.
