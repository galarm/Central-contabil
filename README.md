# Central Contábil

Aplicativo interno do escritório para organizar empresas, carteiras, obrigações, documentos e
simulações de CBS/IBS. O sistema **organiza, aponta e sugere**: não executa nenhuma operação fiscal
definitiva.

- **Servidor**: ASP.NET Core (.NET 10), HTTPS, roda em um PC do escritório.
- **Aplicativo**: WPF (Windows), instalado nos PCs dos funcionários, conversa só com o servidor.
- **Banco**: PostgreSQL 19 local (porta 5432), sem Docker.
- **Calculadora CBS/IBS**: a calculadora oficial da Receita, rodando **separada** (não está neste repositório).

## Estrutura

| Pasta | O que tem |
|---|---|
| `src/CentralContabil.Servidor` | API, regras de acesso por carteira, documentos/antivírus, obrigações, auditoria, simulações |
| `src/CentralContabil.App` | Telas do aplicativo (tema escuro, fonte Poppins embutida em `Fontes/`) |
| `src/CentralContabil.Dominio` | Contratos compartilhados entre servidor e aplicativo |
| `tests/CentralContabil.Testes` | Testes automáticos (usam um banco de teste separado e dados fictícios) |
| `ferramentas/` | Scripts PowerShell usados pelos `.bat` |

As cores e estilos ficam só em `src/CentralContabil.App/App.xaml`; ver `DESIGN_SYSTEM.md`.

## Primeira vez neste PC

1. Instale o **.NET 10 SDK** e o **PostgreSQL 19** (usuário `postgres`, porta 5432).
2. Copie `.env.example` para `.env` e preencha **você mesmo** as senhas. O `.env` nunca vai para o Git.
3. Rode `preparar-banco.bat` (cria o banco, aplica as migrações e o seed com dados **fictícios**).
4. Rode `atualizar-e-abrir.bat` (compila, liga o servidor e abre o aplicativo).

## Uso do dia a dia

| Arquivo | Para quê |
|---|---|
| `atualizar-e-abrir.bat` | Fecha tudo, compila, liga o servidor e abre o aplicativo |
| `iniciar-servidor.bat` / `iniciar-aplicativo.bat` | Liga só o servidor / só o aplicativo |
| `testar.bat` | Roda os testes (resultado em `logs\testar.log`) |
| `publicar-aplicativo.bat` | Gera o aplicativo para instalar nos outros PCs |
| `backup.bat` / `restaurar.bat` | Backup e restauração do banco e dos documentos |
| `auditar-acessibilidade.bat` | Confere nomes acessíveis das telas com o aplicativo aberto |
| `limpar-versao-antiga.bat` | Apaga as sobras da antiga versão Next.js da pasta e do banco |

## Calculadora CBS/IBS (Simples Nacional)

A tela **Simulação CBS/IBS** usa a calculadora oficial da Receita
([calculadora-rtc-simples-nacional](https://github.com/ReceitaFederal/calculadora-rtc-simples-nacional)),
que roda fora deste projeto, só neste PC (`127.0.0.1:8082`).

1. Instale o **Java 25** (Temurin). A calculadora 1.0.2 exige 25 (`pom.xml`).
2. `preparar-calculadora.bat`: baixa a versão conferida, cria o banco dela e compila.
3. `iniciar-calculadora.bat`: liga a calculadora (janela minimizada).
4. `validar-calculadora.bat`: chama a calculadora real e grava as respostas em `logs\validacao-calculadora\`.

Se a calculadora estiver desligada, a tela avisa e o resto da Central continua funcionando.
Toda simulação fica no histórico da empresa e não pode ser alterada nem apagada.

## Regras do projeto

- Nenhuma senha, token ou chave no código: tudo no `.env`. Nunca registrar segredos em logs.
- Sem dados reais de clientes durante o desenvolvimento.
- Arquivo que não passou no antivírus (ou com antivírus indisponível) fica em quarentena.
- Nenhuma exclusão automática de documentos sem política de retenção aprovada.
- Trabalho em branch (`etapa-1`), nunca commit direto na `main`.

Não vão para o Git: `.env`, `dados-servidor/` (certificado e chave), `logs/`, `armazenamento/`, `backups/`.
