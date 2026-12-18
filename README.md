# Central Contábil

Aplicativo interno do escritório para organizar empresas, carteiras, obrigações, documentos e
simulações de CBS/IBS. O sistema **organiza, aponta e sugere**: não executa nenhuma operação fiscal
definitiva.

Como funciona:

- **Servidor** (ASP.NET Core, .NET 10, HTTPS): roda em **um** PC do escritório, o "PC do servidor".
- **Aplicativo** (Windows): roda nos PCs dos funcionários e conversa só com o servidor.
- **Banco**: PostgreSQL 19 no PC do servidor (porta 5432), sem Docker.
- **Calculadora CBS/IBS**: a calculadora oficial da Receita, no PC do servidor, rodando à parte.

---

## 1. O que instalar no PC do servidor

| Programa | Para quê | Onde baixar |
|---|---|---|
| **.NET 10 SDK** (x64) | Compilar e rodar o servidor e o aplicativo | https://dotnet.microsoft.com/download/dotnet/10.0 |
| **PostgreSQL 19** | Banco de dados. Na instalação: porta **5432**, usuário **postgres**, e anote a senha | https://www.postgresql.org/download/windows/ |
| **Java 25** (Temurin, JDK) | Só para a calculadora CBS/IBS | https://adoptium.net/temurin/releases/?version=25 |

O antivírus usado é o **Microsoft Defender**, que já vem no Windows.

Nos PCs dos funcionários **não é preciso instalar nada**: o aplicativo publicado já leva tudo junto
(ver a seção 6).

---

## 2. Configurar (uma vez)

1. Copie `.env.example` para `.env` (na mesma pasta).
2. Abra o `.env` no Bloco de Notas e troque `TROQUE_PELA_SUA_SENHA` pela senha do `postgres`
   (nas duas linhas: `DATABASE_URL` e `TEST_DATABASE_URL`).
3. Troque `ADMIN_EMAIL` e `ADMIN_SENHA` (mínimo 10 caracteres). É o seu primeiro acesso.
4. Confira `PG_BIN_DIR` (a pasta `bin` do PostgreSQL, usada pelo backup).

O `.env` tem senhas: **nunca** mande esse arquivo para ninguém nem para o Git (ele já está no `.gitignore`).

---

## 3. Pasta ligada ao GitHub

