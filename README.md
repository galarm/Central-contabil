# Central Contábil — Etapa 1

App interno do escritório: o funcionário abre e vê na hora o que precisa de atenção.
Nesta etapa: **login com e-mail e senha, empresas e carteira, documentos (envio manual com quarentena e antivírus), triagem, obrigações, painel, registro de atividades e backup.**

> Tudo roda no seu computador (Windows), sem Docker. Os dados de teste são **fictícios**.

---

## 1. O que você precisa ter instalado

| Programa | Como conferir | Observação |
|---|---|---|
| Node.js LTS (22 ou mais novo) | `node -v` | https://nodejs.org |
| PostgreSQL 19 | Serviço "postgresql-x64-19" rodando | Porta 5432, usuário `postgres` |
| Git | `git --version` | |
| Microsoft Defender | Já vem no Windows | Usado pelo app para verificar os arquivos |

> **Atalho:** na pasta do projeto há arquivos `.bat` que fazem tudo com dois cliques:
> `instalar.bat` → preencha as senhas no `.env` → `preparar-banco.bat` → `iniciar.bat` (use este no dia a dia).
> `testar.bat` roda os testes. O que cada um fez fica registrado na pasta `logs`.

Os comandos abaixo são digitados no **PowerShell**, dentro da pasta do projeto
(ex.: `cd C:\Projetos\central-contabil`).

## 2. Passo a passo da primeira vez

### 2.1 Instalar as dependências
```powershell
npm install
```

### 2.2 Criar o arquivo `.env` (configurações e senhas)
```powershell
copy .env.example .env
notepad .env
```
No Bloco de Notas, troque:
- `TROQUE_PELA_SUA_SENHA` (aparece **duas vezes**) pela senha do usuário `postgres` que você definiu ao instalar o PostgreSQL;
- `ADMIN_EMAIL` e `ADMIN_SENHA`: o seu login de administrador (senha com 10 caracteres ou mais);
- `SEED_SENHA_COLABORADORES`: senha dos dois colaboradores **fictícios** de teste;
- `PG_BIN_DIR`: confira se a pasta `C:\Program Files\PostgreSQL\19\bin` existe no seu computador.

Salve e feche. **Nunca** envie o `.env` para ninguém nem para o Git (ele já está no `.gitignore`).
Se a senha do banco tiver caracteres especiais (`@ : / # ?`), troque-os por códigos: `@` → `%40`, `#` → `%23`, `:` → `%3A`, `/` → `%2F`, `?` → `%3F`.

### 2.3 Criar o banco, as tabelas e os dados de teste
```powershell
npm run db:criar     # cria os bancos central_contabil e central_contabil_teste
npm run db:migrar    # cria as tabelas
npm run seed         # cria o admin + dados FICTÍCIOS (6 empresas, 2 colaboradores, regras de exemplo)
```

### 2.4 Iniciar o app
Para usar no dia a dia (mais rápido):
```powershell
npm run build
npm start
```
Abra **http://localhost:3000** e entre com o `ADMIN_EMAIL` e a `ADMIN_SENHA` do `.env`.
Para parar o app, aperte `Ctrl + C` na janela do PowerShell.

Durante o desenvolvimento (recarrega sozinho quando o código muda): `npm run dev`.

### 2.5 Rodar os testes automáticos
```powershell
npm test
```
Os testes usam o banco `central_contabil_teste`, que é **apagado e recriado** toda vez. Nunca aponte
`TEST_DATABASE_URL` para o banco principal (o teste se recusa a rodar se o nome não tiver "teste").

## 3. Primeiro uso, na ordem

1. **Usuários** → crie os funcionários (perfil *colaborador* ou *administrador*).
2. **Empresas → Nova empresa** → razão social, CNPJ (aceita o formato novo alfanumérico), regime e desde quando.
3. Na tela da empresa: **Atribuir funcionário** (carteira) e **Adicionar contato** autorizado.
   Ou use **Carteira** para atribuir várias empresas de uma vez.
