<p align="center"><img src="src/Deck.Desktop/Assets/Nexo.png" width="80" alt="Símbolo do Nexo"></p>

# Nexo • PokeIdle Deck

Acompanhe até quatro contas do [PokeIdle](https://pokeidle.io/) em uma janela do Windows. Veja todas em grade ou amplie uma para jogar. Cada conta mantém seu próprio login, histórico, som e extensões.

**[Baixar o Nexo para Windows x64](https://github.com/Wereouts/Nexo-PokeIdle-Deck/releases/latest/download/Nexo-Setup-x64.exe)** · [Ver versões](https://github.com/Wereouts/Nexo-PokeIdle-Deck/releases) · [Privacidade e segurança](SECURITY.md)

![Grade do Nexo com quatro contas, controles de som e botões para ligar cada uma ou todas de uma vez](docs/nexo-contas.png)

*Capturas da versão 0.3.1 com perfis de demonstração.*

## Primeiros passos

1. No Windows 10 ou 11 de 64 bits, abra **Nexo-Setup-x64.exe** e clique em **Instalar**. Mantenha a conexão com a internet para baixar o WebView2 se necessário.
2. Abra **Nexo PokeIdle Deck** pelo menu Iniciar. Clique em **Ligar todas** ou no botão ▶ ao lado da conta que deseja abrir.
3. Entre no jogo em cada conta. Para guardar o acesso, selecione a conta e clique em **Login automático** no painel direito. O jogo ainda pode pedir uma verificação manual.

Se recebeu a versão portátil, extraia o ZIP inteiro e abra **PokeIdleDeck.exe**. Deixe os demais arquivos na mesma pasta.

## Controles do dia a dia

| Quero… | Onde clicar |
| --- | --- |
| Ampliar uma conta | Dê dois cliques no título dela. **Sair do foco** restaura a visualização anterior. |
| Ver as quatro contas | Clique em **Grade** na barra inferior. |
| Sair das ferramentas | Clique em **Voltar ao jogo** ou pressione **Esc**. |
| Ouvir alertas de apenas uma conta | Clique em **Silenciar todas** na esquerda. Depois, clique no alto-falante da conta que quer ouvir. O Nexo salva a escolha. |
| Desligar uma conta | Clique no quadrado ao lado do nome. O histórico fica salvo. |
| Fechar o programa | Use **Encerrar aplicativo**. Dependendo da configuração, o X só envia o Nexo para a bandeja. |

## Otimização automática

Abra **Configurações → Memória das contas abertas**. Marque **Otimizar automaticamente a cada**, escolha o intervalo em minutos e clique em **Aplicar intervalo**. A opção começa desligada e sugere 5 minutos. Você pode escolher de 1 a 1440 minutos. O agendamento continua na bandeja enquanto o computador estiver acordado.

![Configurações com intervalo de um minuto como exemplo e barra de progresso da otimização no painel direito](docs/nexo-agendamento.png)

### Como saber se a memória diminuiu?

Clique em **Otimizar abertas** para iniciar um ciclo agora. O painel direito mostra o progresso, quantas contas concluíram o ciclo e a memória privada do deck antes e depois. A comparação inclui o deck inteiro mesmo quando você otimiza uma única conta.

O Nexo pede ao navegador que descarte objetos JavaScript sem uso e reduza o consumo por 15 segundos. Só a otimização manual também limpa o cache em disco. A memória pode ficar estável ou subir durante a partida.

Em **Desempenho**, acompanhe o gráfico ao longo do tempo. Os valores ao lado das contas incluem apenas a memória exclusiva de cada uma. Os processos compartilhados entram no total.

![Histórico de memória em Desempenho e resultado da otimização das quatro contas no canto inferior direito](docs/nexo-memoria.png)

## Extensões por conta

Abra **Extensões** e escolha a conta no seletor à esquerda. Em **Nesta conta**, use os cartões para ativar, desativar ou remover cada extensão.

![Conta 1 selecionada com dois cartões de demonstração, um desativado e outro ativo](docs/nexo-biblioteca.png)

- **Biblioteca do PC** procura extensões compatíveis já instaladas no Chrome, no Edge ou em outra conta do Nexo.
- **Adicionar pasta** permite escolher uma extensão já extraída no computador.
- **Lojas** abre a busca no navegador padrão.

> [!IMPORTANT]
> Extensões podem ler o que você digita. O Nexo pausa o preenchimento automático de senhas quando há extensões ativas na conta. Antes de entrar, desative as extensões e reinicie a conta. O **/hunt** é de terceiros e não acompanha o Nexo. [Consultar compatibilidade](EXTENSOES.md)

## Atualizações e dados pessoais

Encerre o Nexo antes de instalar uma atualização. A versão instalada guarda os dados em `%LOCALAPPDATA%\PokeIdleDeck`. A desinstalação preserva essa pasta. O instalador não importa automaticamente contas da versão portátil.

Na versão portátil, preserve a pasta `data` e o arquivo `portable.flag`. Faça uma cópia privada antes de atualizar. Outro usuário do Windows ou outro computador pode exigir novo login.

**Não compartilhe perfis, backups ou arquivos de acesso.** O jogo e os serviços de autenticação podem ver o IP da conexão. [Saiba como o Nexo trata seus dados](SECURITY.md).

O Nexo é um projeto independente. A atividade em segundo plano depende do jogo, da rede e do estado do computador.

<details>
<summary>Para quem quer compilar ou contribuir</summary>

Com o SDK do .NET 10 e o [WebView2](https://developer.microsoft.com/pt-br/microsoft-edge/webview2/) instalados no Windows, abra o PowerShell na raiz do projeto e execute

```powershell
.\scripts\build.ps1 -Publish
```

O script compila o programa, executa os testes básicos e cria o pacote em `artifacts`. Para testar a interface, execute `.\scripts\test-desktop.ps1`.

Para gerar o instalador em uma cópia limpa do projeto, use o Inno Setup 7 e execute `.\scripts\installer.ps1 -Compiler 'C:\caminho\ISCC.exe'`. A saída é `artifacts\Nexo-Setup-x64.exe`.

[Arquitetura](ARQUITETURA.md) · [Validação](VALIDACAO.md) · [Solução de problemas](TROUBLESHOOTING.md) · [Créditos](THIRD-PARTY-NOTICES.md)

</details>
