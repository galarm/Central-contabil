/**
 * Cria o banco principal e o banco de testes (se ainda não existirem),
 * usando os nomes que estão em DATABASE_URL e TEST_DATABASE_URL.
 */
import { Client } from "pg";

async function criar(urlTexto: string | undefined, rotulo: string) {
  if (!urlTexto) {
    console.log(`- ${rotulo}: variável não preenchida no .env, pulando.`);
    return;
  }
  const url = new URL(urlTexto);
  const nome = decodeURIComponent(url.pathname.replace(/^\//, ""));
  if (!/^[a-z0-9_]+$/i.test(nome)) throw new Error(`Nome de banco inválido: ${nome}`);
  url.pathname = "/postgres";
  const cliente = new Client({ connectionString: url.toString() });
  await cliente.connect();
  try {
    const existe = await cliente.query("SELECT 1 FROM pg_database WHERE datname = $1", [nome]);
    if (existe.rowCount) {
      console.log(`- ${rotulo}: o banco "${nome}" já existe.`);
    } else {
      await cliente.query(`CREATE DATABASE "${nome}"`);
      console.log(`✔ ${rotulo}: banco "${nome}" criado.`);
    }
  } finally {
    await cliente.end();
  }
}

(async () => {
  try {
    await criar(process.env.DATABASE_URL, "Banco principal");
    await criar(process.env.TEST_DATABASE_URL, "Banco de testes");
  } catch (e) {
    const msg = (e as Error).message;
    console.error("✖ Não foi possível criar o banco:", msg);
    if (/password authentication/i.test(msg))
      console.error("  Confira a senha do usuário postgres no DATABASE_URL do .env.");
    if (/ECONNREFUSED/i.test(msg))
      console.error("  O PostgreSQL está ligado? Confira em Serviços do Windows (postgresql-x64-19).");
    process.exit(1);
  }
})();
