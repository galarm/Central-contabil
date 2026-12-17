/**
 * Restaura um backup criado por "npm run backup".
 * SUBSTITUI o conteúdo atual do banco e da pasta de arquivos.
 * Uso: npm run restaurar -- backups\20261217_101500
 */
import { spawnSync } from "node:child_process";
import { cpSync, existsSync, renameSync } from "node:fs";
import path from "node:path";
import { createInterface } from "node:readline/promises";
import { dadosConexao, programaPg } from "./pg";

const pasta = process.argv[2] ? path.resolve(process.argv[2]) : "";
if (!pasta || !existsSync(path.join(pasta, "banco.dump"))) {
  console.error('✖ Informe a pasta do backup. Ex.: npm run restaurar -- "backups\\20261217_101500"');
  process.exit(1);
}
const c = dadosConexao();
const armazenamento = path.resolve(process.env.ARMAZENAMENTO_DIR || "./armazenamento");

console.log(`Vai SUBSTITUIR o banco "${c.banco}" e a pasta ${armazenamento} pelo backup de:\n  ${pasta}`);
console.log("Pare o app (Ctrl+C na janela do npm start) antes de continuar.");
async function main() {
const rl = createInterface({ input: process.stdin, output: process.stdout });
const resposta = process.argv.includes("--sim") ? "RESTAURAR" : await rl.question('Digite RESTAURAR para confirmar: ');
rl.close();
if (resposta.trim() !== "RESTAURAR") {
  console.log("Cancelado. Nada foi alterado.");
  process.exit(0);
}

const r = spawnSync(
  programaPg("pg_restore"),
  ["-h", c.host, "-p", c.porta, "-U", c.usuario, "-d", c.banco, "--clean", "--if-exists", "--no-owner", "--single-transaction", path.join(pasta, "banco.dump")],
  { env: c.env, stdio: ["ignore", "inherit", "inherit"] },
);
if (r.error || r.status !== 0) {
  console.error("✖ pg_restore falhou. O banco não foi alterado (restauração em transação única).");
  process.exit(1);
}
console.log("✔ Banco restaurado.");

const origem = path.join(pasta, "arquivos");
if (existsSync(origem)) {
  if (existsSync(armazenamento)) {
    // Nada é apagado: a pasta atual é guardada ao lado, com outro nome.
    const guardada = `${armazenamento}_antes_da_restauracao_${Date.now()}`;
    renameSync(armazenamento, guardada);
    console.log(`- Pasta de arquivos atual guardada em: ${guardada}`);
  }
  cpSync(origem, armazenamento, { recursive: true });
  console.log("✔ Arquivos restaurados.");
}
console.log("Pronto. Inicie o app de novo.");
}

main().catch((e) => {
  console.error("✖ Erro:", e.message);
  process.exit(1);
});
