/** Ajuda os scripts de backup a chamar pg_dump/pg_restore sem expor a senha. */
import path from "node:path";

export function dadosConexao() {
  const bruto = process.env.DATABASE_URL;
  if (!bruto) throw new Error("DATABASE_URL não foi preenchida no .env");
  const u = new URL(bruto);
  return {
    host: u.hostname,
    porta: u.port || "5432",
    usuario: decodeURIComponent(u.username),
    banco: decodeURIComponent(u.pathname.slice(1)),
    // A senha vai por variável de ambiente para o processo filho, nunca pela linha de comando nem pelo log.
    env: { ...process.env, PGPASSWORD: decodeURIComponent(u.password) },
  };
}

export function programaPg(nome: "pg_dump" | "pg_restore") {
  const dir = process.env.PG_BIN_DIR;
  const exe = process.platform === "win32" ? `${nome}.exe` : nome;
  return dir ? path.join(dir, exe) : exe;
}
