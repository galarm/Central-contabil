import Link from "next/link";
import { LinhaDoTempo } from "@/componentes/LinhaDoTempo";
import { atividadesRecentes } from "@/modulos/auditoria/consultas";
import { exigirUsuario } from "@/modulos/usuarios/sessao";

export const metadata = { title: "Registro de atividades" };

const ENTIDADES = { empresa: "Empresas", documento: "Documentos", obrigacao: "Obrigações", regra_obrigacao: "Catálogo", usuario: "Usuários", sessao: "Logins" };

export default async function Atividades({ searchParams }: { searchParams: Promise<{ busca?: string; entidade?: string }> }) {
  const u = await exigirUsuario();
  const f = await searchParams;
  const lista = await atividadesRecentes(u, 300, { busca: f.busca, entidade: f.entidade && f.entidade in ENTIDADES ? f.entidade : undefined });
  return (
    <>
      <div className="cabecalho">
        <div>
          <h1>Registro de atividades</h1>
          <p>Somente leitura: ninguém edita nem apaga estes registros. {u.perfil !== "admin" && "Você vê o que é das suas empresas."}</p>
        </div>
      </div>
      <div className="cartao">
        <form className="filtros">
          <label>Buscar (texto ou pessoa)<input name="busca" defaultValue={f.busca} /></label>
          <label>
            Área
            <select name="entidade" defaultValue={f.entidade ?? ""}>
              <option value="">Todas</option>
              {Object.entries(ENTIDADES).map(([k, t]) => <option key={k} value={k}>{t}</option>)}
            </select>
          </label>
          <button type="submit">Filtrar</button>
          <Link href="/atividades" className="botao secundario">Limpar</Link>
        </form>
        <p className="suave">Mostrando as {lista.length} mais recentes.</p>
        <LinhaDoTempo itens={lista} />
      </div>
    </>
  );
}
