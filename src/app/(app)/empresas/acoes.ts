"use server";
import { redirect } from "next/navigation";
import { executarAcao, texto, type EstadoAcao } from "@/lib/acao";
import * as E from "@/modulos/empresas/servico";
import { exigirUsuario } from "@/modulos/usuarios/sessao";

function dadosEmpresa(fd: FormData) {
  return {
    razaoSocial: texto(fd, "razaoSocial"),
    nomeFantasia: texto(fd, "nomeFantasia"),
    cnpj: texto(fd, "cnpj"),
    codigoDominio: texto(fd, "codigoDominio"),
    situacao: texto(fd, "situacao") as "ativa",
    observacoes: texto(fd, "observacoes"),
  };
}

export async function criarEmpresaAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  let id = "";
  const r = await executarAcao(async () => {
    const nova = await E.criarEmpresa(u, { ...dadosEmpresa(fd), regime: texto(fd, "regime") as "mei", regimeInicio: texto(fd, "regimeInicio") });
    id = nova.id;
  });
  if (r?.erro) return r;
  redirect(`/empresas/${id}?criada=1`);
}

export async function atualizarEmpresaAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  const id = texto(fd, "id");
  const r = await executarAcao(() => E.atualizarEmpresa(u, id, dadosEmpresa(fd)).then(() => undefined));
  if (r?.erro) return r;
  redirect(`/empresas/${id}`);
}

export async function mudarRegimeAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  return executarAcao(async () => {
    await E.mudarRegime(u, texto(fd, "empresaId"), texto(fd, "regime"), texto(fd, "inicio"));
    return "Regime atualizado. O período anterior foi encerrado no dia anterior.";
  });
}

export async function adicionarContatoAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  return executarAcao(async () => {
    await E.adicionarContato(u, texto(fd, "empresaId"), {
      nome: texto(fd, "nome"),
      telefone: texto(fd, "telefone"),
      email: texto(fd, "email"),
      podeEnviar: texto(fd, "podeEnviar"),
    });
    return "Contato adicionado.";
  });
}

export async function alternarContatoAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  return executarAcao(() => E.alternarContato(u, texto(fd, "contatoId")).then(() => "Contato atualizado."));
}

export async function atribuirAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  const empresaIds = fd.getAll("empresaIds").map(String).filter(Boolean);
  return executarAcao(async () => {
    await E.atribuirEmpresas(u, empresaIds, texto(fd, "usuarioId"), texto(fd, "tipo") || "carteira", texto(fd, "area") || "geral");
    return `${empresaIds.length} empresa(s) atribuída(s).`;
  });
}

export async function removerAcessoAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  return executarAcao(() => E.removerAcesso(u, texto(fd, "acessoId")).then(() => "Acesso removido."));
}
