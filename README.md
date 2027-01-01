<p align="center"><img src="src/Deck.Desktop/Assets/Nexo.png" width="80" alt="Símbolo do Nexo"></p>

# Nexo • PokeIdle Deck

Acompanhe até quatro contas do [PokeIdle](https://pokeidle.io/) em uma janela do Windows. Veja todas em grade ou amplie uma para jogar. Cada conta mantém seu próprio login, histórico e som.

**[Baixar o Nexo para Windows x64](https://github.com/Wereouts/Nexo-PokeIdle-Deck/releases/latest/download/Nexo-Setup-x64.exe)** · [Ver versões](https://github.com/Wereouts/Nexo-PokeIdle-Deck/releases) · [Privacidade e segurança](SECURITY.md)

![Grade do Nexo com quatro contas, menu em pixel art à esquerda e painel de otimização à direita](docs/nexo-contas.png)

*Capturas com perfis de demonstração.*

> **Este guia mostra a interface nova em pixel art, que ainda não está no instalador.** O download acima traz a versão 0.3.1, com o visual anterior. Para usar a nova agora, [compile o projeto](#compilar).

## O que mudou na interface nova

- Visual em pixel art inspirado no jogo, com tema escuro e claro.
- Otimização em destaque, com a memória antes e depois de cada conta.
- Modos de economia que reduzem a memória das contas escondidas ou não selecionadas.
- Otimização automática por intervalo ou por limite de memória.
- Reinício de uma conta por vez, só das que estão ligadas.
- Páginas de Consumo e Logs refeitas, com gráfico detalhado e filtros.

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
| Ouvir alertas de apenas uma conta | Clique em **Som** na esquerda para silenciar todas. Depois, clique no alto-falante da conta que quer ouvir. O Nexo salva a escolha. |
| Desligar uma conta | Clique no quadrado ao lado do nome. O histórico fica salvo. |
| Fechar o programa | Use **Encerrar**. Dependendo da configuração, o X só envia o Nexo para a bandeja. |

## ULTRA Economia do jogo

Use **ULTRA 0/4**, ao lado de **Som**, para ativar o modo do jogo nas quatro contas. Quando todas as contas disponíveis já estiverem em ULTRA, outro clique desativa o modo. Para mudar uma só, use **ULTRA** ao lado do alto-falante da conta. O botão direito sobre a conta também oferece comandos explícitos para ativar ou desativar o modo individualmente ou nas quatro.

**ULTRA ligado** indica que o jogo confirmou o modo. **…** indica que o comando aguarda a entrada no jogo. Contas desligadas continuam desligadas. Os pedidos pendentes duram até encerrar o Deck. Se houver outra janela do jogo aberta, feche-a e tente novamente. Em **Otimizar**, você também pode pedir que o ULTRA ligue quando o Nexo for para a bandeja e desligue quando você voltar. O modo de economia do Nexo permanece independente.

## Otimização

Clique em **Otimizar abertas** no painel direito. Em cerca de 15 segundos, o Nexo pede ao navegador que descarte o que o jogo não usa mais. A página não recarrega e a conta continua conectada. O painel mostra a memória antes e depois. A página **Otimizar** mostra o resultado de cada conta.

![Página Otimizar com o andamento por conta, os modos de economia e as opções automáticas](docs/nexo-agendamento.png)

### Modos de economia

| Modo | O que muda |
| --- | --- |
| Normal | As contas na tela rodam sem restrição. As escondidas usam menos memória. |
| Econômico | Só a conta selecionada roda sem restrição. |
| Máximo | Todas usam menos memória. O jogo pode demorar mais para responder. |
| AFK | Igual ao Máximo e mede o consumo só a cada 30 segundos. O botão **AFK** também esconde o Nexo na bandeja. O modo anterior volta quando você abre a janela. |

### Automático

Você pode otimizar a cada intervalo, de 1 a 1440 minutos, ou quando o deck passar de um limite de memória. Marque a opção e clique em **Salvar automático**. As duas começam desligadas e funcionam na bandeja enquanto o computador estiver acordado. O limite dispara no máximo uma vez a cada 10 minutos.

### Quando a memória não baixa

O ganho depende do que o jogo acumulou. A memória pode ficar igual ou subir durante a partida. Para uma limpeza maior, use **Reiniciar uma por vez**. Cada conta ligada recarrega e volta antes da próxima. Ela fica fora do jogo por alguns segundos.

**Limpar cache em disco** libera espaço no computador, não memória. O jogo baixa as imagens de novo.

Em **Consumo**, acompanhe o gráfico e veja em que parte a memória está. Os valores ao lado das contas incluem apenas a memória exclusiva de cada uma.

![Página Consumo com o gráfico de memória do deck e a lista de processos](docs/nexo-memoria.png)

## Atualizações e dados pessoais

Encerre o Nexo antes de instalar uma atualização. A versão instalada guarda os dados em `%LOCALAPPDATA%\PokeIdleDeck`. A desinstalação preserva essa pasta. O instalador não importa automaticamente contas da versão portátil.

Na versão portátil, preserve a pasta `data` e o arquivo `portable.flag`. Faça uma cópia privada antes de atualizar. Outro usuário do Windows ou outro computador pode exigir novo login.

**Não compartilhe perfis, backups ou arquivos de acesso.** O jogo e os serviços de autenticação podem ver o IP da conexão. [Saiba como o Nexo trata seus dados](SECURITY.md).

O Nexo é um projeto independente. A atividade em segundo plano depende do jogo, da rede e do estado do computador.

<a id="compilar"></a>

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
