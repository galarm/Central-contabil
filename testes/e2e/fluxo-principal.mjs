/**
 * Teste de ponta a ponta no navegador (Chrome), com o app rodando em http://localhost:3000.
 * Uso: node testes/e2e/fluxo-principal.mjs [pasta-para-capturas]
 * Usa os dados fictícios do seed e as senhas do .env.
 */
import { chromium } from "playwright-core";
import { mkdirSync, writeFileSync } from "node:fs";
import path from "node:path";

process.loadEnvFile(".env");
const BASE = process.env.E2E_URL || "http://localhost:3000";
const SAIDA = process.argv[2] || "testes/tmp/capturas";
mkdirSync(SAIDA, { recursive: true });
const EICAR = ["X5O!P%@AP[4\\PZX54(P^)7CC)7}$", "EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*"].join("");
const PDF = "%PDF-1.4\n1 0 obj<<>>endobj\ntrailer<<>>\n%%EOF\n";

const resultados = [];
function ok(passo, cond, detalhe = "") {
  resultados.push({ passo, ok: !!cond, detalhe });
  console.log(`${cond ? "✔" : "✖"} ${passo}${detalhe ? " — " + detalhe : ""}`);
}

const navegador = await chromium.launch({ executablePath: process.env.CHROME || "/usr/bin/google-chrome", headless: true });
const ctx = await navegador.newContext({ viewport: { width: 1360, height: 900 }, locale: "pt-BR" });
const p = await ctx.newPage();
const foto = (nome) => p.screenshot({ path: path.join(SAIDA, nome), fullPage: true, caret: "initial" });

async function entrar(email, senha) {
  await p.goto(`${BASE}/login`);
  await p.getByLabel("E-mail").fill(email);
  await p.getByLabel("Senha").fill(senha);
  await p.getByRole("button", { name: "Entrar" }).click();
  await p.waitForURL(`${BASE}/`);
}
async function sair() {
  await p.getByRole("button", { name: "Sair" }).click();
  await p.waitForURL(/\/login/);
}

