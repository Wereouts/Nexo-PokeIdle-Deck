# Extensões e /hunt

Escolha uma conta em **Extensões**. Use **Adicionar pasta** ou **Biblioteca do PC** para escolher entre as extensões das outras contas e as compatíveis nos perfis locais do Chrome e Edge. Confira a pasta e confirme. Cada cartão permite ativar, desativar ou remover apenas daquela conta. A página dessa conta recarrega ao aplicar mudanças. Em contas desligadas, as preferências entram em vigor ao ligar.

Carregue uma **pasta legítima, desempacotada e confiável**, com `manifest.json`. A pasta não é copiada pelo WebView2; não a mova nem a edite enquanto instalada. O deck só aceita MV3 com content scripts restritos a `https://pokeidle.io/*`, arquivos existentes dentro da pasta e sem permissões adicionais, worker de background, action ou integração externa. A validação é de formato/compatibilidade conservadora, não prova de segurança do conteúdo JavaScript.

Não distribuímos os arquivos /hunt das referências: a licença do aplicativo hospedeiro não estabelece automaticamente a licença da extensão. Não há download automático, modificação de CRX ou alteração do bundle do jogo. Fontes de extensão legítimas e permissões devem ser confirmadas com o mantenedor.

O manifesto /hunt examinado em PokeIdleInstances era MV3 1.0.20, com content scripts MAIN para o domínio do jogo. Isso sugere compatibilidade de carregamento; não prova funcionalidade. A extensão local **de teste, criada neste projeto**, foi carregada e seu content script executou numa página local mapeada ao host de teste. **/hunt real não foi testado no jogo autenticado.**

## Roteiro de validação do /hunt

1. Obter versão oficial autorizada, registrar nome, versão, origem e licença.
2. Carregar primeiro em uma conta de teste autenticada. Confirmar cálculos, botões e atualizações sem erros.
3. Habilitar nas quatro; verificar isolamento e comportamento ao desabilitar/recarregar/reiniciar.
4. Repetir em abas, grade, minimizado e bloqueado; comparar consumo e progresso da caça.
5. Testar atualização da extensão e registrar compatibilidade por versão do Runtime/jogo.

APIs da barra do Chrome, popups de action, permissões extras e APIs específicas não são automaticamente equivalentes no WebView2. A alternativa é uma adaptação autorizada pelo mantenedor usando content scripts e UI dentro da página, ou abrir a ferramenta oficial externa manualmente. Não substituir isso por código injetado não revisado. Twitch e Kick não integram o deck.

Referência: [contrato de AddBrowserExtensionAsync](https://learn.microsoft.com/en-us/dotnet/api/microsoft.web.webview2.core.corewebview2profile.addbrowserextensionasync).

