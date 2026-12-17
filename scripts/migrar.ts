/** Aplica as migrações pendentes (pasta "drizzle") no banco do .env. */
import { migrate } from "drizzle-orm/node-postgres/migrator";
import { conectar } from "../src/db";

export async function aplicarMigracoes(url: string) {
  const { db, pool } = conectar(url);
  try {
    await migrate(db, { migrationsFolder: "./drizzle" });
  } finally {
    await pool.end();
  }
}

if (process.argv[1]?.includes("migrar")) {
  const url = process.env.DATABASE_URL;
  if (!url) {
    console.error("DATABASE_URL não foi preenchida no .env");
    process.exit(1);
  }
  aplicarMigracoes(url)
    .then(() => console.log("✔ Migrações aplicadas."))
    .catch((e) => {
      console.error("✖ Falha ao aplicar migrações:", e.message);
      process.exit(1);
    });
}
