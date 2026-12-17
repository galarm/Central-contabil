import Link from "next/link";
import { formatarCnpj } from "@/modulos/empresas/cnpj";
import { REGIMES } from "@/modulos/empresas/regimes";
import { listarEmpresas, SITUACOES } from "@/modulos/empresas/servico";
import { listarUsuariosAtivos } from "@/modulos/usuarios/servico";
import { exigirUsuario } from "@/modulos/usuarios/sessao";

export const metadata = { title: "Empresas" };

type Filtros = { busca?: string; regime?: string; situacao?: string; responsavel?: string };

export default async function Empresas({ searchParams }: { searchParams: Promise<Filtros> }) {
  const u = await exigirUsuario();
  const f = await searchParams;
  const admin = u.perfil === "admin";
  const [lista, funcionarios] = await Promise.all([
    listarEmpresas(u, { busca: f.busca, regime: f.regime, situacao: f.situacao, responsavelId: f.responsavel }),
    admin ? listarUsuariosAtivos(u) : Promise.resolve([]),
  ]);

  return (
    <>
      <div className="cabecalho">
        <div>
          <h1>Empresas</h1>
          <p>{admin ? "Todas as empresas do escritório." : "Empresas da sua carteira ou liberadas a você."}</p>
        </div>
        {admin && <Link className="botao" href="/empresas/nova">Nova empresa</Link>}
      </div>
      <div className="cartao">
        <form className="filtros">
          <label>
            Buscar (nome, CNPJ, código Domínio)
            <input name="busca" defaultValue={f.busca} />
          </label>
          <label>
            Regime atual
            <select name="regime" defaultValue={f.regime ?? ""}>
              <option value="">Todos</option>
              {Object.entries(REGIMES).map(([k, r]) => <option key={k} value={k}>{r}</option>)}
            </select>
          </label>
          <label>
            Situação
            <select name="situacao" defaultValue={f.situacao ?? ""}>
              <option value="">Todas</option>
              {Object.entries(SITUACOES).map(([k, r]) => <option key={k} value={k}>{r}</option>)}
            </select>
          </label>
          {admin && (
            <label>
              Responsável
              <select name="responsavel" defaultValue={f.responsavel ?? ""}>
                <option value="">Todos</option>
                <option value="sem">Sem responsável</option>
                {funcionarios.map((x) => <option key={x.id} value={x.id}>{x.nome}</option>)}
              </select>
            </label>
          )}
          <button type="submit">Filtrar</button>
          <Link href="/empresas" className="botao secundario">Limpar</Link>
        </form>
        <p className="suave">{lista.length} empresa(s)</p>
        <table className="tabela">
          <thead>
            <tr><th>Razão social</th><th>CNPJ</th><th>Regime atual</th><th>Domínio</th><th>Situação</th><th>Responsáveis</th></tr>
          </thead>
          <tbody>
            {lista.map((e) => (
              <tr key={e.id}>
                <td>
                  <Link href={`/empresas/${e.id}`}>{e.razaoSocial}</Link>
                  {e.nomeFantasia && <div className="suave">{e.nomeFantasia}</div>}
                </td>
                <td>{formatarCnpj(e.cnpj)}</td>
                <td>{e.regimeAtual ? REGIMES[e.regimeAtual] : <span className="etiqueta alerta">Sem regime</span>}</td>
                <td>{e.codigoDominio ?? "—"}</td>
                <td><span className={`etiqueta ${e.situacao === "ativa" ? "ok" : "alerta"}`}>{SITUACOES[e.situacao]}</span></td>
                <td>{e.responsaveis ?? <span className="etiqueta alerta">Ninguém</span>}</td>
              </tr>
            ))}
          </tbody>
        </table>
        {lista.length === 0 && <p className="vazio">Nenhuma empresa encontrada.</p>}
      </div>
    </>
  );
}
