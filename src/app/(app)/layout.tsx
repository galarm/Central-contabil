import { Menu } from "@/componentes/Menu";
import { contarDocumentosPorStatus } from "@/modulos/documentos/servico";
import { listarObrigacoes } from "@/modulos/obrigacoes/servico";
import { exigirUsuario } from "@/modulos/usuarios/sessao";
import { sair } from "../login/acoes";

export const dynamic = "force-dynamic";

export default async function LayoutApp({ children }: { children: React.ReactNode }) {
  const u = await exigirUsuario();
  const [docs, atrasadas] = await Promise.all([contarDocumentosPorStatus(u), listarObrigacoes(u, { situacao: "atrasadas" }, 999)]);
  const admin = u.perfil === "admin";

  const itens = [
    { href: "/", rotulo: "Painel" },
    { href: "/empresas", rotulo: "Empresas", grupo: "Cadastro" },
    ...(admin ? [{ href: "/carteira", rotulo: "Carteira" }] : []),
    { href: "/documentos", rotulo: "Documentos", grupo: "Documentos" },
    { href: "/documentos/enviar", rotulo: "Enviar documento" },
    { href: "/triagem", rotulo: "Triagem", contador: docs.aguardando_identificacao ?? 0 },
    { href: "/obrigacoes", rotulo: "Obrigações", grupo: "Rotina", contador: atrasadas.length },
    ...(admin
      ? [
          { href: "/obrigacoes/catalogo", rotulo: "Catálogo de obrigações", grupo: "Administração" },
          { href: "/usuarios", rotulo: "Usuários" },
          { href: "/atividades", rotulo: "Registro de atividades" },
        ]
      : [{ href: "/atividades", rotulo: "Atividades", grupo: "Histórico" }]),
  ];

  return (
    <div className="app">
      <nav className="menu" aria-label="Menu principal">
        <div className="marca">
          Central Contábil<small>uso interno</small>
        </div>
        <Menu itens={itens} />
        <div className="rodape">
          <div>
            <strong>{u.nome}</strong>
          </div>
          <div>{admin ? "Administrador" : "Colaborador"}</div>
          <div className="acoes" style={{ marginTop: 6 }}>
            <a href="/minha-conta" style={{ color: "var(--mint)" }}>Minha conta</a>
            <form action={sair} className="inline">
              <button type="submit" style={{ background: "none", padding: 0, color: "var(--mint)", textDecoration: "underline", fontWeight: 400 }}>
                Sair
              </button>
            </form>
          </div>
        </div>
      </nav>
      <main className="conteudo">{children}</main>
    </div>
  );
}
