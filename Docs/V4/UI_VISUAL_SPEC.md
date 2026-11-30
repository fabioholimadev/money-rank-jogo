# Money Rank V4: especificação visual da interface

Alvo: `Assets/_MoneyRank/Scripts/PresentationV4/`. Só código, com os ativos atuais. Nenhuma regra de jogo muda.
Medidas em **unidades de referência (ref)** do canvas 1920x1080.

## 0. Diagnóstico

- `CanvasScaler` usa `Expand`. Pixel físico = ref x escala: 1024x768 = **0,533** (canvas de 1920x1440 ref); 1280x720 = 0,667; 1920x1080 = 1.
- Em 1024x768, texto de 13 ref vira 6,9 px; 14 = 7,5; 16 = 8,5; 20 = 10,7; 22 = 11,7. Essa é a causa principal da ilegibilidade. Manter `Expand` e a referência; subir os tamanhos e reduzir densidade.
- Contraste das cores base sobre fundo opaco é bom. As falhas vêm de tamanho, transparência e texto sobre faixas coloridas. O projeto está em espaço de cor **Linear**: alfa 0,90 a 0,99 deixa o fundo vazar muito mais do que parece (tabuleiro e notebook "MONEY RANK" visíveis através de telas).
- **Borrão: hipótese a confirmar, não diagnosticado.** As capturas vêm de `V4VisualCaptureTests.Shot()`, que troca o canvas de `ScreenSpaceOverlay` para `ScreenSpaceCamera` com RenderTexture. Em `cap_13`, na mesma imagem e com a mesma fonte, há textos nítidos e borrados (os fixos, como o logo e botões do topo). Suspeita: malha de texto gerada em outra escala. Não usar Outline/Shadow nem trocar fonte como correção.

## 1. Tokens (em `V4Ui.cs`)

### Cores (contraste calculado, aproximado)

| Token | RGB 0-255 | Uso | Contraste |
|---|---|---|---|
| Ink | 8,8,9 | texto sobre Gold/Good/Bad | Gold 11:1; Good 9,8:1; Bad 6,8:1 |
| Panel | 18,17,15, **alfa 1** | painéis | base |
| Raised | 34,30,21, **alfa 1** | cartões, jogador da vez | base |
| TextMain | 242,245,250 | texto principal | cerca de 17:1 em Panel |
| TextMuted | 184,173,148 | secundário | 8,5:1 em Panel; 7,5:1 em Raised |
| Gold | 232,186,61 | ação primária, título | com Ink |
| Teal (ouro escuro) | 117,87,23 | faixa de painel; só texto claro | branco 6,7:1 |
| Good | 77,204,122 | positivo | sempre com sinal ou texto |
| Bad | 255,97,97 | erro/negativo | 6,4:1 em Panel; nunca texto branco em cima |
| Border | 138,128,105 | contorno de input e botão secundário | 5:1 em Track |
| Track | 11,10,8 | inputs e segmento vazio das barras (com contorno Border 2; substitui 102,92,69) | contorno cerca de 4,8:1 em Panel; preenchimento destaca bem |
| PaperGood / PaperBad (novos) | 20,105,55 / 160,35,35 | linhas de efeito em carta clara | acima de 5:1 em Paper |
| Scrim | preto, alfa 0,85 | `Dim` de modais e painéis | |

Criar `V4Ui.OnColor(bg)`: calcular luminância relativa e devolver Ink ou branco, o de maior contraste; se menor que 4,5:1, escurecer `bg` em 15% até passar. Usar em faixas de casa, badges e cores de peão.

### Tipografia (`LegacyRuntime.ttf`)

| Token | ref | px a 1024 | Uso |
|---|---|---|---|
| Caption | 18 | 9,6 | só rótulos curtos (caixa alta, nomes de atributo, "x/3", rodapé de cartão) e versão. Piso absoluto |
| Body | 22 | 11,7 | descrições, listas |
| BodyStrong | 24 | 12,8 | informação necessária para decidir, botões |
| Title | 28 | 14,9 | cabeçalho de cartão, valor monetário |
| Heading | 40 | 21 | título de janela |
| Display | 56 / 96 | 30 / 51 | título de tela / logo |

