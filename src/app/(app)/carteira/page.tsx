import Link from "next/link";
import { BotaoEnviar, Formulario } from "@/componentes/Formulario";
import { formatarCnpj } from "@/modulos/empresas/cnpj";
import { REGIMES } from "@/modulos/empresas/regimes";
import { AREAS, listarEmpresas, SITUACOES } from "@/modulos/empresas/servico";
import { listarUsuariosAtivos } from "@/modulos/usuarios/servico";
import { exigirAdmin } from "@/modulos/usuarios/sessao";
import { atribuirAcao } from "../empresas/acoes";

export const metadata = { title: "Carteira" };

type Filtros = { busca?: string; regime?: string; situacao?: string; responsavel?: string };

export default async function Carteira({ searchParams }: { searchParams: Promise<Filtros> }) {
  const u = await exigirAdmin();
  const f = await searchParams;
  const [lista, funcionarios] = await Promise.all([
    listarEmpresas(u, { busca: f.busca, regime: f.regime, situacao: f.situacao ?? "ativa", responsavelId: f.responsavel }),
    listarUsuariosAtivos(u),
  ]);

  return (
    <>
      <div className="cabecalho">
        <div>
          <h1>Carteira</h1>
          <p>Filtre, marque as empresas e atribua a um funcionário de uma vez.</p>
        </div>
      </div>
      <div className="cartao">
        <form className="filtros">
          <label>Buscar<input name="busca" defaultValue={f.busca} /></label>
          <label>
            Regime atual
            <select name="regime" defaultValue={f.regime ?? ""}>
              <option value="">Todos</option>
              {Object.entries(REGIMES).map(([k, r]) => <option key={k} value={k}>{r}</option>)}
            </select>
          </label>
          <label>
            Situação
            <select name="situacao" defaultValue={f.situacao ?? "ativa"}>
              {Object.entries(SITUACOES).map(([k, r]) => <option key={k} value={k}>{r}</option>)}
            </select>
          </label>
          <label>
            Responsável atual
            <select name="responsavel" defaultValue={f.responsavel ?? ""}>
              <option value="">Todos</option>
              <option value="sem">Sem responsável</option>
              {funcionarios.map((x) => <option key={x.id} value={x.id}>{x.nome}</option>)}
            </select>
          </label>
          <button type="submit">Filtrar</button>
          <Link href="/carteira" className="botao secundario">Limpar</Link>
        </form>
      </div>

      <div className="cartao">
        <Formulario acao={atribuirAcao}>
          <div className="filtros" style={{ marginBottom: 0 }}>
            <label>
              Atribuir as marcadas a
              <select name="usuarioId" required>
                <option value="">Escolha…</option>
                {funcionarios.map((x) => <option key={x.id} value={x.id}>{x.nome}</option>)}
              </select>
            </label>
            <label>
              Como
              <select name="tipo">
                <option value="carteira">Carteira (responsável)</option>
                <option value="liberado">Só acesso liberado</option>
              </select>
            </label>
            <label>
              Área
              <select name="area">{Object.entries(AREAS).map(([k, r]) => <option key={k} value={k}>{r}</option>)}</select>
            </label>
            <BotaoEnviar>Atribuir</BotaoEnviar>
          </div>
          <table className="tabela">
            <thead><tr><th></th><th>Empresa</th><th>CNPJ</th><th>Regime</th><th>Responsáveis</th></tr></thead>
            <tbody>
              {lista.map((e) => (
                <tr key={e.id}>
                  <td><input type="checkbox" name="empresaIds" value={e.id} aria-label={`Selecionar ${e.razaoSocial}`} /></td>
                  <td><Link href={`/empresas/${e.id}`}>{e.razaoSocial}</Link></td>
                  <td>{formatarCnpj(e.cnpj)}</td>
                  <td>{e.regimeAtual ? REGIMES[e.regimeAtual] : "—"}</td>
                  <td>{e.responsaveis ?? <span className="etiqueta alerta">Ninguém</span>}</td>
                </tr>
              ))}
            </tbody>
          </table>
          {lista.length === 0 && <p className="vazio">Nenhuma empresa com esses filtros.</p>}
        </Formulario>
      </div>
    </>
  );
}
