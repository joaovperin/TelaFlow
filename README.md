# TelaFlow

Organizador de janelas para Windows 11 x64. Escolhe um perfil conforme as telas que o Windows considera ativas e posiciona os aplicativos definidos nas regras. Pode também trocar layouts do PowerToys FancyZones.

[Página do projeto](https://joaovperin.github.io/TelaFlow/) · [Baixar última versão (`TelaFlow.exe`)](https://github.com/joaovperin/TelaFlow/releases/latest/download/TelaFlow.exe) · [Releases](https://github.com/joaovperin/TelaFlow/releases)

![Início do TelaFlow com dois monitores](docs/preview.png)

A tela **Início** mostra os monitores ativos, as resoluções e dicas de uso. Selecione um perfil na lateral para abrir o editor. O botão **Início** volta à tela inicial sem descartar o rascunho.

## Primeiro uso

Baixe o [TelaFlow.exe da última versão](https://github.com/joaovperin/TelaFlow/releases/latest/download/TelaFlow.exe) em uma pasta com permissão de gravação — ou abra `artifacts\TelaFlow\TelaFlow.exe` depois de [compilar](#desenvolvimento). O executável publicado inclui o runtime .NET e não requer administrador.

| Telas ativas | Perfil inicial | Destino dos aplicativos com regra |
|---|---|---|
| ASUS VG32VQ1B e Dell P2422H | Jogos e aplicativos | Dell |
| ASUS VG32VQ1B | Só ASUS VG32VQ1B | ASUS |
| Dell P2422H | Só DELL P2422H | Dell |

Os modelos iniciais já trazem grupos pré-configurados (**Social**, **Navegadores**, **IDEs** e **Jogos**) além do Spotify. Você pode criar ou editar grupos na tela **Grupos de apps** e adicioná-los diretamente nas regras de qualquer perfil via **Adicionar grupo** — regras individuais têm prioridade sobre regras de grupo. A posição inicial mantém o tamanho quando cabe. Os jogos e outros apps sem regra permanecem onde o Windows os abriu. Para outro conjunto de monitores conectado no primeiro uso, o aplicativo deriva os perfis das telas detectadas.

1. Confira as telas marcadas no editor. Cada marcação diz quais telas o perfil espera encontrar. Ela não liga nem desliga saídas de vídeo.
2. Use **Salvar e aplicar** para testar uma vez. Essa operação pode mover as janelas abertas com regras. Em modo automático, vale o primeiro perfil da lista com o conjunto exato de telas ativas, mesmo se outro perfil estiver aberto para edição.
3. Para uso contínuo, ligue **Automação** e clique em **Salvar**. A cada mudança estável de telas o app redistribui as janelas e depois organiza as novas uma vez. Você pode movê-las manualmente. Salvar novamente com automação ativa reaplica as regras.
4. Para fixar um perfil, selecione **Manual**, escolha o perfil e salve. Todas as telas exigidas precisam estar ativas. Em modo automático, arraste os perfis (ou use as setas) para definir a prioridade entre perfis com as mesmas telas.
5. **Iniciar com o Windows** é opcional e usa o registro de inicialização do usuário atual. Desative e salve antes de mover o executável. Fechar a janela mantém o app na bandeja. Dê dois cliques no ícone para voltar ou use o menu **Sair** para encerrar.

Use **Novo perfil** ou o botão de duplicar. Clique no título para renomear. Em **Nova regra**, clique na pasta ao lado do executável. O seletor inicia em **Só abertos** (com janela principal). Use **Todos** ou **Segundo plano** (sem janela principal) para ampliar ou mudar a busca. Os ícones vêm dos executáveis, com um ícone padrão para os indisponíveis. O filtro e a busca continuam ativos ao atualizar a lista. Pesquise um processo aberto ou clique em **Procurar .exe…** para navegar pelo Explorador de Arquivos. Também é possível digitar o nome. A regra guarda somente o nome do arquivo. Escolha o destino e a posição. Use as setas ou arraste pela alça à esquerda para mudar a ordem das regras e clique em **Salvar**. A ordem é visual, pois cada aplicativo tem uma regra por perfil.

![Regras e layouts do editor](docs/editor.png)

 **Ignorar** protege um aplicativo quando há um destino padrão para os demais. **Não mover** em **Apps sem regra** mantém o comportamento seletivo. Mudar a posição de uma janela pode ser limitado pelo tamanho mínimo definido pelo aplicativo.

## Verificar o PowerToys

O PowerToys é necessário para trocar layouts do FancyZones. A organização por regras funciona sem ele. No primeiro acesso, um aviso no topo permite verificar a instalação ou fechá-lo pelo botão **✕** (não volta a aparecer enquanto o PowerToys permanecer configurado). O status e os botões **Verificar** e **Microsoft Store ↗** ficam sempre acessíveis na tela **Configurações**. **Microsoft Store ↗** abre a [página oficial de download](https://apps.microsoft.com/detail/XP89DCGQ3K6VLD).

Com o [FancyZones habilitado](https://learn.microsoft.com/pt-br/windows/powertoys/fancyzones), liste os layouts disponíveis em um terminal novo.

```powershell
PowerToys.FancyZones.CLI.exe get-monitors
PowerToys.FancyZones.CLI.exe get-layouts
```

Escolha no cartão de cada tela um modelo ou layout personalizado pelo nome. **Verificar** recarrega a lista. **Manter layout atual** preserva a configuração da tela. O modelo **Em branco** remove as zonas. O rodapé indica falhas de integração. As posições das regras usam a área útil do Windows e independem das zonas do FancyZones. Se os dois programas tentarem mover a mesma janela, desative no FancyZones o reposicionamento automático de janelas recém-criadas.

## Dados e limites

- A configuração fica em `%LOCALAPPDATA%\TelaFlow\profiles.json`. A gravação preserva a versão anterior em `profiles.json.bak`. Para restaurar, saia pela bandeja, guarde uma cópia do JSON atual e recoloque o backup com o nome original.
- Se o Windows ainda enxergar a tela desligada, o perfil automático continuará sendo o de duas telas. Use **Win + P** para mudar as saídas ativas ou escolha um perfil manual.
- O aplicativo usa a área de trabalho estendida do Windows. Não cria desktops virtuais independentes nem impede que um jogo perca o foco ao clicar em outro aplicativo.
- Janelas minimizadas, de sistema ou em tela cheia podem ser ignoradas. Processos elevados podem impedir a movimentação. Ver [detecção e posicionamento](docs/native.md) e [automação](docs/runtime.md).

## Atualizações automáticas

Baixe o [TelaFlow.exe da última versão](https://github.com/joaovperin/TelaFlow/releases/latest/download/TelaFlow.exe) e mantenha esse nome em uma pasta com permissão de gravação. O executável portátil consulta apenas os metadados da última release estável no GitHub ao abrir e a cada seis horas — e você também pode clicar em **Verificar atualizações** em **Configurações** ou pelo menu da bandeja (onde a versão instalada aparece). Nenhuma atualização é baixada ou instalada sem sua escolha explícita. Ao clicar em **Atualizar**, o app valida o arquivo e reinicia; se houver edições pendentes, pede para salvar antes.

O cliente confere a origem, o tamanho, a versão interna e o SHA-256 informado pelo GitHub. Essa verificação depende da segurança do repositório e não inclui uma assinatura independente do editor. Os perfis ficam separados do executável. A pasta `.telaflow-update` mantém a cópia anterior em `previous.exe`. Se a nova versão encerrar antes de confirmar a inicialização, o auxiliar tenta restaurar a anterior e evita repetir aquela versão. Para recuperação manual, saia do programa e copie o backup para o lugar do executável. *(Nota: versões anteriores a 1.3.0 ainda aplicam a política antiga de atualização automática uma última vez.)*

## Desenvolvimento

Use o SDK .NET 10 para Windows x64 no PATH ou em `.tools\dotnet`. Execute na raiz.

```powershell
powershell -NoProfile -File scripts/build.ps1 -Publish
```

O script compila, executa os testes e publica em `artifacts\TelaFlow`. Sem `-Publish`, apenas compila e testa. O projeto não depende de pacotes externos para a interface. Para gerar a prévia com monitores simulados, execute `dotnet run --project tests -c Release -- --preview` e revise `preview.png` e `preview-editor.png` antes de atualizar as imagens em `docs/`.

A página de divulgação em [joaovperin.github.io/TelaFlow](https://joaovperin.github.io/TelaFlow/) vive em `site/` e é publicada automaticamente pelo workflow [pages.yml](.github/workflows/pages.yml) quando `site/`, `docs/preview.png`, `docs/editor.png` ou o próprio workflow são alterados na `main` (ou por disparo manual).

Consulte [AGENTS.md](AGENTS.md), o [guia de releases](docs/releases.md) e o [backlog](backlog.md).

---

## ☕ Autor & Apoio

Criado e mantido de forma independente por **[João V Perin](https://github.com/joaovperin)**.

Se o TelaFlow facilita sua rotina com múltiplos monitores e você quiser apoiar o projeto:
- **Buy Me a Coffee:** https://buymeacoffee.com/joaovperin_dev
- **Pix (chave aleatória):** `81bed730-e279-4074-bcff-2162ac9391f9`
