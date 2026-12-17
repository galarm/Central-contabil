/**
 * Prepara um banco de TESTE limpo (apaga tudo e aplica as migrações).
 * Por segurança, só roda se o nome do banco tiver "test" e for diferente do principal.
 */
import { mkdirSync, mkdtempSync } from "node:fs";
import path from "node:path";
import { migrate } from "drizzle-orm/node-postgres/migrator";
import { conectar, definirBanco } from "@/db";

export const URL_TESTE = process.env.TEST_DATABASE_URL;
export const temBancoDeTeste = !!URL_TESTE;

if (!temBancoDeTeste)
  console.warn("\n⚠ TEST_DATABASE_URL não está no .env: os testes com banco serão PULADOS.\n");

export async function prepararBancoDeTeste() {
  const url = URL_TESTE!;
  const nome = new URL(url).pathname.slice(1);
  if (!/test/i.test(nome) || url === process.env.DATABASE_URL)
    throw new Error(`Recusado: "${nome}" não parece um banco de teste. Use um nome com "teste".`);

  // Isola o app: qualquer acesso ao banco vai para o banco de teste; arquivos numa pasta temporária.
  process.env.DATABASE_URL = url;
  const tmp = path.join(process.cwd(), "testes", "tmp");
  mkdirSync(tmp, { recursive: true });
  process.env.ARMAZENAMENTO_DIR = mkdtempSync(path.join(tmp, "arq-"));

  const conexao = conectar(url);
  await conexao.pool.query("DROP SCHEMA IF EXISTS public CASCADE; DROP SCHEMA IF EXISTS drizzle CASCADE; CREATE SCHEMA public;");
  await migrate(conexao.db, { migrationsFolder: "./drizzle" });
  definirBanco(conexao);
  return conexao;
}