A pasta do projeto no PC do servidor é uma cópia do repositório
[galarm/Central-contabil](https://github.com/galarm/Central-contabil) (branch `etapa-1`).
Na primeira vez, `ligar-ao-github.bat` liga uma pasta que já existia ao GitHub sem alterar os arquivos
(o histórico antigo vira `.git-antigo`, nada é apagado). Depois, cada atualização chega com
`atualizar-do-github.bat`.

## 3.1 Ordem dos `.bat` na primeira vez

Dê dois cliques, nesta ordem, e espere cada um terminar:

| # | Arquivo | O que faz |
|---|---|---|
| 1 | `compilar.bat` | Compila servidor, aplicativo e testes |
| 2 | `preparar-banco.bat` | Cria o banco, as tabelas, o administrador e dados **fictícios** de exemplo |
| 3 | `testar.bat` | Roda os testes automáticos (opcional, mas recomendado) |
| 4 | `atualizar-e-abrir.bat` | Liga o servidor e abre o aplicativo |

Na primeira vez que o servidor liga, ele cria o certificado HTTPS e o arquivo
`dados-servidor\aplicativo\servidor.json`, que os outros PCs usam para se conectar.

Cada `.bat` escreve o que aconteceu em `logs\` (por exemplo `logs\preparar-banco.log`).

---

## 4. Dia a dia

| Arquivo | Quando usar |
|---|---|
| `atualizar-do-github.bat` | Baixa a versão mais nova do GitHub e testa à parte, **com o servidor ligado**. Só troca de versão se tudo passar. Faz uma cópia do banco logo antes de atualizá-lo (em `backups\antes-de-atualizar\`); se a compilação ou o banco falharem, volta para a versão anterior, volta o banco para a cópia e religa tudo. Guarda só as 10 cópias mais recentes e os 3 bancos de atualização que falhou (`central_contabil_falhou_…`) mais recentes, e escreve no log o que apagou |
| `atualizar-e-abrir.bat` | Depois de qualquer atualização: fecha tudo, compila, liga o servidor e abre o aplicativo |
| `iniciar-servidor.bat` | Liga só o servidor (janela minimizada; fechar a janela desliga) |
| `iniciar-aplicativo.bat` | Abre só o aplicativo neste PC |
| `iniciar-calculadora.bat` | Liga a calculadora CBS/IBS (ver seção 5) |
| `backup.bat` | Backup manual (ver seção 7) |
| `auditar-acessibilidade.bat` | Com o aplicativo aberto, confere se todas as telas têm nomes para leitor de tela (resultado em `logs\acessibilidade.log`) |

O servidor precisa estar ligado para qualquer funcionário usar o aplicativo.

---

## 4.1 Importar empresas de uma planilha

Em **Empresas > Importar planilha** (só administrador):

1. **Baixar planilha-modelo**: colunas Razão social, CNPJ, Regime, Desde (dd/mm/aaaa), Código no Domínio e Responsável.
   Aceita também `.csv` separado por ponto e vírgula.
2. **Escolher planilha…**: a Central mostra uma **prévia** de cada linha, sem gravar nada:
   CNPJ inválido, CNPJ repetido na planilha, empresa já cadastrada, regime desconhecido, data inválida e
   responsável não encontrado são erros (a linha não pode ser importada); falta de responsável é só aviso.
3. Marque as linhas e clique em **Importar**. Só as marcadas são gravadas, depois de validadas de novo.
   Se alguma ficou com erro nesse meio-tempo, nada é gravado. Cada empresa importada fica no Registro de atividades.

## 4.2 Feriados e vencimentos

Em **Administração > Feriados** (só administrador) ficam os feriados nacionais, estaduais (ex.: MT) e
municipais (ex.: Cuiabá/MT). Os **nacionais de 2027** já vêm cadastrados; Carnaval e Corpus Christi são
ponto facultativo e não entram (inclua à mão se o escritório quiser tratá-los como feriado).

- Sábado, domingo e **qualquer feriado cadastrado** não são dias úteis: o vencimento é antecipado ou
  postergado conforme a regra do catálogo ("manter" não mexe).
- Ao incluir, alterar ou excluir um feriado, os vencimentos das obrigações **pendentes** são recalculados
  na hora (as concluídas não mudam) e cada mudança vai para o Registro de atividades.
- Os feriados de cada ano novo precisam ser cadastrados (a lista oficial sai no fim do ano anterior).

## 5. Calculadora CBS/IBS (Simples Nacional)

A tela **Simulação CBS/IBS** usa a calculadora oficial da Receita
([calculadora-rtc-simples-nacional](https://github.com/ReceitaFederal/calculadora-rtc-simples-nacional)).
Ela **não** fica dentro deste projeto: é baixada para a pasta ao lado (`CALCULADORA_DIR` no `.env`)
e roda só neste PC (`127.0.0.1:8082`).

1. Instale o **Java 25**. A versão 1.0.2 da calculadora exige o 25 (está no `pom.xml` dela).
2. `preparar-calculadora.bat`: baixa a versão conferida, monta o banco dela e compila (uma vez; demora alguns minutos).
3. `iniciar-calculadora.bat`: liga a calculadora (janela minimizada). Faça isso cada vez que ligar o PC.
4. `validar-calculadora.bat` (opcional): chama a calculadora e grava as respostas em `logs\validacao-calculadora\`.

**Alíquotas efetivas:** na própria tela da simulação, as alíquotas de CBS e IBS (por anexo, com o fator r e o
sublimite) podem ser **guardadas por empresa e competência**. Ao escolher a empresa e a data, a Central preenche a grade
com as da competência; se não houver, usa as da competência anterior mais recente e avisa. Dá para editar antes de calcular
e guardar de novo (o antes e o depois ficam no registro). A Central não calcula a alíquota efetiva: o escritório informa.

Se a calculadora estiver desligada, a tela avisa e todo o resto da Central continua funcionando.
Toda simulação fica no histórico da empresa e não pode ser alterada nem apagada.
É sempre uma **simulação**: nada é lançado nem enviado à Receita.

---

## 6. Usar em outros PCs do escritório

**No PC do servidor (uma vez):**

1. Deixe o servidor ligado pelo menos uma vez (ele cria o `servidor.json`).
2. Rode `liberar-firewall.bat`. O Windows pergunta se permite (é preciso ser administrador).
   Ele abre **só** a porta do servidor (`SERVIDOR_PORTA`, padrão 5443), **só** para a rede local e
   **só** em rede Privada/Domínio. O banco e a calculadora continuam fechados.
   No fim, ele mostra o nome e o IP deste PC (resultado em `logs\firewall.log`).
3. Se ele avisar que a rede está como **Pública**, mude para **Privada** em
   Configurações > Rede e Internet > (sua rede) > Propriedades.
4. Rode `publicar-aplicativo.bat`. Ele gera `publicado\CentralContabil-aplicativo.zip`.

**Em cada PC de funcionário:**

1. Copie o `CentralContabil-aplicativo.zip` (pen drive ou pasta compartilhada) e extraia.
2. Dê dois cliques em `instalar.bat` (não precisa ser administrador).
   Ele instala em `%LOCALAPPDATA%\Programs\CentralContabil`, cria o atalho **Central Contábil**
   na Área de Trabalho e no Menu Iniciar e testa se o servidor responde.
3. Abra pelo atalho e entre com o usuário do funcionário.

**Para atualizar** os outros PCs depois de uma versão nova: rode de novo o `publicar-aplicativo.bat`
e o `instalar.bat` em cada PC (ele substitui o programa e mantém os atalhos).

**Se não conectar:** o servidor está ligado? o `liberar-firewall.bat` foi rodado? os PCs estão na
mesma rede? Se o nome do servidor não for encontrado, abra o `servidor.json` no Bloco de Notas,
troque o nome pelo IP mostrado pelo `liberar-firewall.bat` (ex.: `https://192.168.0.10:5443`) e rode
o `instalar.bat` de novo. O `servidor.json` não tem senha nem chave: só o endereço e a impressão digital
do certificado, que o aplicativo usa para recusar qualquer servidor falso.

---

## 7. Backup e restauração

### Backup diário automático

1. No `.env`, preencha `BACKUP_COPIA_DIR` com uma pasta **fora deste computador** (veja abaixo).
2. Rode `agendar-backup.bat` (uma vez). Ele cria no Agendador de Tarefas do Windows a tarefa
   **"Central Contábil - backup diário"**, todo dia às 19:00 (outro horário: `agendar-backup.bat 20:30`;
   tirar: `agendar-backup.bat remover`). Se o PC estiver desligado nesse horário, o backup roda assim que ele for ligado.
3. Cada dia, `backup-diario.bat` salva o **banco** e a **pasta de arquivos** em `backups\diario\AAAAMMDD_HHMMSS\`,
   **confere** se a cópia do banco abre e copia tudo para `BACKUP_COPIA_DIR\CentralContabil-backups\`, conferindo os tamanhos.
4. O resultado de cada dia fica em `logs\backup-diario.log`: `BACKUP_OK`, `BACKUP_LOCAL_OK_COPIA_FORA_FALHOU` ou `BACKUP_FALHOU`.
   Dê uma olhada nesse arquivo toda semana.

Os backups antigos **não são apagados** automaticamente (não há política de retenção aprovada); acompanhe o espaço em disco.

### Guardar uma cópia fora deste computador

Um backup que fica só no mesmo PC some junto com ele (defeito no disco, roubo, vírus de sequestro). Escolha pelo menos um:

- **HD externo** ligado no PC do servidor: `BACKUP_COPIA_DIR=E:\Backups`. Melhor ainda: dois HDs, trocados toda semana,
  com um deles guardado fora do escritório.
- **Pasta sincronizada com a nuvem** do escritório (OneDrive, Google Drive para computador):
  `BACKUP_COPIA_DIR=C:\Users\<usuario>\OneDrive\Backups`. O próprio programa da nuvem envia a cópia.
- Os backups têm **dados de clientes**: use só contas e discos do escritório, com senha, nunca contas pessoais.
- **Teste a restauração** uma vez por mês num computador de teste (`restaurar.bat`): backup que nunca foi restaurado não está provado.

### Backup manual e restauração

`backup.bat` faz um backup na hora, em `backups\AAAAMMDD_HHMMSS\`. Para salvar em outro disco: `backup.bat D:\Backups`
(pelo Prompt de Comando).

Para restaurar (com o servidor desligado):

```
restaurar.bat "backups\diario\20270115_190000"
```

Ele pede para digitar `RESTAURAR` antes de mexer em qualquer coisa. A pasta de arquivos atual não é apagada: ela é
renomeada para `armazenamento_antes_da_restauracao_...`.

Nenhum documento é apagado automaticamente: não existe política de retenção aprovada.

---

## 8. Testes automáticos

`testar.bat` roda todos os testes e escreve o resultado em `logs\testar.log`
(termina com `TESTES_OK` ou `TESTES_FALHARAM`).

Os testes usam **outro banco** (`TEST_DATABASE_URL`), que é apagado e recriado a cada execução;
o banco do escritório não é tocado. Todos os dados dos testes são fictícios.

---

## Estrutura do código

| Pasta | O que tem |
|---|---|
| `src/CentralContabil.Servidor` | API, acesso por carteira, documentos e antivírus, obrigações, auditoria, simulações, backup |
| `src/CentralContabil.App` | Telas do aplicativo (tema escuro, fonte Poppins em `Fontes/`) |
| `src/CentralContabil.Dominio` | Contratos compartilhados entre servidor e aplicativo |
| `tests/CentralContabil.Testes` | Testes automáticos |
| `ferramentas/` | Scripts PowerShell usados pelos `.bat` |

Cores e estilos ficam só em `src/CentralContabil.App/App.xaml` (ver `DESIGN_SYSTEM.md`).
`limpar-versao-antiga.bat` apaga da pasta e do banco as sobras da primeira versão (só dados fictícios).

## Regras do projeto

- Nenhuma senha, token ou chave no código: tudo no `.env`. Nunca registrar segredos em logs.
- Sem dados reais de clientes durante o desenvolvimento: o seed cria dados fictícios.
- Arquivo que não passou no antivírus (ou com o antivírus indisponível) fica em quarentena.
- Nenhuma exclusão automática de documentos sem política de retenção aprovada.
- Trabalho em branch (`etapa-1`), nunca commit direto na `main`.

Não vão para o Git: `.env`, `dados-servidor/` (certificado e chave), `logs/`, `armazenamento/`, `backups/`.
