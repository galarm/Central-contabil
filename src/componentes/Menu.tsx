"use client";
import Link from "next/link";
import { usePathname } from "next/navigation";

type ItemMenu = { href: string; rotulo: string; contador?: number; grupo?: string };

export function Menu({ itens }: { itens: ItemMenu[] }) {
  const caminho = usePathname();
  const casa = (href: string) => (href === "/" ? caminho === "/" : caminho === href || caminho.startsWith(href + "/"));
  // Destaca só o item mais específico (ex.: "Enviar documento" e não "Documentos").
  const melhor = itens.map((i) => i.href).filter(casa).sort((a, b) => b.length - a.length)[0];
  const ativo = (href: string) => href === melhor;
  return (
    <>
      {itens.map((i) => (
        <div key={i.href}>
          {i.grupo && <div className="grupo">{i.grupo}</div>}
          <Link href={i.href} className={ativo(i.href) ? "ativo" : undefined} aria-current={ativo(i.href) ? "page" : undefined}>
            {i.rotulo}
            {!!i.contador && <span className="contador">{i.contador}</span>}
          </Link>
        </div>
      ))}
    </>
  );
}
