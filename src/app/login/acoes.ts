"use server";
import { headers } from "next/headers";
import { redirect } from "next/navigation";
import type { EstadoAcao } from "@/lib/acao";
import { registrarAtividade } from "@/modulos/auditoria/registrar";
import { encerrarSessao, iniciarSessao } from "@/modulos/usuarios/sessao";
import { autenticar } from "@/modulos/usuarios/servico";

export async function entrar(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const email = String(fd.get("email") ?? "");
  const senha = String(fd.get("senha") ?? "");
  if (!email || !senha) return { erro: "Informe e-mail e senha." };
  const u = await autenticar(email, senha);
  if (u === "bloqueado") return { erro: "Muitas tentativas erradas. Aguarde 15 minutos e tente de novo." };
  if (!u) return { erro: "E-mail ou senha incorretos." };
  await iniciarSessao(u.id);
  const ip = (await headers()).get("x-forwarded-for") ?? "local";
  await registrarAtividade(u, { acao: "sessao.login", entidade: "sessao", entidadeId: u.id, descricao: `${u.nome} entrou no sistema (${ip}).` });
  redirect("/");
}

export async function sair() {
  await encerrarSessao();
  redirect("/login");
}
