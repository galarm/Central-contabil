# Central Contábil — Design System

Este arquivo registra as decisões visuais do aplicativo (WPF, Windows). Toda mudança de cor, fonte, tema ou
componente deve ser registrada aqui. Cada decisão tem um **status**:

- **Aprovada**: confirmada pelo responsável do escritório.
- **Proposta**: em uso, mas aguardando aprovação. Pode ser revertida.
- **Pendente**: não implementada; depende de aprovação.

> Histórico: este arquivo foi criado em 17/12/2026, na reformulação visual. Antes disso não existia
> documento de design. O pedido de reformulação citava um `DESIGN_SYSTEM.md` com tema claro como padrão,
> mas esse arquivo nunca existiu neste projeto.

---

## 1. Cores

| Nome  | Hex       | Papel |
|-------|-----------|-------|
| Navy  | `#131B2B` | Fundo de todas as janelas, do menu e dos painéis suspensos |
| Slate | `#2F4A63` | Divisórias, linha selecionada/realçada, item ativo do menu, contador, dica (tooltip), aviso de sucesso |
| Teal  | `#5B91A3` | Texto secundário (descrições, metadados, rótulos), bordas de campos, ícones, botão principal com o mouse em cima |
| Mint  | `#CFEAE0` | Texto principal, botão principal, foco do teclado, item selecionado, números que pedem atenção |

**Status: Aprovada** (paleta oficial). Regras:

- Nenhuma outra cor no aplicativo. O teste `PaletaTestes.SoUsaAsQuatroCoresDaPaleta` falha se aparecer
  qualquer hex fora da tabela, cor por nome (`White`, `Red`…) ou cor montada no código.
- Sem gradientes, transparências decorativas, sombras ou brilhos.
- Os apelidos usados nas telas (`Fundo`, `Texto`, `TextoSuave`, `Borda`…) são só nomes de papéis. Todos
  apontam para uma das 4 cores acima (ver `App.xaml`).

### 1.1 Contraste (WCAG 2.1)

Verificado automaticamente em `PaletaTestes.ParesUsadosTemContrasteSuficiente`.

| Texto / elemento | Fundo | Contraste | Uso |
|---|---|---|---|
| Mint  | Navy  | 13,5 : 1 | texto principal |
| Teal  | Navy  | 4,9 : 1  | texto secundário (AA para texto normal) |
| Mint  | Slate | 7,2 : 1  | texto sobre seleção, item ativo, dica, aviso |
| Navy  | Mint  | 13,5 : 1 | texto do botão principal |
| Navy  | Teal  | 4,9 : 1  | botão principal com o mouse em cima |
| Teal (borda) | Navy | 4,9 : 1 | borda de campos (mínimo 3:1 para componentes) |
| **Teal** | **Slate** | **2,6 : 1 — reprovado** | **proibido**: nenhum texto Teal sobre fundo Slate |

Por causa da última linha, as linhas de lista do Painel não mudam de fundo ao passar o mouse: aparece só
um fio Mint à esquerda. As tabelas mudam o fundo para Slate, mas todo o texto delas é Mint.

### 1.2 Cores semânticas (vermelho, amarelo, verde) — **Pendente**

A versão anterior usava vermelho, amarelo e verde para atrasado, alerta e sucesso. Essas cores **não
eram aprovadas** e foram removidas. Hoje, sem elas:

- **Atrasada / com problema / aguardando triagem**: a linha aparece em **negrito**, e a coluna "Situação"
  diz o estado por escrito.
- **Avisos importantes**: fio Mint à esquerda e texto em negrito. Avisos informativos usam fio Teal.
- **Números do painel**: zero aparece em Teal (calmo); acima de zero, em Mint (destaque).
- **Ações destrutivas** (ex.: "Remover"): botão de contorno igual aos outros; a confirmação acontece no
  diálogo.

Proposta para decisão futura: uma única cor de "atenção" para atrasos e bloqueios do antivírus, testada
para contraste ≥ 4,5:1 sobre Navy. Não implementar sem aprovação.

