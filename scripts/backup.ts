/**
 * Backup do banco + pasta de arquivos.
 * Cria: backups/AAAA-MM-DD_HHMMSS/banco.dump e backups/AAAA-MM-DD_HHMMSS/arquivos/...
 * Uso: npm run backup            (pasta padrão "backups")
 *      npm run backup -- D:\Backups\CentralContabil
 */
import { spawnSync } from "node:child_process";
import { cpSync, existsSync, mkdirSync, writeFileSync } from "node:fs";
import path from "node:path";
import { dadosConexao, programaPg } from "./pg";

const destinoBase = path.resolve(process.argv[2] || "backups");
const carimbo = new Date().toISOString().replace(/[-:]/g, "").replace("T", "_").slice(0, 15);
const pasta = path.join(destinoBase, carimbo);
mkdirSync(pasta, { recursive: true });

const c = dadosConexao();
console.log(`→ Copiando o banco "${c.banco}"...`);
const r = spawnSync(
  programaPg("pg_dump"),
  ["-h", c.host, "-p", c.porta, "-U", c.usuario, "-d", c.banco, "-F", "c", "-f", path.join(pasta, "banco.dump")],
  { env: c.env, stdio: ["ignore", "inherit", "inherit"] },
);
if (r.error || r.status !== 0) {
  console.error("✖ pg_dump falhou.", r.error ? `Não encontrei o programa: confira PG_BIN_DIR no .env (${r.error.message})` : "");
  process.exit(1);
}

const armazenamento = path.resolve(process.env.ARMAZENAMENTO_DIR || "./armazenamento");
if (existsSync(armazenamento)) {
  console.log("→ Copiando a pasta de arquivos (quarentena e definitivo)...");
  cpSync(armazenamento, path.join(pasta, "arquivos"), { recursive: true });
} else console.log("- Pasta de arquivos ainda não existe; só o banco foi copiado.");

writeFileSync(
  path.join(pasta, "LEIA-ME.txt"),
  `Backup da Central Contábil em ${new Date().toLocaleString("pt-BR")}\nBanco: ${c.banco}\nPara restaurar: npm run restaurar -- "${pasta}"\n` +
    "ATENÇÃO: contém dados de clientes. Guarde em local protegido e faça uma cópia fora deste computador.\n",
);
console.log(`✔ Backup concluído em: ${pasta}`);
