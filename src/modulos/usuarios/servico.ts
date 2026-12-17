import { asc, eq } from "drizzle-orm";
import { z } from "zod";
import { banco } from "@/db";
import { sessoes, usuarios } from "@/db/esquema";
import { ErroValidacao } from "@/lib/erros";
import { exigirPerfilAdmin, type UsuarioLogado } from "@/modulos/acesso/regras";
import { diferenca, registrarAtividade } from "@/modulos/auditoria/registrar";
import { conferirSenha, gerarHashSenha, hashParaComparacaoFalsa, problemaNaSenha } from "./senha";


// ------------------------------------------------ login com limite de tentativas
const TENTATIVAS_MAX = 5;
const BLOQUEIO_MS = 15 * 60 * 1000;
const falhas = new Map<string, { quantidade: number; ate: number }>();

export function loginBloqueado(email: string): boolean {
  const f = falhas.get(email);
  return !!f && f.quantidade >= TENTATIVAS_MAX && f.ate > Date.now();
}

function registrarFalha(email: string) {
  const f = falhas.get(email);
  const agora = Date.now();
  if (!f || f.ate < agora) falhas.set(email, { quantidade: 1, ate: agora + BLOQUEIO_MS });
  else f.quantidade++;
}

export async function autenticar(emailBruto: string, senha: string): Promise<UsuarioLogado | "bloqueado" | null> {
  const email = emailBruto.trim().toLowerCase();
  if (loginBloqueado(email)) return "bloqueado";
  const [u] = await banco().select().from(usuarios).where(eq(usuarios.email, email)).limit(1);
  // Sempre calcula um hash, mesmo sem usuário, para não revelar quais e-mails existem.
  const ok = await conferirSenha(senha, u?.senhaHash ?? (await hashParaComparacaoFalsa()));
  if (!u || !ok || !u.ativo) {
    registrarFalha(email);
    return null;
  }
  falhas.delete(email);
  return { id: u.id, nome: u.nome, email: u.email, perfil: u.perfil };
}

// ------------------------------------------------ gestão de usuários (admin)
const esquemaNovo = z.object({
  nome: z.string().trim().min(2, "Informe o nome."),
  email: z.email("E-mail inválido.").transform((e) => e.trim().toLowerCase()),
  perfil: z.enum(["admin", "colaborador"]),
  senha: z.string(),
});

export async function listarUsuarios(u: UsuarioLogado) {
  exigirPerfilAdmin(u);
  return banco()
    .select({ id: usuarios.id, nome: usuarios.nome, email: usuarios.email, perfil: usuarios.perfil, ativo: usuarios.ativo })
    .from(usuarios)
    .orderBy(asc(usuarios.nome));
}

/** Lista curta (id, nome) de usuários ativos — para escolher responsáveis. Só admin. */
export async function listarUsuariosAtivos(u: UsuarioLogado) {
  exigirPerfilAdmin(u);
  return banco()
    .select({ id: usuarios.id, nome: usuarios.nome, perfil: usuarios.perfil })
    .from(usuarios)
    .where(eq(usuarios.ativo, true))
    .orderBy(asc(usuarios.nome));
}

export async function criarUsuario(u: UsuarioLogado, dados: z.input<typeof esquemaNovo>) {
  exigirPerfilAdmin(u);
  const d = esquemaNovo.safeParse(dados);
  if (!d.success) throw new ErroValidacao(d.error.issues[0].message);
  const problema = problemaNaSenha(d.data.senha);
  if (problema) throw new ErroValidacao(problema);
  const [existe] = await banco().select({ id: usuarios.id }).from(usuarios).where(eq(usuarios.email, d.data.email));
  if (existe) throw new ErroValidacao("Já existe um usuário com este e-mail.");
  const senhaHash = await gerarHashSenha(d.data.senha);
  return banco().transaction(async (tx) => {
    const [novo] = await tx
      .insert(usuarios)
      .values({ nome: d.data.nome, email: d.data.email, perfil: d.data.perfil, senhaHash })
      .returning();
    await registrarAtividade(
      u,
      {
        acao: "usuario.criado",
        entidade: "usuario",
        entidadeId: novo.id,
        descricao: `Usuário ${novo.nome} (${novo.perfil}) criado.`,
        depois: novo,
      },
      tx,
    );
    return novo;
  });
}

export async function alterarUsuario(
  u: UsuarioLogado,
  id: string,
  dados: { nome?: string; perfil?: "admin" | "colaborador"; ativo?: boolean },
) {
  exigirPerfilAdmin(u);
  if (id === u.id && (dados.ativo === false || dados.perfil === "colaborador"))
    throw new ErroValidacao("Você não pode desativar nem rebaixar o seu próprio usuário.");
  return banco().transaction(async (tx) => {
    const [antes] = await tx.select().from(usuarios).where(eq(usuarios.id, id));
    if (!antes) throw new ErroValidacao("Usuário não encontrado.");
    const [depois] = await tx
      .update(usuarios)
      .set({ ...dados, atualizadoEm: new Date() })
      .where(eq(usuarios.id, id))
      .returning();
    // Usuário desativado perde as sessões abertas na hora.
    if (dados.ativo === false) await tx.delete(sessoes).where(eq(sessoes.usuarioId, id));
    const dif = diferenca(antes, depois);
    if (dif.mudou)
      await registrarAtividade(
        u,
        { acao: "usuario.alterado", entidade: "usuario", entidadeId: id, descricao: `Usuário ${depois.nome} alterado.`, antes: dif.antes, depois: dif.depois },
        tx,
      );
    return depois;
  });
}

export async function redefinirSenha(u: UsuarioLogado, id: string, novaSenha: string) {
  exigirPerfilAdmin(u);
  const problema = problemaNaSenha(novaSenha);
  if (problema) throw new ErroValidacao(problema);
  const senhaHash = await gerarHashSenha(novaSenha);
  await banco().transaction(async (tx) => {
    const [alvo] = await tx.update(usuarios).set({ senhaHash, atualizadoEm: new Date() }).where(eq(usuarios.id, id)).returning();
    if (!alvo) throw new ErroValidacao("Usuário não encontrado.");
    await registrarAtividade(u, { acao: "usuario.senha_redefinida", entidade: "usuario", entidadeId: id, descricao: `Senha de ${alvo.nome} redefinida pelo administrador.` }, tx);
  });
}

export async function trocarMinhaSenha(u: UsuarioLogado, atual: string, nova: string) {
  const [eu] = await banco().select().from(usuarios).where(eq(usuarios.id, u.id));
  if (!eu || !(await conferirSenha(atual, eu.senhaHash))) throw new ErroValidacao("A senha atual não confere.");
  const problema = problemaNaSenha(nova);
  if (problema) throw new ErroValidacao(problema);
  const senhaHash = await gerarHashSenha(nova);
  await banco().transaction(async (tx) => {
    await tx.update(usuarios).set({ senhaHash, atualizadoEm: new Date() }).where(eq(usuarios.id, u.id));
    await registrarAtividade(u, { acao: "usuario.senha_trocada", entidade: "usuario", entidadeId: u.id, descricao: `${u.nome} trocou a própria senha.` }, tx);
  });
}
