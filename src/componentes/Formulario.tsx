"use client";
import { createContext, startTransition, useActionState, useContext, useEffect, useRef, type ReactNode } from "react";

type Estado = { erro?: string; ok?: string } | null;

const Enviando = createContext(false);

/**
 * Formulário que chama uma ação do servidor e mostra o erro ou a confirmação.
 * Em caso de erro, o que foi digitado continua nos campos.
 */
export function Formulario({
  acao,
  children,
  className = "formulario",
  confirmar,
  limparAoSalvar = false,
}: {
  acao: (estado: Estado, fd: FormData) => Promise<Estado>;
  children: ReactNode;
  className?: string;
  confirmar?: string;
  limparAoSalvar?: boolean;
}) {
  const [estado, executar, pendente] = useActionState(acao, null);
  const ref = useRef<HTMLFormElement>(null);

  useEffect(() => {
    if (limparAoSalvar && estado?.ok) ref.current?.reset();
  }, [estado, limparAoSalvar]);

  return (
    <form
      ref={ref}
      className={className}
      onSubmit={(e) => {
        e.preventDefault();
        if (pendente) return;
        if (confirmar && !window.confirm(confirmar)) return;
        const fd = new FormData(e.currentTarget);
        startTransition(() => executar(fd));
      }}
    >
      {estado?.erro && <p className="msg erro" role="alert">{estado.erro}</p>}
      {estado?.ok && <p className="msg ok" role="status">{estado.ok}</p>}
      <Enviando.Provider value={pendente}>{children}</Enviando.Provider>
    </form>
  );
}

export function BotaoEnviar({ children, className }: { children: ReactNode; className?: string }) {
  const pendente = useContext(Enviando);
  return (
    <button type="submit" disabled={pendente} className={className}>
      {pendente ? "Aguarde…" : children}
    </button>
  );
}
