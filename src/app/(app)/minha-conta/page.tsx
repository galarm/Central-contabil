import { BotaoEnviar, Formulario } from "@/componentes/Formulario";
import { SENHA_MINIMO } from "@/modulos/usuarios/senha";
import { exigirUsuario } from "@/modulos/usuarios/sessao";
import { trocarMinhaSenhaAcao } from "../usuarios/acoes";

export const metadata = { title: "Minha conta" };

export default async function MinhaConta() {
  const u = await exigirUsuario();
  return (
    <>
      <div className="cabecalho">
        <div><h1>Minha conta</h1><p>{u.nome} · {u.email}</p></div>
      </div>
      <div className="cartao" style={{ maxWidth: 480 }}>
        <h2>Trocar senha</h2>
        <Formulario acao={trocarMinhaSenhaAcao} limparAoSalvar>
          <label>Senha atual<input type="password" name="atual" required autoComplete="current-password" /></label>
          <label>Nova senha <span className="suave">(mín. {SENHA_MINIMO})</span><input type="password" name="nova" required minLength={SENHA_MINIMO} autoComplete="new-password" /></label>
          <label>Confirme a nova senha<input type="password" name="confirmacao" required autoComplete="new-password" /></label>
          <div className="acoes"><BotaoEnviar>Trocar senha</BotaoEnviar></div>
        </Formulario>
      </div>
    </>
  );
}
