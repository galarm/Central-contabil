import { BotaoEnviar, Formulario } from "@/componentes/Formulario";
import { SENHA_MINIMO } from "@/modulos/usuarios/senha";
import { listarUsuarios } from "@/modulos/usuarios/servico";
import { exigirAdmin } from "@/modulos/usuarios/sessao";
import { alterarUsuarioAcao, criarUsuarioAcao, redefinirSenhaAcao } from "./acoes";

export const metadata = { title: "Usuários" };

export default async function Usuarios() {
  const u = await exigirAdmin();
  const lista = await listarUsuarios(u);
  return (
    <>
      <div className="cabecalho">
        <div>
          <h1>Usuários</h1>
          <p>Administradores veem tudo; colaboradores veem só as empresas da carteira ou liberadas.</p>
        </div>
      </div>
      <div className="cartao">
        <table className="tabela">
          <thead><tr><th>Nome</th><th>E-mail</th><th>Perfil e situação</th><th>Redefinir senha</th></tr></thead>
          <tbody>
            {lista.map((x) => (
              <tr key={x.id} style={{ opacity: x.ativo ? 1 : 0.55 }}>
                <td>{x.nome}{x.id === u.id && <span className="suave"> (você)</span>}</td>
                <td>{x.email}</td>
                <td>
                  <Formulario acao={alterarUsuarioAcao} className="acoes">
                    <input type="hidden" name="id" value={x.id} />
                    <select name="perfil" defaultValue={x.perfil} aria-label="Perfil">
                      <option value="colaborador">Colaborador</option>
                      <option value="admin">Administrador</option>
                    </select>
                    <label className="linha"><input type="checkbox" name="ativo" defaultChecked={x.ativo} /> Ativo</label>
                    <BotaoEnviar className="pequeno">Salvar</BotaoEnviar>
                  </Formulario>
                </td>
                <td>
                  <Formulario acao={redefinirSenhaAcao} className="acoes" limparAoSalvar>
                    <input type="hidden" name="id" value={x.id} />
                    <input type="password" name="senha" placeholder="nova senha" minLength={SENHA_MINIMO} required autoComplete="new-password" aria-label="Nova senha" />
                    <BotaoEnviar className="pequeno">Redefinir</BotaoEnviar>
                  </Formulario>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <div className="cartao">
        <h2>Novo usuário</h2>
        <Formulario acao={criarUsuarioAcao} limparAoSalvar>
          <div className="campos">
            <label>Nome *<input name="nome" required /></label>
            <label>E-mail *<input name="email" type="email" required /></label>
            <label>
              Perfil
              <select name="perfil" defaultValue="colaborador">
                <option value="colaborador">Colaborador</option>
                <option value="admin">Administrador</option>
              </select>
            </label>
            <label>Senha inicial * <span className="suave">(mín. {SENHA_MINIMO})</span><input name="senha" type="password" required minLength={SENHA_MINIMO} autoComplete="new-password" /></label>
          </div>
          <div className="acoes"><BotaoEnviar>Criar usuário</BotaoEnviar></div>
        </Formulario>
      </div>
    </>
  );
}