4. **Catálogo de obrigações** → revise as regras de EXEMPLO (os prazos foram colocados só para teste) e cadastre as suas.
5. **Obrigações → Gerar** para a competência desejada. Pode gerar de novo, porque nada é duplicado.
6. **Enviar documento**: escolha a empresa ou deixe em branco para ir à **Triagem**.

### Quem vê o quê
- **Administrador**: tudo.
- **Colaborador**: só as empresas da carteira dele ou liberadas a ele, com documentos, obrigações e
  atividades dessas empresas. Documentos sem empresa aparecem só para quem os registrou (e para o admin).
  A regra fica em um único lugar (`src/modulos/acesso/regras.ts`) e é usada por todas as consultas.
  Os testes provam que um colaborador não vê empresa de outro.

## 4. Como os arquivos são protegidos

1. O arquivo é gravado em `armazenamento\quarentena`, fora da pasta pública do site, com um nome interno (não o nome original).
2. O tipo real é conferido pelo **conteúdo**: um `.exe` renomeado para `.pdf` é recusado. Aceitos: pdf, png, jpg, docx, xlsx, xml, csv, txt, ofx. O tamanho máximo fica em `MAX_UPLOAD_MB`.
3. O **Microsoft Defender** verifica o arquivo (`MpCmdRun.exe -Scan -ScanType 3 -File ... -DisableRemediation`).
4. Só arquivos **limpos** vão para `armazenamento\definitivo` e podem ser baixados.
   Arquivo com ameaça, recusado ou **com o antivírus indisponível** fica em quarentena e não pode ser baixado.
   Quando o antivírus volta, o admin usa **Verificar novamente** na tela do documento.
5. Arquivos iguais (mesmo SHA-256) geram um aviso de duplicata.
6. Nenhum documento é apagado automaticamente. Isso só vai acontecer depois que uma política de retenção for aprovada.

> Para trocar de antivírus no futuro, crie uma classe que implemente a interface em
> `src/modulos/documentos/antivirus/tipos.ts`.

### Teste com o arquivo EICAR (prova de que o antivírus bloqueia)
O EICAR é um arquivo de teste inofensivo que todo antivírus reconhece como ameaça.
1. Crie no Bloco de Notas um arquivo `eicar.txt` com a linha publicada em https://www.eicar.org (seção *Download Anti Malware Testfile*).
   O próprio Defender pode apagá-lo assim que você salvar. Nesse caso, desative a proteção em tempo real **por 1 minuto** só para criar o arquivo,
   ou baixe-o direto pelo navegador quando for enviar.
2. Em **Enviar documento**, envie o `eicar.txt`.
3. Esperado: mensagem **"NÃO foi liberado (Bloqueado (ameaça))"**. O documento fica *Com problema*, em quarentena e sem download.
   Se o Defender remover o arquivo no momento em que o app o grava, o app registra o bloqueio do mesmo jeito.

## 5. Backup e restauração

**Fazer backup** (banco + pasta de arquivos):
```powershell
npm run backup                              # salva em .\backups\AAAAMMDD_HHMMSS
npm run backup -- "D:\Backups\Central"      # ou em outra pasta/disco
```
Faça backup pelo menos uma vez por dia e **guarde uma cópia fora deste computador** (HD externo ou nuvem
da empresa). O backup contém dados de clientes, então guarde-o protegido.

**Restaurar** (substitui o banco e os arquivos atuais):
1. Pare o app (`Ctrl + C`).
2. `npm run restaurar -- "backups\20261217_101500"`
3. Digite `RESTAURAR` para confirmar. A pasta de arquivos atual não é apagada: ela é guardada ao lado com o nome
   `armazenamento_antes_da_restauracao_...`.

Dica: para automatizar, crie uma tarefa no **Agendador de Tarefas do Windows** que rode `npm run backup` na pasta do projeto todo dia.

