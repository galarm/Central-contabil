# Central Contábil — Design System

Este arquivo registra as decisões visuais do aplicativo (WPF, Windows). Toda mudança de cor, fonte, tema ou
componente deve ser registrada aqui. Cada decisão tem um **status**:

- **Aprovada**: confirmada pelo responsável do escritório.
- **Proposta**: em uso, mas aguardando aprovação. Pode ser revertida.
- **Pendente**: não implementada; depende de aprovação.

> Histórico: criado em 17/12/2026 na reformulação visual (paleta Navy/Slate/Teal/Mint, Segoe UI). No
> mesmo dia, trocado para o tema preto com Poppins, a pedido do responsável.

---

## 1. Cores

**Status: Aprovada** (definida pelo responsável em 17/12/2026). Tema preto e grafite, sem azul no fundo.
A paleta anterior (Navy `#131B2B` e Slate `#2F4A63`) foi removida.

Todas as cores ficam num único lugar, `App.xaml`, com nomes por função. As telas usam só esses nomes.

| Nome | Hex | Uso |
|---|---|---|
| `Fundo` | `#0A0A0B` | Fundo da janela; texto do botão principal |
| `Superficie` | `#141416` | Menu lateral, cartões, tabelas, janelas de diálogo, listas suspensas |
| `SuperficieElevada` | `#1E1E21` | Mouse em cima, item selecionado, campos de texto, linha em destaque, dicas |
| `Borda` | `#2C2C31` | Bordas e divisórias |
| `Texto` | `#EDEDEF` | Texto principal |
| `TextoSecundario` | `#A1A1A8` | Rótulos, descrições, cabeçalho de tabela, itens inativos do menu |
| `Destaque` | `#6FA8BA` | Botão principal, links, foco do teclado, barra do item ativo do menu, "ADMINISTRAÇÃO", item ativo de abas e listas |
| `Mint` | `#CFEAE0` | Contadores (ex.: triagem), botão principal com o mouse em cima. Nunca texto comum |
| `Sucesso` | `#5FBF8A` | Concluído, limpo, envio liberado |
| `Atencao` | `#E3B341` | Vence em breve, aguardando antivírus, aguardando identificação |
| `Erro` | `#EF6B63` | Atrasado, ameaça, recusado, com problema, erro de login |

Regras:

- As cores de situação (`Sucesso`, `Atencao`, `Erro`) aparecem só em textos, etiquetas, ícones e no fio
  dos avisos, nunca como fundo grande.
- Na tabela, só o texto da coluna Situação/Status recebe a cor (`TextoSituacao`); a linha inteira fica em
  peso Medium quando pede atenção.
- O teste `PaletaTestes` falha se aparecer:
  - cor fora da tabela;
  - cor escrita direto fora do `App.xaml`;
  - cor por nome (`White`, `Red`…) ou cor montada no código.
- O mesmo teste confere o contraste: todo texto da paleta sobre `Fundo`, `Superficie` e `SuperficieElevada`
  tem pelo menos 4,5:1 (o menor é `Erro` sobre `SuperficieElevada`, 5,5:1). Também confere o texto do botão
  principal (`Fundo` sobre `Destaque`: 7,5:1).
- `Borda` é decorativa (1,4:1 sobre o fundo). Os campos se distinguem pelo fundo `SuperficieElevada`, e o
  foco ganha borda `Destaque` de 2 px.

## 2. Tema

**Status: Aprovada.** Tema escuro (preto e grafite) é o padrão e o único tema. A barra de título do Windows
fica na cor `Fundo` com o texto na cor `Texto` (Windows 11).

## 3. Tipografia

**Fonte: Poppins. Status: Aprovada.** É embutida no aplicativo, em
`src/CentralContabil.App/Fontes` (Regular, Medium e SemiBold, licença SIL OFL 1.1 em `OFL-Poppins.txt`), e
usada pelo nome `pack://application:,,,/Fontes/#Poppins`. Os PCs não precisam instalar nada. Os ícones
continuam com Segoe Fluent Icons / Segoe MDL2 Assets.

| Peso | Uso |
|---|---|
| Regular | Textos, tabelas, campos, números do painel |
| Medium | Menu, botões, abas, rótulos, cabeçalhos de tabela, sobrelinhas |
| SemiBold | Só títulos (página, seção, nome do app) |