Nenhum `fontSize` ou `resizeTextMinSize` abaixo de 18. Altura da caixa = linhas x tamanho x 1,3. Empilhar por `preferredHeight`, não por passos fixos.

### Espaço, raios, alvos

- Espaçamento: 4, 8, 12, 16, 24, 32. Padding de painel 16; de janela 24.
- Raios: 8 (tiles), 10 (botões), 16 (cartões), 22 (janelas). Janelas hoje usam `Box` reto: usar `Card`.
- Alvo clicável mínimo **46x46 ref** (24 px a 1024, WCAG 2.5.8). Principal: altura 72 a 96. Intervalo mínimo 8.

### Estados de botão (`V4Ui.Btn`)

- Repouso, hover (clarear), pressionado (0,72).
- **Foco:** anel branco 4 ref + 2 ref escuros, visível só no selecionado (`ISelectHandler`/`IDeselectHandler`). Hoje a diferença 0,9 para 1,0 é imperceptível.
- **Desabilitado:** fundo Raised, borda Border, texto TextMuted; sem multiplicar por alfa. Mostrar o motivo perto.
- **Selecionado:** Gold + "✓" no texto (exceto onde teste compara o texto exato).

## 2. P1 (fazer primeiro)

| # | Tela / onde | Problema | Mudança |
|---|---|---|---|
| 1 | Capturas, `V4VisualCaptureTests.Shot`, `V4Hud` | Borrão não confiável | Primeiro conferir no Game view e num build a 1024x768. No teste, após trocar o modo, chamar `SetAllDirty()` em todos os `Text` e esperar 1 frame. Se também ocorrer ao redimensionar no build, fazer o mesmo em `V4Hud` quando `canvas.scaleFactor` mudar |
| 2 | Global, `V4Ui`, `V4Hud*` | Fundo vaza; painéis sem véu | Aplicar tokens: Panel/Raised/janelas alfa 1; fundo de menu/configurações/lobby/setup alfa 1 ou título sobre placa opaca; `Dim` 0,85 com `raycastTarget` também em `BuildEnd` (tela toda) e `BuildPanel` (começando em y=72, para o topo continuar clicável) |
| 3 | Cartões de jogador, `V4Hud.Cards.cs` | Microtexto 13-15, rótulos no limite ("Conheciment", "RECUA (ci..."), descrição até 9 | Layout da seção 3 |
| 4 | Menu, `V4Hud.Menu.MenuCard/ShowMenu` | Descrição 20 e "Sair do jogo" 20 muted ilegíveis | Cartão 440x420 (halo 446x426); título 34; subtítulo 30 em y=180 (h44); descrição 26 TextMain, y=232, h170; secundários com borda Border 2. "Sair do jogo" 24 TextMain, 220x56. "Continuar" 28, branco. Versão 20 |
| 5 | Modal, `V4Hud.Modal.cs` | Título escuro some em faixa teal/ouro escuro; "Voltar ao tabuleiro" cerca de 3:1 em amarelo | Faixa e textos com `OnColor`; botão de fechar Raised opaco + TextMain, 22, 260x52 |
| 6 | Cartas e prévia, `BuildChoiceBody` | Texto 16-19, prévia 17 | Largura máxima da carta 460; título 28; texto 22 (ocultar se igual ao título); efeitos 24; altura por conteúdo, com `ScrollRect` no corpo se exceder; prefixo +/− ou "Custo/Recebe" mantido; botão h52. Prévia 22, duas colunas de 530, passo 30, sem descartar linhas (até 9) |
| 7 | Controle, `BuildControl/BuildPhysicalDice` | Dados 36x30; dica 14 ilegível | `_controlRoot` 1100x212; título 24; "Lançar" x20 y48 300x100; dados 46x46, passo 54 (intervalo 8), x344 até 660, y48 e y102; "Registrar" x668 112x100; ações extras x788, 148x46 em grade 2x2 com intervalo 8, texto 18; dica 22 em y154, w1060, h58. Toast em y=228 |
| 8 | Todas, `V4Ui.Btn`, `V4Hud` | Teclado sem foco útil; `Refresh` destrói o selecionado | Anel de foco; selecionar a ação primária ao abrir tela/modal; após reconstruir, restaurar foco pelo nome do objeto (nomes únicos por contexto); foco preso no modal (`Navigation` ou `CanvasGroup.interactable=false` atrás); Esc fecha painel/minimiza decisão, nunca confirma |

