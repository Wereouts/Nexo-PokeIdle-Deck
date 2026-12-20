<p align="center"><img src="src/Deck.Desktop/Assets/Nexo.png" width="80" alt="Símbolo do Nexo"></p>

# Nexo • PokeIdle Deck

O **Nexo** reúne até quatro contas do [PokeIdle](https://pokeidle.io/) em uma única janela no Windows. Você pode acompanhar as quatro lado a lado, ampliar uma delas para jogar e voltar à grade sem abrir o jogo de novo.

Cada conta tem seu próprio espaço para login, histórico e extensões. Assim, você pode usar a Conta 1 para o personagem principal e deixar as outras três à vista.

![Tela inicial do Nexo com a lista de contas à esquerda, quatro espaços no centro e controles à direita](docs/grade.png)

## Primeiros passos

[Baixar o instalador para Windows x64](https://github.com/Wereouts/Nexo-PokeIdle-Deck/releases/latest/download/Nexo-Setup-x64.exe) · [Privacidade e segurança](SECURITY.md)

1. No Windows 10 ou 11 de 64 bits, abra **Nexo-Setup-x64.exe** e clique em **Instalar**. Mantenha a conexão com a internet para baixar o WebView2 caso seja necessário. O .NET já vem incluído.
2. Abra **Nexo PokeIdle Deck** pelo menu Iniciar. Se recebeu a versão portátil **PokeIdleDeck-win-x64.zip**, extraia a pasta inteira e abra **PokeIdleDeck.exe**. O ZIP de código-fonte do GitHub é destinado a quem vai compilar o programa.
3. Clique em **Ligar todas** ou no botão ao lado de uma conta para abrir só aquela.
4. Entre no jogo em cada conta. Se quiser guardar o acesso, selecione a conta e abra **Login automático** no painel direito. O site ainda pode pedir uma verificação manual.

Se o programa pedir o WebView2, instale o [componente da Microsoft](https://developer.microsoft.com/pt-br/microsoft-edge/webview2/) que exibe o jogo dentro da janela.

## Onde clicar

| Quero… | Como fazer |
| --- | --- |
| Ver todas as contas | Clique em **Grade** na barra inferior. |
| Ampliar uma conta | Dê dois cliques no título dela. Use **Sair do foco** para voltar. |
| Voltar das ferramentas | Clique em **Voltar ao jogo** ou pressione **Esc**. |
| Silenciar uma conta | Clique no alto-falante no título da conta. Clique de novo para reativar o som. |
| Silenciar o deck | Use **Silenciar todas** na lateral esquerda. **Ativar som de todas** liga o áudio das quatro contas. A preferência fica salva mesmo com a conta desligada. |
| Saber qual conta usa mais memória | Compare os valores em **MB** ao lado de cada nome. Para ver o total, abra **Desempenho**. |
| Reduzir o uso de memória | Use **Otimizar abertas**. O resultado varia conforme o jogo e o computador. |
| Desligar uma conta | Clique no quadrado ao lado do nome. O histórico fica salvo. |
| Fechar de vez | Use **Encerrar aplicativo**. Dependendo da configuração, o X só envia o Nexo para a bandeja. |

![Painel de desempenho com dados de uma sessão de teste](docs/desempenho.png)

## Otimização de memória

Abra **Configurações → Memória das contas abertas**, marque **Otimizar automaticamente a cada**, escolha de 1 a 1440 minutos e clique em **Aplicar intervalo**. A opção começa desligada, com 5 minutos sugeridos. O agendamento continua na bandeja com o computador acordado.

Para antecipar o ciclo, clique em **Otimizar abertas**. O Nexo pede ao navegador que descarte objetos JavaScript sem uso e reduza o consumo por 15 segundos. Os pedidos começam em sequência para distribuir o trabalho entre as abas. Só a otimização manual limpa também o cache em disco.

O painel direito compara a memória privada do deck inteiro antes e depois do ciclo, inclusive ao otimizar uma única conta. O valor pode ficar estável ou subir durante a partida. Se os processos mudarem, a comparação fica indisponível. “Coleta JS parcial” indica que pelo menos uma página não confirmou a coleta.

## Extensões por conta

Em **Extensões**, escolha a conta no seletor. **Nesta conta** mostra o que já está disponível. Cada cartão tem controles para ativar, desativar e remover a extensão daquela conta.

![Seletor de conta e cartões de extensões de demonstração](docs/extensoes.png)

Para aproveitar uma extensão compatível já instalada no Chrome ou no Edge, abra **Biblioteca do PC**. Se você já tem os arquivos extraídos, use **Adicionar pasta**. A opção **Lojas** abre a busca no navegador.

Use apenas extensões de confiança. Elas podem acessar a página de login. O Nexo pausa o preenchimento automático da senha quando há uma extensão ativa na conta. Para entrar, desative as extensões e reinicie a conta antes de digitar ou preencher a senha. O **/hunt** é de terceiros e não acompanha o código do Nexo. Veja [como funciona a compatibilidade](EXTENSOES.md).

## Como manter seus acessos

O instalador usa uma pasta de dados separada em `%LOCALAPPDATA%\PokeIdleDeck`. Ele não importa contas, extensões ou senhas da versão portátil. Desinstalar o aplicativo preserva esses dados para uma futura reinstalação.

Na versão portátil, preserve a pasta **data** e o arquivo **portable.flag** ao atualizar. Antes de trocar arquivos, encerre o Nexo e faça uma cópia privada da pasta. Os acessos salvos têm proteção vinculada ao usuário do Windows. Em outro computador, pode ser preciso entrar novamente.

**Nunca envie a pasta data para o GitHub nem compartilhe seu perfil de navegador.**

As imagens usam contas de teste. O Nexo é um projeto independente. A conexão e a atividade no jogo dependem do site, da rede e do estado do computador.

<details>
<summary>Para quem quer compilar ou contribuir</summary>

Com o SDK do .NET 10 e o WebView2 instalados no Windows, abra o PowerShell na raiz do projeto e execute

```powershell
.\scripts\build.ps1 -Publish
```

O script compila o programa, executa os testes básicos e cria o pacote em `artifacts`. Para testar a interface, execute `.\scripts\test-desktop.ps1`.

Para gerar o instalador em uma cópia limpa do projeto, use o Inno Setup 7 e execute `.\scripts\installer.ps1 -Compiler 'C:\caminho\ISCC.exe'`. A saída é `artifacts\Nexo-Setup-x64.exe`.

[Arquitetura](ARQUITETURA.md) · [Validação](VALIDACAO.md) · [Solução de problemas](TROUBLESHOOTING.md) · [Créditos](THIRD-PARTY-NOTICES.md)

</details>
