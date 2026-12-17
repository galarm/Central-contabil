/**
 * Pastas de arquivos — FORA da pasta pública do site.
 *   <ARMAZENAMENTO_DIR>/quarentena  → recém-chegados, ainda não liberados
 *   <ARMAZENAMENTO_DIR>/definitivo  → liberados pelo antivírus
 * Os arquivos são gravados com um nome interno (id), nunca com o nome enviado.
 */
import { mkdir, rename, writeFile, readFile, copyFile, unlink } from "node:fs/promises";
import path from "node:path";
import { env } from "@/lib/env";

function raiz() {
  return path.resolve(env().ARMAZENAMENTO_DIR);
}

export function caminhoArquivo(local: "quarentena" | "definitivo", nomeInterno: string): string {
  if (!/^[0-9a-f-]{36}$/.test(nomeInterno)) throw new Error("Nome interno de arquivo inválido.");
  return path.join(raiz(), local, nomeInterno);
}

export async function gravarNaQuarentena(nomeInterno: string, conteudo: Buffer): Promise<void> {
  await mkdir(path.join(raiz(), "quarentena"), { recursive: true });
  await writeFile(caminhoArquivo("quarentena", nomeInterno), conteudo, { flag: "wx" });
}

export async function moverParaDefinitivo(nomeInterno: string): Promise<void> {
  await mkdir(path.join(raiz(), "definitivo"), { recursive: true });
  const origem = caminhoArquivo("quarentena", nomeInterno);
  const destino = caminhoArquivo("definitivo", nomeInterno);
  try {
    await rename(origem, destino);
  } catch (e) {
    // Pastas em discos diferentes: copia e só então remove da quarentena.
    if ((e as NodeJS.ErrnoException).code !== "EXDEV") throw e;
    await copyFile(origem, destino);
    await unlink(origem);
  }
}

export async function lerDefinitivo(nomeInterno: string): Promise<Buffer> {
  return readFile(caminhoArquivo("definitivo", nomeInterno));
}