## 3. Cartões e coluna lateral

Largura continua 392 (em 4:3 o tabuleiro já encosta nas colunas). Altura disponível = altura real do canvas − 84 − 16: **980** em 16:9, **1340** em 4:3. Calcular em `BuildCards`, no lugar de `allTall = count <= 3`.

- Todos completos se `n x 374 + (n−1) x 6` couber; senão, só o jogador em foco fica completo. Regra de foco atual mantida.
- 4 jogadores em 16:9: 374 + 3 x 194 + 18 = 974. Em 4:3, usar a sobra para dar até 316 aos compactos.
- 5 cartões: preferir compactos menores (quem saiu vira faixa de 56 só com nome e "SAIU"); evitar `localScale`.

**Completo (374):** cabeçalho 56 (nome 24; profissão e nível 18; pill 18, 190x32, "HOSPITAL · 4 turnos"; nome ocupa a largura restante); tiles 64 (rótulo 18, valor 28, "SALÁRIO" no lugar de "SALÁRIO/ANO"); cabeçalho "+ AVANÇA" / "− RECUA" 18, sem o parêntese; 3 linhas x 30 em duas colunas com rótulo 18; peões 32; bens 18; habilidade 20, só nome e "disponível/usada". A descrição fica na barra de controle e em Regras.

Para caber o rótulo (coluna de 180): linha 1 = nome (w132) + valor "x/3" (w44, 20); linha 2 = segmentos finos (h6) sob o nome. Toxina e Cortisol mostram "ciclos 1/3" em 18 numa quarta linha da coluna negativa (h24), com legenda "hospital" no mesmo texto se couber; nunca remover essa contagem.

**Compacto (194):** nome 22 + pill ou "casa x/y" (h32); "Carteira 500" 28 Gold (h36); seis atributos em duas colunas, 3 x 26, só nome e "x/3" 18; rodapé 18 com reserva e "hab. disponível/usada" (h24); margem 12 em cima e embaixo. Toxina e Cortisol levam a contagem de hospital no nome, como hoje: "Toxina (0/3)" (explicada em Regras). Salário aparece no completo e em Regras.

Nos dois layouts, o `Text` chamado `WalletValue` contém **só o número formatado** (ex.: "450"); o rótulo "Carteira" é outro `Text`.

Situação fiscal continua como hoje: nunca exibir nos cartões locais. Manter o nome de objeto `WalletValue`.

**Eventos recentes (`BuildLog`):** altura pelo conteúdo, máximo 6 itens, texto 22, intervalo 12, mais recente em Gold ou com barra lateral. Vazio: 120 de altura, "Nenhum evento ainda. Lance os dados para começar." Resto da coluna livre.

**Banco (`BuildSide`):** valores 28; demais 18; botões do display h46 em linha própria (aumentar o bloco para cerca de 300 e deslocar o log).

## 4. P2