## 6. Acesso pela rede do escritório

Com `COOKIE_SEGURO=true` (padrão e recomendado), o login só funciona por **HTTPS** ou por `http://localhost`.
Se outros computadores abrirem pelo IP (`http://192.168.x.x:3000`), o login **não** vai funcionar. Isso é proposital,
porque sem HTTPS a senha e a sessão trafegam sem criptografia na rede. O caminho certo é a **Etapa 3** (servidor com HTTPS).
Se precisar testar na rede antes disso, você pode usar `COOKIE_SEGURO=false` temporariamente, sabendo desse risco.

## 7. Estrutura do código

```
src/
  app/                  telas (Next.js App Router) e ações dos formulários
  componentes/          peças de tela reutilizadas (formulário, linha do tempo, etiquetas, menu)
  db/                   esquema do banco (Drizzle) e conexão
  lib/                  .env validado, datas, erros
  modulos/
    acesso/             REGRA CENTRAL de acesso por empresa
    auditoria/          registro de atividades (só inserção — o banco bloqueia UPDATE/DELETE)
    empresas/           cadastro, CNPJ, histórico de regime, carteira, contatos
    documentos/         envio, quarentena, tipo real, antivírus, status, triagem, download
    obrigacoes/         catálogo, vencimentos, geração mensal
    dashboard/          dados do painel
    usuarios/           senha (scrypt), sessão, usuários
drizzle/                migrações versionadas (SQL)
scripts/                criar banco, migrar, seed, backup, restaurar
testes/                 testes automáticos (Vitest) e teste de ponta a ponta no navegador (testes/e2e)
```

Mudou o esquema (`src/db/esquema.ts`)? Rode `npm run db:gerar` (cria a migração) e depois `npm run db:migrar`.

## 8. Limitações conhecidas desta etapa

- **Vencimentos** consideram sábados e domingos, mas **ainda não os feriados** (nacionais, estaduais e municipais).
- As **regras do catálogo criadas pelo seed são exemplos**. Confira prazos e regimes com a legislação antes de usar.
- O regime de uma competência é o que vale no **último dia do mês**.
- O limite de tentativas de login (5 erros = 15 min de espera) fica na memória e é zerado quando o app reinicia.
- Os tipos de arquivo aceitos ainda não incluem `.zip`, `.doc`, `.xls` e imagens HEIC do iPhone.
- `npm audit` aponta avisos moderados no `drizzle-kit` (ferramenta usada só em desenvolvimento para gerar migrações, não roda no app).

## 9. Próximas etapas (ainda NÃO construídas)

- **Etapa 2:** login com Google Workspace; links seguros para o cliente enviar arquivos; Gmail API + Google Cloud Pub/Sub,
  sem processar duas vezes e com reconciliação para não perder mensagens. Entra aqui uma fila de tarefas em segundo plano.
- **Etapa 3:** app num servidor com HTTPS (necessário para webhooks) e integração com o WhatsApp Cloud API oficial da Meta.
- **Etapa 4:** auditoria e conferências com importação de relatórios do Domínio e regras versionadas.
  Opcional: simulação de CBS/IBS do Simples Nacional com a calculadora oficial da Receita Federal
  (https://github.com/ReceitaFederal/calculadora-rtc-simples-nacional). Ela é uma API Java/Spring Boot separada,
  que precisa de um banco SQLite gerado à parte, e seria chamada por HTTP.
- **Etapa 5:** assistente de IA, só com sugestões e aprovação humana registrada.
- **Em paralelo:** verificar se o Domínio Processos (ou outro recurso já licenciado) cobre parte das obrigações, para não duplicar.
  O Domínio Web continua sendo o sistema contábil, e o Busca NF-e continua capturando os documentos fiscais.
  Onvio/BOX-e e a leitura de dados do Domínio dependem de confirmação de acesso.
