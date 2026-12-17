/**
 * Hash de senha com scrypt (embutido no Node, sem dependências nativas).
 * Formato guardado: scrypt$N$r$p$sal(base64)$hash(base64)
 */
import { randomBytes, scrypt as scryptCb, timingSafeEqual, type ScryptOptions } from "node:crypto";

const N = 2 ** 17;
const R = 8;
const P = 1;
const TAMANHO = 64;

function scrypt(senha: string, sal: Buffer, opcoes: ScryptOptions): Promise<Buffer> {
  return new Promise((ok, falha) =>
    scryptCb(senha.normalize("NFKC"), sal, TAMANHO, { ...opcoes, maxmem: 256 * 1024 * 1024 }, (e, chave) =>
      e ? falha(e) : ok(chave),
    ),
  );
}

export const SENHA_MINIMO = 10;

export function problemaNaSenha(senha: string): string | null {
  if (senha.length < SENHA_MINIMO) return `A senha precisa ter pelo menos ${SENHA_MINIMO} caracteres.`;
  if (senha.length > 200) return "Senha longa demais.";
  return null;
}

export async function gerarHashSenha(senha: string): Promise<string> {
  const sal = randomBytes(16);
  const hash = await scrypt(senha, sal, { N, r: R, p: P });
  return `scrypt$${N}$${R}$${P}$${sal.toString("base64")}$${hash.toString("base64")}`;
}

export async function conferirSenha(senha: string, guardado: string): Promise<boolean> {
  const partes = guardado.split("$");
  if (partes.length !== 6 || partes[0] !== "scrypt") return false;
  const [, n, r, p, sal, hash] = partes;
  const esperado = Buffer.from(hash, "base64");
  const calculado = await scrypt(senha, Buffer.from(sal, "base64"), { N: Number(n), r: Number(r), p: Number(p) });
  return calculado.length === esperado.length && timingSafeEqual(calculado, esperado);
}

// Hash "falso" usado quando o e-mail não existe, para o tempo de resposta ser igual.
let hashFalso: Promise<string> | null = null;
export function hashParaComparacaoFalsa(): Promise<string> {
  hashFalso ??= gerarHashSenha(randomBytes(16).toString("hex"));
  return hashFalso;
}
