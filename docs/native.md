# Integração com o Windows

## Telas

A classe Desktop enumera os monitores do desktop atual com EnumDisplayMonitors e GetMonitorInfo. O monitor primário aparece primeiro. X, Y, Width e Height descrevem o retângulo completo em pixels com PerMonitorV2. A disposição de janelas usa a área útil, descontando a barra de tarefas.

O identificador corresponde ao código de fabricante e produto da interface de monitor retornada por EnumDisplayDevices. O nome amigável vem do descritor de nome do EDID no Registro em modo de leitura. Não armazenamos o número de série. Dois monitores de modelos diferentes conservam os IDs mesmo que o Windows renumere DISPLAY1 e DISPLAY2. Sem interface identificável, usamos o nome GDI como alternativa.

Se duas telas ativas tiverem o mesmo código de produto, cada ID ganha o sufixo da instância da conexão. Mudanças de porta podem exigir reconfiguração. Com apenas uma delas ativa, o modelo sozinho não diferencia os dois exemplares. A detecção acompanha as telas que o Windows considera ativas. Alguns equipamentos continuam conectados logicamente mesmo com o painel desligado.

## Janelas

Desktop.Windows enumera janelas superiores com título, visíveis e não minimizadas, descartando diálogos, janelas auxiliares, processos do próprio aplicativo, componentes do sistema e janelas ocultas pelo DWM. O filtro para jogos é geométrico. Descarta uma janela não maximizada que cubra todo o monitor. Para jogos em janela, prefira regras explícitas para os demais aplicativos e deixe o destino padrão vazio.

Desktop.Place verifica novamente o processo, a janela e a geometria da tela de destino. Usa SetWindowPos assíncrono sem solicitar foco ou troca de ordem. O retorno indica que a operação foi aceita ou que a posição já atendia à regra. Um aplicativo elevado, com tamanho mínimo ou reposicionamento próprio pode impedir o ajuste final.

- keep conserva o deslocamento e limita o tamanho à área útil ao transferir a janela. Preserva a posição quando a janela já está na tela de destino.
- max preenche a área útil sem solicitar ativação via comando de maximização.
- left, right, top e bottom usam metades da área útil. bottom-left e bottom-right usam os quartos inferiores.

Essas posições são independentes das zonas do FancyZones. Janelas maximizadas podem ser restauradas para permitir o ajuste. Aplicativos com bordas invisíveis podem exibir uma pequena folga.
