"use server";
import { executarAcao, texto, type EstadoAcao } from "@/lib/acao";
import * as U from "@/modulos/usuarios/servico";
import { exigirUsuario } from "@/modulos/usuarios/sessao";

export async function criarUsuarioAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  return executarAcao(async () => {
    const novo = await U.criarUsuario(u, { nome: texto(fd, "nome"), email: texto(fd, "email"), perfil: texto(fd, "perfil") as "colaborador", senha: texto(fd, "senha") });
    return `Usuário ${novo.nome} criado. Passe a senha inicial pessoalmente e peça para trocar em "Minha conta".`;
  });
}

export async function alterarUsuarioAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  return executarAcao(async () => {
    await U.alterarUsuario(u, texto(fd, "id"), { perfil: texto(fd, "perfil") as "colaborador", ativo: fd.get("ativo") === "on" });
    return "Usuário atualizado.";
  });
}

export async function redefinirSenhaAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  return executarAcao(() => U.redefinirSenha(u, texto(fd, "id"), texto(fd, "senha")).then(() => "Senha redefinida."));
}

export async function trocarMinhaSenhaAcao(_: EstadoAcao, fd: FormData): Promise<EstadoAcao> {
  const u = await exigirUsuario();
  if (texto(fd, "nova") !== texto(fd, "confirmacao")) return { erro: "A confirmação não confere com a nova senha." };
  return executarAcao(() => U.trocarMinhaSenha(u, texto(fd, "atual"), texto(fd, "nova")).then(() => "Senha trocada."));
}