## 2. Tema

**Status: Proposta.** Tema escuro (fundo Navy) é o padrão e o único tema.

- Motivo: o responsável pediu diretamente, em 17/12/2026: "faz ele ser em um tema escuro por padrão".
- A especificação original da Etapa 1 pedia fundo claro.
- O pedido de reformulação visual diz para não tornar o escuro definitivo sem aprovação. Por isso esta
  decisão fica como **Proposta** até ser confirmada.
- Um tema claro **não** foi construído. Seria "infraestrutura para o futuro". Se for aprovado, a troca
  fica concentrada em `App.xaml`, porque as telas usam só os papéis da seção 1.
- A barra de título do Windows acompanha o tema: Navy com texto Mint no Windows 11, e escura no Windows 10.

## 3. Tipografia

**Fonte: Segoe UI (fonte do sistema). Status: Aprovada por padrão.** Nenhuma fonte nova foi escolhida.
Trocar a fonte exige aprovação.

| Papel | Tamanho | Peso | Cor | Estilo em `App.xaml` |
|---|---|---|---|---|
| Número de destaque (painel: prazos) | 40 | Light | Mint/Teal | `NumeroPrincipal` (PainelPagina) |
| Número secundário (painel: documentos) | 28 | Light | Mint/Teal | `NumeroSecundario` |
| Título da página | 24 | SemiBold | Mint | `Titulo` |
| Título de seção | 15 | SemiBold | Mint | `Secao` |
| Corpo | 14 | Regular | Mint | padrão da janela |
| Descrição da página | 13,5 | Regular | Teal | `Subtitulo` (largura máx. 700) |
| Metadado (datas, empresa, autor) | 12,5 | Regular | Teal | `Meta`, `Suave` |
| Rótulo de campo | 12 | SemiBold | Teal | `Rotulo` |
| Sobrelinha (grupo, contexto da página) | 11 | SemiBold, MAIÚSCULAS | Teal | `Sobrelinha` |

- **Números tabulares** em todo o aplicativo (`Typography.NumeralAlignment = Tabular`), para que datas,
  CNPJs e contagens alinhem nas colunas.
- Só os títulos de página são grandes. Seções usam 15, e a hierarquia vem de peso e cor, não de tamanho.
- Espaçamento entre letras: o WPF não oferece esse ajuste para texto comum, então não é usado.

## 4. Espaçamento e layout

- Escala: 4 · 8 · 14 · 16 · 22 · 28 · 40 · 48.
- Conteúdo com margem de 48 (28 na janela estreita) e largura máxima de 1240, centralizado.
- Blocos de conteúdo (`Cartao`) **não têm caixa**: sem fundo, sem borda, separados por 40 de espaço. O título
  do bloco (`CabecalhoCartao`) tem um fio Slate abaixo.
- Sem cartões dentro de cartões. Sem ícones dentro de quadradinhos decorativos.

### Menu lateral
- Mesmo fundo do conteúdo, separado só por um fio Slate à direita. A marca aparece só como texto.
- Item ativo: bloco Slate discreto, texto Mint em SemiBold. Passar o mouse: texto Mint.
- "ADMINISTRAÇÃO" como sobrelinha, visível só para administradores.
- A área do usuário é parte do menu: fio acima, iniciais, nome, perfil e três ações só com ícone.
- **Responsivo:** abaixo de 1100 px de largura o menu mostra só os ícones (68 px). Os nomes aparecem na
  dica ao passar o mouse e continuam disponíveis para leitores de tela.

### Painel
1. Data, saudação e ação principal ("Enviar documento").
2. Faixa única com 4 números entre dois fios. Os prazos aparecem maiores que os de documentos. Cada número
   é clicável.
3. Uma frase-resumo que diz o que pede atenção agora, calculada a partir dos mesmos números da faixa.
4. Aviso de empresas sem responsável, só quando existe.
5. Duas colunas: à esquerda, prazos, documentos e empresas com pendências; à direita, o resumo por
   responsável e as atividades recentes (as 8 últimas, formato compacto). Abaixo de 860 px a coluna da
   direita desce para baixo da principal.
