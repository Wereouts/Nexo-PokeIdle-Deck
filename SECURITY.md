# Privacidade e segurança do Nexo

## O que fica no computador

O Nexo mantém os perfis do WebView2, dados do site, nomes de contas, configurações, histórico e logs locais. A versão instalada usa `%LOCALAPPDATA%\PokeIdleDeck`. Na portátil, os perfis ficam na pasta `data`. A desinstalação preserva os dados.

O login automático é opcional. Quando solicitado, o Nexo protege usuário e senha com a DPAPI do usuário do Windows em `%LOCALAPPDATA%\PokeIdleDeck\Access`, inclusive na versão portátil. A proteção não impede acesso por programas maliciosos executados como o mesmo usuário. Cada pessoa deve usar seu próprio usuário do Windows.

**Esquecer acesso salvo** apaga a credencial do Nexo. Para terminar a sessão, saia também pelo jogo. Desligar uma aba preserva os cookies. Nunca compartilhe pastas de perfil, backups, bancos de dados ou registros completos. A exportação de configurações inclui os nomes escolhidos para as contas. Os diagnósticos incluem horários, erros e métricas. Revise os arquivos antes de enviá-los.

## Quem pode ver a conexão

O Nexo não oferece anonimato. O jogo, seus provedores e os serviços de autenticação ou verificação podem ver o IP de origem da conexão e informações do navegador. O WebView2 e o instalador podem se conectar à Microsoft. O Nexo não possui servidor próprio para receber logins ou métricas. A loja abre no navegador padrão.

O Nexo limita a navegação principal a HTTPS nos domínios pokeidle.io, www.pokeidle.io, accounts.google.com e discord.com. Outros redirecionamentos podem ser bloqueados. A lista não filtra todos os recursos, quadros e conexões de rede da página. O preenchimento automático é restrito ao formulário em https://pokeidle.io/app.

## Extensões

Extensões são código de terceiros. Podem ler o que é digitado, alterar páginas, acessar a sessão e transmitir informações. Validar o manifesto não garante que os scripts sejam seguros. Arquivos locais também podem mudar após a aprovação. Não use extensões de origem desconhecida. Antes de entrar, desative as extensões da conta e reinicie a conta. Não digite senhas em páginas com extensões ativas.

## Instalação e relatos

Baixe o instalador em **Releases**. O executável não possui assinatura Authenticode do projeto. No PowerShell, compare o resultado de `Get-FileHash .\Nexo-Setup-x64.exe -Algorithm SHA256` com o hash da versão. O hash ajuda a detectar alterações, mas não substitui a assinatura do editor.

Relate suspeitas em particular ao mantenedor. Informe versão, comportamento e passos de reprodução com contas fictícias. Não publique senhas, tokens, cookies, IPs, capturas de contas reais ou dados de sessão em issues.