| Tela / onde | Problema | Mudança |
|---|---|---|
| Topo, `BuildTopButtons/BuildTopBarInfo` | Info 18 | Botões 22, h48; info 22: "Rodada 1 · Ano 1 · fecha em 3 rodadas" (moeda já aparece nos valores); "VEZ" 22; conferir que não invade os botões (começam perto de x=968) |
| Setup, `BuildSetup` | "Hab.:" 14; cores só por cor | Linha h120, passo 128; profissão h48, texto 20; habilidade 18, h52; cores 76x48 com nome 18 embaixo; ocupada mostra "em uso" |
| Configurações | Ajuda 18, janela com sobra | Rótulos e opções 22-24; ajuda 22; botões h56; janela com altura do conteúdo |
| Online/lobby, `V4Hud.Online.cs` | Texto 20, estados fracos | Mínimo 22; input de código com placeholder "Código da sala"; "Entrar" desabilitado se vazio (só UI); "Código copiado" após copiar; status em placa: carregando "Aguardando a sala…", erro em Bad com texto, sucesso em Good |
| Regras, `BuildRulesPanel` | Texto 15-17 | Janela 1500x960; corpo 22; títulos 24; altura por `preferredHeight` ou `ScrollRect`; cartões à direita com altura por conteúdo |
| Fiscal, histórico, jogadores, resumo | Texto 15-18; corte silencioso em `y > 770` | Mínimo 22; `ScrollRect` (foco rola até o item); histórico vazio com frase própria; cor do jogador sempre com nome |
| Hospital/moeda | Apoio 20-24 | Corpo 26; motivo de indisponível 22 em placa Panel (Bad direto no card bloqueado fica em 4,5:1, sem folga) |
| Toast e banner, `BuildMatchFrame` | Sobre o tabuleiro e atrás de painéis | Placa opaca ajustada ao texto, oculta quando vazia; camada própria acima de painel/modal sem bloquear clique; toast de erro com prefixo "Erro:" e Bad, duração suficiente para leitura |

## 5. P3

- Fim de jogo: cada jogador em duas linhas (nome/peões; dinheiro/bens), 22; vencedor destacado.
- Transição de 150 ms em modais; respeitar "Animações reduzidas".
- Padronizar texto "MEDIO" para "Médio" usando `DifficultyName`.
- `Screen.safeArea` nas raízes.

## 6. Fluxo, hierarquia e dispositivos

Menu → Setup local ou Entrada online → Lobby → Partida → Fim. Na partida: 1) de quem é a vez e a ação primária (um único botão Gold grande); 2) dinheiro e barras do jogador em foco; 3) banco/cofre; 4) eventos.

Estados obrigatórios: vazio (eventos, histórico, assentos, sem save: não mostrar "Continuar"); carregando (botão "Lançando…"/"Aguardando…" desabilitado com texto legível); erro (texto + cor, junto da ação, com próximo passo); sucesso (toast ou "✓").

- Computador: 1280x720 ou mais, mouse e teclado.
- Tablet horizontal, mínimo 1024x768: pior caso suportado por esta especificação; sem depender de hover.
- Celular: **não atendido** (em 844x390 a escala é cerca de 0,36; 20 ref viram 7 px e os alvos reprovam). Exige layout próprio; registrar `DECISION_REQUIRED` se o online em celular for meta.

## 7. Restrições para quem implementar e aceite

Testes dependem de: textos exatos dos botões ("LANÇAR DADOS", "Selecionar", "INICIAR PARTIDA", "Voltar ao tabuleiro", "Fechar" etc.); rótulo como primeiro `Text` filho do botão; ordem esquerda-direita dos "Selecionar"; objeto `WalletValue`; trechos procurados em textos. Buscar em `Tests/PlayMode/V4` antes de renomear.

Aceite: capturas confiáveis em 1024x768, 1280x720 e 1920x1080 com 2 e 4 jogadores (e 5 cartões); nenhum texto cortado, nenhum abaixo de 18 e descrições com 22 ou mais; texto 4,5:1 (grande 3:1), contornos e foco 3:1; alvos de 46 ref; percurso completo só pelo teclado.