try {
  // 1. Login como admin (e uma senha errada antes)
  await p.goto(`${BASE}/login`);
  await p.getByLabel("E-mail").fill(process.env.ADMIN_EMAIL);
  await p.getByLabel("Senha").fill("senha-errada-123");
  await p.getByRole("button", { name: "Entrar" }).click();
  ok("Senha errada é recusada", await p.getByText("E-mail ou senha incorretos").isVisible().catch(() => false) || (await p.getByText("E-mail ou senha incorretos").waitFor({ timeout: 8000 }).then(() => true)));
  const cookies0 = await ctx.cookies();
  await entrar(process.env.ADMIN_EMAIL, process.env.ADMIN_SENHA);
  const cookie = (await ctx.cookies()).find((c) => c.name.includes("cc_sessao"));
  ok("Login do admin", p.url() === `${BASE}/`);
  ok("Cookie de sessão seguro (HttpOnly, Secure, SameSite=Lax, prefixo __Host-)", cookie && cookie.httpOnly && cookie.secure && cookie.sameSite === "Lax" && cookie.name.startsWith("__Host-") && cookies0.length === 0, cookie?.name);
  await foto("01-painel-admin-inicio.png");

  // 2. Cadastrar empresa (com CNPJ inválido primeiro)
  await p.goto(`${BASE}/empresas/nova`);
  await p.getByLabel("Razão social *").fill("Empresa Teste E2E LTDA");
  await p.getByLabel(/CNPJ \*/).fill("11.444.777/0001-62");
  await p.getByLabel("Regime *").selectOption("simples_nacional");
  await p.getByLabel("Em vigor desde *").fill("2026-01-01");
  await p.getByRole("button", { name: "Salvar empresa" }).click();
  await p.getByText("CNPJ inválido").waitFor({ timeout: 8000 });
  ok("CNPJ com dígito errado é recusado", true);
  await p.getByLabel(/CNPJ \*/).fill("11.444.777/0001-61");
  await p.getByRole("button", { name: "Salvar empresa" }).click();
  await p.waitForURL(/\/empresas\/[0-9a-f-]{36}\?criada=1/);
  const urlEmpresa = p.url().split("?")[0];
  ok("Empresa cadastrada", await p.getByRole("heading", { name: "Empresa Teste E2E LTDA" }).isVisible());

  // 3. Atribuir à colaboradora Carla (carteira, fiscal) + contato autorizado
  await p.getByText("Atribuir funcionário").click();
  await p.getByLabel("Funcionário").selectOption({ label: "Carla Fictícia" });
  await p.getByLabel("Área").selectOption("fiscal");
  await p.getByRole("button", { name: "Atribuir", exact: true }).click();
  await p.getByText("1 empresa(s) atribuída(s)").waitFor({ timeout: 8000 });
  await p.getByText("Adicionar contato").click();
  await p.getByLabel("Nome *").fill("João Cliente (fictício)");
  await p.getByLabel("Telefone").fill("(65) 98888-7777");
  await p.getByLabel("O que pode enviar").fill("Extratos e notas");
  await p.getByRole("button", { name: "Adicionar", exact: true }).click();
  await p.getByText("Contato adicionado.").waitFor({ timeout: 8000 });
  await p.reload();
  ok("Carla aparece como responsável", await p.locator("section", { hasText: "Responsáveis internos" }).getByRole("cell", { name: "Carla Fictícia" }).isVisible());
  await foto("02-empresa-cadastrada.png");
  await sair();

  // 4. Login como colaboradora e conferir que só vê a carteira dela
  await entrar("carla@escritorio.exemplo", process.env.SEED_SENHA_COLABORADORES);
  await p.goto(`${BASE}/empresas`);
  const nomes = await p.locator("table.tabela tbody tr td:first-child a").allInnerTexts();
  const esperado = ["Empresa Teste E2E LTDA", "Mercado Bom Preço LTDA (FICTÍCIA)", "Oficina Roda Viva ME (FICTÍCIA)", "Padaria Pão Dourado LTDA (FICTÍCIA)"];
  ok("Colaboradora vê só as 4 empresas da carteira dela", JSON.stringify(nomes) === JSON.stringify(esperado), nomes.join(" | "));
  await foto("03-empresas-visao-colaboradora.png");
  const resp = await p.goto(`${BASE}/carteira`);
  ok("Colaboradora não abre a tela de Carteira (só admin)", p.url().includes("aviso=somente-admin"));
  // Tenta abrir uma empresa de outro colaborador pela URL direta
  const outra = await (await ctx.request.get(`${BASE}/empresas?busca=Alicerce`)).text();
  ok("Busca por empresa de outro não retorna nada", !outra.includes("Construtora Alicerce"));

  // 5. Enviar documentos
  await p.goto(`${BASE}/documentos/enviar`);
  await p.locator('input[type="file"]').setInputFiles({ name: "extrato-novembro.pdf", mimeType: "application/pdf", buffer: Buffer.from(PDF) });
  await p.getByLabel(/^Empresa/).selectOption({ label: "Empresa Teste E2E LTDA · 11.444.777/0001-61" });
  await p.getByLabel("Tipo *").selectOption("extrato_bancario");
  await p.getByLabel("Competência").fill("2026-11");
  await p.getByLabel("Quem enviou (cliente)").fill("João Cliente");
  await p.getByRole("button", { name: "Enviar" }).click();
  await p.getByText("recebido e liberado pela verificação").waitFor({ timeout: 15000 });
  ok("PDF enviado e liberado", true);

  await p.locator('input[type="file"]').setInputFiles({ name: "eicar.txt", mimeType: "text/plain", buffer: Buffer.from(EICAR) });
  await p.getByLabel(/^Empresa/).selectOption({ label: "Empresa Teste E2E LTDA · 11.444.777/0001-61" });
  await p.getByRole("button", { name: "Enviar" }).click();
  await p.getByText("NÃO foi liberado").waitFor({ timeout: 15000 });
  ok("Arquivo de teste EICAR bloqueado e mantido em quarentena", await p.getByText(/Bloqueado \(ameaça\)/).isVisible());
  await foto("04-eicar-bloqueado.png");

  await p.locator('input[type="file"]').setInputFiles({ name: "documento-sem-dono.csv", mimeType: "text/csv", buffer: Buffer.from("data;valor\n10/11/2026;55,00\n") });
  await p.getByLabel(/^Empresa/).selectOption(""); // sem empresa → triagem
  await p.getByRole("button", { name: "Enviar" }).click();
  await p.getByText("documento-sem-dono.csv” recebido e liberado").waitFor({ timeout: 15000 });
  ok("Documento sem empresa enviado", true);

  // Duplicata
  await p.locator('input[type="file"]').setInputFiles({ name: "extrato-copia.pdf", mimeType: "application/pdf", buffer: Buffer.from(PDF) });
  await p.getByLabel(/^Empresa/).selectOption({ label: "Empresa Teste E2E LTDA · 11.444.777/0001-61" });
  await p.getByRole("button", { name: "Enviar" }).click();
  await p.getByText(/idêntico a "extrato-novembro.pdf"/).waitFor({ timeout: 15000 });
  ok("Duplicata detectada pelo SHA-256", true);

  // Download: a Carla consegue; o EICAR não
  await p.goto(`${BASE}/documentos?nome=extrato-novembro`);
  await p.getByRole("link", { name: "extrato-novembro.pdf" }).click();
  await p.waitForURL(/\/documentos\/[0-9a-f-]{36}$/);
  const urlDoc = p.url();
  const idDoc = urlDoc.split("/").pop();
  const dl = await ctx.request.get(`${BASE}/api/documentos/${idDoc}/download`);
  ok("Colaboradora com acesso baixa o PDF", dl.status() === 200 && (await dl.text()).startsWith("%PDF"), `HTTP ${dl.status()}`);
  await p.goto(`${BASE}/documentos?nome=eicar`);
  await p.getByRole("link", { name: "eicar.txt" }).click();
  await p.waitForURL(/\/documentos\/[0-9a-f-]{36}$/);
  const idEicar = p.url().split("/").pop();
  const dlE = await ctx.request.get(`${BASE}/api/documentos/${idEicar}/download`);
  ok("Download do EICAR é negado", dlE.status() === 403, `HTTP ${dlE.status()}`);
  await foto("05-documento-eicar-detalhe.png");

  // 6. Triagem do documento sem empresa
  await p.goto(`${BASE}/triagem`);
  await foto("06-triagem.png");
  await p.getByRole("row", { name: /documento-sem-dono\.csv/ }).getByRole("link", { name: "Identificar empresa" }).click();
  await p.getByLabel("Empresa *").selectOption({ label: "Empresa Teste E2E LTDA · 11.444.777/0001-61" });
  await p.getByLabel("Competência").first().fill("2026-11");
  await p.getByRole("button", { name: "Vincular à empresa" }).click();
  await p.getByText("Documento vinculado à empresa.").waitFor({ timeout: 8000 });
  await p.reload();
  ok("Documento triado e vinculado", await p.getByText("Vinculado à empresa").first().isVisible());
  // Mudar status: vinculado → aguardando conferência → processado
  await p.getByLabel("Novo status").selectOption("aguardando_conferencia");
  await p.getByRole("button", { name: "Atualizar status" }).click();
  await p.getByText("Status atualizado.").waitFor({ timeout: 8000 });
  await p.reload();
  await p.getByLabel("Novo status").selectOption("processado");
  await p.getByLabel("Comentário (opcional)").fill("Conferido com o extrato.");
  await p.getByRole("button", { name: "Atualizar status" }).click();
  await p.getByText("Status atualizado.").waitFor({ timeout: 8000 });
  await p.reload();
  const tl = await p.locator(".linha-tempo").innerText();
  ok("Linha do tempo do documento registra recebido, verificação, triagem e status", /recebido via/.test(tl) && /liberado pela verificação/.test(tl) && /Triagem/.test(tl) && /Aguardando conferência → Processado/.test(tl));
  await foto("07-documento-linha-do-tempo.png");
  await sair();

  // Diego (outro colaborador) não baixa nem abre o documento da Carla
  await entrar("diego@escritorio.exemplo", process.env.SEED_SENHA_COLABORADORES);
  const dlD = await ctx.request.get(`${BASE}/api/documentos/${idDoc}/download`);
  ok("Outro colaborador NÃO baixa o arquivo", dlD.status() === 404, `HTTP ${dlD.status()}`);
  await p.goto(urlEmpresa);
  ok("Outro colaborador NÃO abre a empresa pela URL", await p.getByText("Não encontrado").isVisible());
  await p.goto(urlDoc);
  ok("Outro colaborador NÃO abre o documento pela URL", await p.getByText("Não encontrado").isVisible());
  await sair();

  // 7. Admin gera e conclui obrigações
  await entrar(process.env.ADMIN_EMAIL, process.env.ADMIN_SENHA);
  await p.goto(`${BASE}/obrigacoes`);
  await p.getByLabel("Competência").first().fill("2026-11");
  await p.getByRole("button", { name: "Gerar" }).click();
  await p.getByText(/11\/2026: \d+ obrigação\(ões\) criada/).waitFor({ timeout: 15000 });
  const msgGerar = await p.getByText(/11\/2026: \d+ obrigação/).innerText();
  ok("Obrigações de 11/2026 geradas", /: [1-9]\d* obrigação/.test(msgGerar), msgGerar);
  await p.getByRole("button", { name: "Gerar" }).click();
  await p.getByText(/11\/2026: 0 obrigação\(ões\) criada/).waitFor({ timeout: 15000 });
  ok("Gerar de novo não duplica", true);
  await p.goto(`${BASE}/obrigacoes?competencia=2026-11`);
  await foto("08-obrigacoes.png");
  const linhaDAS = p.getByRole("row", { name: /DAS — Simples Nacional.*Empresa Teste E2E/ });
  await linhaDAS.getByRole("button", { name: "Concluir" }).click();
  await linhaDAS.waitFor({ state: "detached", timeout: 10000 }); // sai da lista de pendentes
  await p.goto(`${BASE}/obrigacoes?competencia=2026-11&situacao=concluidas`);
  ok("Obrigação concluída registra quem concluiu", await p.getByRole("row", { name: /DAS — Simples Nacional.*Empresa Teste E2E.*Administrador/ }).isVisible());

  // 8. Painel e linha do tempo da empresa
  await p.goto(`${BASE}/`);
  const painel = await p.locator("main").innerText();
  ok("Painel mostra obrigações atrasadas, documentos e atividades", /obrigações atrasadas/.test(painel) && /Documentos recentes/.test(painel) && /Atividades recentes/.test(painel));
  await foto("09-painel-admin-final.png");
  await p.goto(urlEmpresa);
  const tlE = await p.locator(".linha-tempo").innerText();
  ok("Linha do tempo da empresa registra cadastro, carteira, contato, documentos e obrigações", /Cadastro criado/.test(tlE) && /Carla Fictícia incluído/.test(tlE) && /Contato autorizado/.test(tlE) && /eicar\.txt|ARQUIVO BLOQUEADO/.test(tlE) && /marcada como concluída/.test(tlE));
  await foto("10-empresa-linha-do-tempo.png");
  await sair();

  // Carla: painel com a visão dela
  await entrar("carla@escritorio.exemplo", process.env.SEED_SENHA_COLABORADORES);
  const painelC = await p.locator("main").innerText();
  ok("Painel da colaboradora não mostra empresas de outros", !/Alicerce|Bordados|Bem Estar/.test(painelC));
  await foto("11-painel-colaboradora.png");
} catch (e) {
  ok("Execução sem erro", false, e.message.split("\n")[0]);
  await foto("erro.png").catch(() => {});
} finally {
  await navegador.close();
  writeFileSync(path.join(SAIDA, "resultado.json"), JSON.stringify(resultados, null, 2));
  const falhas = resultados.filter((r) => !r.ok).length;
  console.log(`\n${resultados.length - falhas}/${resultados.length} verificações passaram.`);
  process.exit(falhas ? 1 : 0);
}