| Papel | Tamanho | Estilo em `App.xaml` |
|---|---|---|
| Número de destaque (painel) | 38 / 28 | `NumeroPrincipal` / `NumeroSecundario` (PainelPagina) |
| Título da página | 24 | `Titulo` |
| Título de seção | 15 | `Secao` |
| Corpo | 14 | padrão da janela |
| Descrição da página | 13,5 | `Subtitulo` |
| Metadado | 12,5 | `Meta`, `Suave` |
| Rótulo de campo | 12 | `Rotulo` |
| Sobrelinha | 11, maiúsculas | `Sobrelinha` |

**Números nas tabelas — decisão pendente.** A Poppins tem algarismos de larguras diferentes (o "1" é
quase metade do "0") e não oferece a variante de largura fixa (`tnum`). Por isso, datas e valores em coluna
não ficam perfeitamente alinhados entre linhas. Hoje continua tudo em Poppins. Ver seção 8.

Larguras ajustadas para a Poppins, que é mais larga que a Segoe UI: menu lateral de 236 para 252 px e
colunas fixas de tabelas (CNPJ, regime, competência, vencimento, situação, canal, tipo, perfil).

## 4. Espaçamento e layout

- Escala: 4 · 8 · 14 · 16 · 22 · 28 · 40 · 48.
- Conteúdo com margem de 48 (28 na janela estreita) e largura máxima de 1240, centralizado.
- Blocos de conteúdo (`Cartao`) ficam sobre `Superficie`, com borda `Borda` e cantos de 10. O título do
  bloco (`CabecalhoCartao`) tem um fio `Borda` abaixo. O Painel não usa cartões: faixa de números e listas.
- Sem cartões dentro de cartões. Sem ícones dentro de quadradinhos decorativos.

### Menu lateral
- Superfície própria (`Superficie`), separada do conteúdo por um fio `Borda`. A marca aparece só como texto.
- Item ativo: fundo `SuperficieElevada`, texto `Texto` e barra `Destaque` de 3 px à esquerda. Mouse em cima: texto `Texto`.
- "ADMINISTRAÇÃO" como sobrelinha na cor `Destaque`, visível só para administradores.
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
| Abas | `Aba` | sublinhado `Destaque` no ativo, sem caixa |
| Campo / senha / seleção / data | implícitos | fundo `SuperficieElevada`, borda `Borda`, borda `Destaque` de 2 px no foco, cantos de 6 |
| Calendário | `Calendario` | mesmo visual dos campos (substitui o calendário branco do Windows) |
| Caixa de marcar | implícito | quadrado com contorno `TextoSecundario`; marcado em `Destaque` |
| Tabela | `DataGrid` (implícito) | cabeçalho 11 `TextoSecundario`, linhas de 40, fios `Borda`. Selecionada: fundo `SuperficieElevada` + fio `Destaque`; situação colorida só no texto |
| Lista navegável | `ListaNavegavel` | listas do painel; clique ou Enter abre |
| Aviso | `Mensagem`, `MensagemAtencao`, `MensagemErro`, `MensagemSucesso` | fio à esquerda na cor da situação, sem caixa |
| Contador | `Etiqueta` | número de documentos na triagem |
| Seção expansível | `Expander` (implícito) | seta + texto, sem círculo |
| Aviso de sucesso (toast) | em `PrincipalJanela` | canto inferior direito, some em 4 s, lido por leitores de tela |
| Carregando | em `PrincipalJanela` | fio de 2 px no topo do conteúdo |
| Linha do tempo | `ItemAtividade` / `ItemAtividadeCompacto` | completa (data à esquerda) e compacta (painel) |

Os diálogos de confirmação e erro continuam sendo os do Windows (`MessageBox`). Eles não seguem o tema.
Trocá-los por diálogos próprios fica como proposta futura.

## 6. Interação e movimento

- Ao passar o mouse: troca de cor imediata, sem animação de cor.
- Foco do teclado: contorno `Destaque` de 1,5 px em botões, abas, caixas de marcar e itens de lista; borda
  `Destaque` de 2 px nos campos.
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

1. **Algarismos das tabelas** (seção 3). Opções:
   - manter a Poppins (desalinha um pouco);
   - usar outra fonte só nas colunas de números;
   - alinhar as colunas de valores à direita.
2. **Diálogos próprios** no lugar dos diálogos do Windows (seção 5).
