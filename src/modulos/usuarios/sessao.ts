/**
 * Sessão de login em cookie seguro (httpOnly, SameSite=Lax, Secure).
 * O cookie guarda um token aleatório; o banco guarda só o hash dele.
 */
import "server-only";
import { createHash, randomBytes } from "node:crypto";
import { and, eq, gt, lt } from "drizzle-orm";
import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { cache } from "react";
import { banco } from "@/db";
import { sessoes, usuarios } from "@/db/esquema";
import { env } from "@/lib/env";
import type { UsuarioLogado } from "@/modulos/acesso/regras";

const DURACAO_MS = 10 * 60 * 60 * 1000; // 10 horas (um dia de trabalho)

function nomeCookie() {
  // O prefixo __Host- obriga o navegador a só aceitar o cookie com Secure e no próprio site.
  return env().COOKIE_SEGURO ? "__Host-cc_sessao" : "cc_sessao";
}

function hashToken(token: string) {
  return createHash("sha256").update(token).digest("hex");
}

export async function iniciarSessao(usuarioId: string) {
  const token = randomBytes(32).toString("base64url");
  const expiraEm = new Date(Date.now() + DURACAO_MS);
  await banco().insert(sessoes).values({ id: hashToken(token), usuarioId, expiraEm });
  // Limpeza de sessões vencidas (são só registros de login, não documentos).
  await banco().delete(sessoes).where(lt(sessoes.expiraEm, new Date()));
  (await cookies()).set(nomeCookie(), token, {
    httpOnly: true,
    secure: env().COOKIE_SEGURO,
    sameSite: "lax",
    path: "/",
    expires: expiraEm,
  });
}

export async function encerrarSessao() {
  const jar = await cookies();
  const token = jar.get(nomeCookie())?.value;
  if (token) await banco().delete(sessoes).where(eq(sessoes.id, hashToken(token)));
  jar.delete(nomeCookie());
}

/** Usuário logado nesta requisição (ou null). */
export const usuarioAtual = cache(async (): Promise<UsuarioLogado | null> => {
  const token = (await cookies()).get(nomeCookie())?.value;
  if (!token) return null;
  const [linha] = await banco()
    .select({ id: usuarios.id, nome: usuarios.nome, email: usuarios.email, perfil: usuarios.perfil })
    .from(sessoes)
    .innerJoin(usuarios, eq(usuarios.id, sessoes.usuarioId))
    .where(and(eq(sessoes.id, hashToken(token)), gt(sessoes.expiraEm, new Date()), eq(usuarios.ativo, true)))
    .limit(1);
  return linha ?? null;
});

export async function exigirUsuario(): Promise<UsuarioLogado> {
  const u = await usuarioAtual();
  if (!u) redirect("/login");
  return u;
}

export async function exigirAdmin(): Promise<UsuarioLogado> {
  const u = await exigirUsuario();
  if (u.perfil !== "admin") redirect("/?aviso=somente-admin");
  return u;
}