6. O que está vazio vira **uma frase**, e o bloco vazio some.

## 5. Componentes (um por função)

| Componente | Estilo | Uso |
|---|---|---|
| Botão principal | `Button` (implícito) | 1 por tela, a ação mais importante |
| Botão secundário | `BotaoSecundario` | filtrar, pesquisar, salvar em formulários internos |
| Botão pequeno | `BotaoPequeno` | ações dentro de tabelas (Concluir, Reabrir, Remover) |
| Botão de texto | `BotaoTexto` | Voltar, "Ver registro completo →" |
| Botão de ícone | `BotaoIcone` | ações da área do usuário (sempre com nome acessível e dica) |
| Item de menu | `BotaoMenu` | menu lateral |
| Indicador | `Indicador` | números clicáveis do painel |
| Abas | `Aba` | sublinhado Mint no ativo, sem caixa |
| Campo / senha / seleção / data | implícitos | borda Teal, borda Mint de 2 px no foco, cantos de 6 |
| Calendário | `Calendario` | mesmo visual dos campos (substitui o calendário branco do Windows) |
| Caixa de marcar | implícito | quadrado com contorno Teal; marcado em Mint |
| Tabela | `DataGrid` (implícito) | cabeçalho 11 Teal, linhas de 40, fios Slate. Selecionada: fundo Slate + fio Mint |
| Lista navegável | `ListaNavegavel` | listas do painel; clique ou Enter abre |
| Aviso | `Mensagem` / `MensagemAtencao` | fio à esquerda, sem caixa |
| Contador | `Etiqueta` | número de documentos na triagem |
| Seção expansível | `Expander` (implícito) | seta + texto, sem círculo |
| Aviso de sucesso (toast) | em `PrincipalJanela` | canto inferior direito, some em 4 s, lido por leitores de tela |
| Carregando | em `PrincipalJanela` | fio de 2 px no topo do conteúdo |
| Linha do tempo | `ItemAtividade` / `ItemAtividadeCompacto` | completa (data à esquerda) e compacta (painel) |

Os diálogos de confirmação e erro continuam sendo os do Windows (`MessageBox`). Eles não seguem o tema.
Trocá-los por diálogos próprios fica como proposta futura.

## 6. Interação e movimento

- Ao passar o mouse: troca de cor imediata, sem animação de cor.
- Foco do teclado: contorno Mint de 1,5 px em botões, abas, caixas de marcar e itens de lista; borda Mint
  de 2 px nos campos.
- Troca de página: a página entra com um deslize de 8 px e fade em 160 ms.
- **Movimento reduzido:** se o Windows estiver com "Efeitos de animação" desligados
  (`SystemParameters.ClientAreaAnimation`), não há nenhuma animação. O carregamento vira um fio parado.
- Atalhos: **F5** atualiza a tela; **Alt + ←** volta.

## 7. Acessibilidade

- Todo botão só com ícone tem `AutomationProperties.Name`.
- Campos recebem automaticamente o nome do rótulo acima deles (`TemaEscuro.NomearCampo`).
- Linhas de tabela e lista têm nome legível, por exemplo "DAS, Padaria…, vence 20/12/2026, Atrasada", e
  não o nome técnico da classe.
- O contador do menu entra no nome: "Documentos, 2 aguardando triagem".
- Auditoria: `auditar-acessibilidade.bat` percorre todas as telas pela UI Automation do Windows (a mesma
  interface que o NVDA e o Narrador usam) e lista controles sem nome. É o equivalente, para Windows, ao
  axe-core da web, que não se aplica a um aplicativo WPF.

## 8. Decisões pendentes de aprovação

1. **Tema escuro como padrão definitivo** (seção 2).
2. **Cor semântica de atenção/perigo** (seção 1.2), ou manter só negrito e fios.
3. **Diálogos próprios** no lugar dos diálogos do Windows (seção 5).
