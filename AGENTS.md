# Trabalho no TelaFlow

Aplicativo local para Windows 11 x64 em C# e WPF, com .NET 10. Interface e documentação em português brasileiro. Veja README.md e backlog.md antes de mudar o comportamento.

## Limites dos módulos

- `src/TelaFlow/Native` enumera telas e janelas, valida alvos e calcula coordenadas.
- `src/TelaFlow/Runtime` resolve o perfil e coordena a CLI do FancyZones e o posicionamento.
- `src/TelaFlow/UI` edita uma cópia da configuração via IController. Preserve a separação entre editar, salvar e aplicar.
- `Models.cs` e `Profiles.cs` definem o contrato JSON. Preserve arquivos existentes, trate migrações e nunca substitua conteúdo inválido silenciosamente.
- `Program.cs` controla a instância única, a bandeja e a inicialização opcional do usuário.

## Fluxo

1. Leia os arquivos do módulo e verifique `git status --short`. Preserve mudanças locais. Ao dividir tarefas, defina um responsável por arquivo e alinhe contratos antes da implementação.
2. Execute `powershell -NoProfile -File scripts/build.ps1` na raiz. Use `-Publish` para testar a distribuição local. O executável em uso pode bloquear a publicação.
3. Acrescente testes em `tests/Program.cs`. Cubra ordem invertida das telas, tela ausente, coordenadas negativas, DPI e CLI indisponível quando relevante. Para testes reais use apenas janelas descartáveis próprias.
4. Documente limites e efeitos no README. Mantenha ideias não implementadas em backlog.md.

Não publique dados de diagnóstico, caminhos pessoais, números de série ou configurações locais. Mantenha automação e inicialização desativadas no primeiro uso. Não altere a topologia do Windows, mova janelas do usuário em testes, instale serviços ou exija elevação. O programa deve continuar útil sem PowerToys. Use argumentos separados ao chamar executáveis e evite dependências desnecessárias.
