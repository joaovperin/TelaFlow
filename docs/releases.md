# Releases do TelaFlow

O workflow [release.yml](../.github/workflows/release.yml) roda em cada push na `main` de `joaovperin/TelaFlow` e também aceita disparo manual (`workflow_dispatch`, com opções de `draft` e `prerelease`). O artefato de atualização é um único `TelaFlow.exe` para Windows x64 com o runtime .NET incluído. A tag estável segue o formato `vX.Y.Z`.

## Antes de enviar

1. Confira a [lista de releases](https://github.com/joaovperin/TelaFlow/releases), inclusive rascunhos, e as tags. Atualize `Version` em `src/TelaFlow/TelaFlow.csproj` para uma versão superior. Use patch para correções, minor para recursos compatíveis e major para mudanças incompatíveis.
2. Rode `./scripts/test-release.ps1` e `./scripts/build.ps1` no Windows com o SDK .NET 10. Para testar a publicação local, acrescente `-Publish` ao segundo comando com a cópia de destino fechada.
3. Revise arquivos, histórico e o destino do push. Cada envio para a main dispara uma publicação pública. Não inclua dados locais, perfis ou credenciais.
4. Depois de um push autorizado, acompanhe o [workflow](https://github.com/joaovperin/TelaFlow/actions/workflows/release.yml) até o fim. Confirme tag, SHA do commit, versão do executável e o campo `digest` do arquivo na API.

Para consultar a publicação estável pelo terminal, execute na raiz do repositório.

```powershell
gh api repos/joaovperin/TelaFlow/releases/latest --jq '{tag_name,target_commitish,assets:[.assets[]|{name,size,digest}]}'
```

## Garantias do fluxo

- [A fila de concorrência do GitHub](https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/control-workflow-concurrency) serializa as publicações e admite até 100 execuções pendentes. Uma reexecução de commit já publicado termina sem recriar a release. O fluxo bloqueia um commit antigo já incluído em uma publicação posterior.
- Se o projeto repetir uma versão ou ficar atrás da maior tag ou release reservada, o fluxo incrementa o patch da maior versão apenas no checkout temporário. A próxima alteração no projeto deve partir da versão efetivamente publicada. Não há commit automático.
- O runner instala o SDK e usa o mesmo script local para compilar, testar e gerar o executável. O PowerToys é dispensável na CI. O token temporário do GitHub recebe `contents: write` para criar a release e a tag. O workflow não requer um token pessoal.
- A publicação permanece em rascunho até a versão do arquivo, o destino, o tamanho e o [SHA-256 calculado pelo GitHub](https://docs.github.com/en/rest/releases/assets) conferirem com o build. A versão só então é marcada como estável e atual. A checagem final confirma a tag no commit correto. A integridade pelo digest depende da confiança no repositório e no GitHub. Restrinja escrita em main, nos workflows e nas releases aos mantenedores autorizados.
- Se o upload falhar, reexecute o workflow do mesmo commit. Ele pode substituir o artefato do próprio rascunho e concluir a publicação. Se já existir versão posterior, revise o rascunho antigo e publique uma correção com número superior. Preserve os artefatos estáveis distribuídos.

## GitHub Pages

O workflow [pages.yml](../.github/workflows/pages.yml) publica a página de divulgação (`site/`) no GitHub Pages de forma independente do `release.yml`. Ele roda apenas em pushes na `main` que alterem `site/`, `docs/preview.png`, `docs/editor.png` ou o próprio workflow, além de aceitar disparo manual (`workflow_dispatch`). Para ativar no repositório, configure **Settings → Pages → Build and deployment → Source: GitHub Actions**.
