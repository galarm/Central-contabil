import { drizzle, type NodePgDatabase } from "drizzle-orm/node-postgres";
import { Pool } from "pg";
import * as esquema from "./esquema";

export type BancoDados = NodePgDatabase<typeof esquema>;

/** Cria uma conexão com o banco a partir de uma URL. */
export function conectar(url: string): { db: BancoDados; pool: Pool } {
  const pool = new Pool({ connectionString: url, max: 10 });
  // Erros de conexão são registrados sem a URL (que contém a senha).
  pool.on("error", (e) => console.error("Erro no banco de dados:", e.message));
  return { db: drizzle(pool, { schema: esquema }), pool };
}

// Mantém uma única conexão mesmo com o recarregamento automático do modo de desenvolvimento.
const global = globalThis as unknown as { __banco?: { db: BancoDados; pool: Pool } };

export function banco(): BancoDados {
  if (!global.__banco) {
    const url = process.env.DATABASE_URL;
    if (!url) throw new Error("DATABASE_URL não foi preenchida no .env");
    global.__banco = conectar(url);
  }
  return global.__banco.db;
}

/** Usado pelos testes para apontar o app para o banco de teste. */
export function definirBanco(b: { db: BancoDados; pool: Pool }) {
  global.__banco = b;
}

export { esquema };
