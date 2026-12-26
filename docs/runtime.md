# Automação e integração opcional

## Como o perfil entra em vigor

O motor consulta as telas ativas do Windows aproximadamente a cada 800 ms. Ao detectar uma alteração, aguarda a próxima leitura idêntica para evitar a maioria dos estados transitórios. Um monitor desligado no botão pode continuar ativo no Windows. Nesse caso, use Win+P ou desative a tela nas configurações de vídeo para mudar o conjunto de telas.

No modo automático vence o primeiro perfil cuja lista de IDs coincide exatamente com as telas ativas, independentemente da ordem. No modo manual o perfil selecionado exige que todas as suas telas estejam presentes, mesmo se outras também estiverem ligadas. Na ausência de um perfil compatível, nenhuma janela é movida.

Com a automação ativa, salvar a configuração ou mudar de telas reaplica o perfil às janelas elegíveis. Depois disso, cada nova janela detectada recebe a regra uma vez. Arrastar a janela manualmente preserva a nova posição até a próxima aplicação. A identificação considera o identificador da janela, o processo e o nome do executável. Um aplicativo que recrie sua janela pode receber a regra novamente.

Com a automação pausada, a aplicação avulsa organiza apenas as janelas elegíveis naquele momento. A ação ocorre em segundo plano. A barra de status informa qual perfil foi usado.

## Regras

- O nome do executável inclui a extensão .exe após a validação. A comparação ignora maiúsculas e minúsculas.
- Uma regra com destino vazio exclui esse aplicativo do posicionamento, mesmo quando há um destino padrão.
- Um destino padrão vazio limita a ação aos aplicativos com regra explícita.
- As posições usam a área útil do Windows. Cada metade ou quadrante é calculado pelo TelaFlow, independentemente das zonas do PowerToys. A opção de manter preserva o tamanho sempre que possível.

## FancyZones

Selecione **Manter layout atual** para preservar o layout. A movimentação por regras funciona sem o PowerToys. Para trocar layouts, use uma versão com [CLI do FancyZones](https://learn.microsoft.com/pt-br/windows/powertoys/fancyzones#command-line-reference), inicie o PowerToys e habilite o FancyZones.

No PowerShell, consulte os monitores e os modelos ou UUIDs disponíveis com os comandos abaixo.

~~~powershell
PowerToys.FancyZones.CLI.exe get-monitors
PowerToys.FancyZones.CLI.exe get-layouts
~~~

Escolha o layout pelo nome. A lista usa a saída de get-layouts e o arquivo custom-layouts.json do FancyZones. Perfis antigos com UUID continuam válidos. O motor consulta o índice atual pelo modelo físico e pela resolução. Quando necessário, também compara a instância. O índice fica no cabeçalho de cada monitor em get-monitors. O Windows pode enumerar as telas em outra ordem.

Se a identificação for ambígua ou o formato da saída mudar, o motor interrompe a troca de layouts e mantém as regras de posicionamento. O mesmo vale para erros da CLI. Layouts que a CLI já aplicou permanecem ativos. Verifique o status e reaplique o perfil depois de corrigir o problema.

Para evitar que o FancyZones reposicione uma janela depois do TelaFlow, confira as opções de mover janelas para a última zona ou para o monitor ativo.

## Teste manual recomendado

1. Escolha um aplicativo de teste com trabalho salvo e crie uma regra simples. Deixe o destino padrão vazio.
2. Aplique o perfil avulso e confira a posição. Ative a automação e salve.
3. Mova a janela manualmente. Confira se ela permanece onde foi colocada e abra outra janela para verificar a regra.
4. Alterne entre somente a primeira tela, somente a segunda e Estender. Aguarde a estabilização do Windows e confira o nome do perfil no status.
5. Se usar layouts, teste os comandos acima antes de informar um UUID e confira o layout aplicado no editor do FancyZones.
