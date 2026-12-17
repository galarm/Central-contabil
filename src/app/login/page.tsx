import { redirect } from "next/navigation";
import { BotaoEnviar, Formulario } from "@/componentes/Formulario";
import { usuarioAtual } from "@/modulos/usuarios/sessao";
import { entrar } from "./acoes";

export const metadata = { title: "Entrar" };

export default async function Login() {
  if (await usuarioAtual()) redirect("/");
  return (
    <main className="tela-login">
      <div className="caixa-login">
        <h1>Central Contábil</h1>
        <p>Acesso interno do escritório</p>
        <Formulario acao={entrar}>
          <label>
            E-mail
            <input name="email" type="email" autoComplete="username" required autoFocus />
          </label>
          <label>
            Senha
            <input name="senha" type="password" autoComplete="current-password" required />
          </label>
          <BotaoEnviar>Entrar</BotaoEnviar>
        </Formulario>
      </div>
    </main>
  );
}
