/**
 * Validação de CNPJ — aceita o formato numérico e o alfanumérico
 * (emitido pela Receita Federal desde julho de 2026).
 * Regra: módulo 11, com cada caractere valendo (código ASCII − 48).
 */

const PESOS_DV1 = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
const PESOS_DV2 = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];

/** Remove pontos, barra, traço e espaços; coloca em maiúsculas. */
export function limparCnpj(valor: string): string {
  return valor.replace(/[.\/\-\s]/g, "").toUpperCase();
}

function digito(corpo: string, pesos: number[]): number {
  let soma = 0;
  for (let i = 0; i < pesos.length; i++) soma += (corpo.charCodeAt(i) - 48) * pesos[i];
  const resto = soma % 11;
  return resto < 2 ? 0 : 11 - resto;
}

export function calcularDigitosCnpj(base12: string): string {
  const dv1 = digito(base12, PESOS_DV1);
  const dv2 = digito(base12 + dv1, PESOS_DV2);
  return `${dv1}${dv2}`;
}

export function cnpjValido(valor: string): boolean {
  const cnpj = limparCnpj(valor);
  if (!/^[0-9A-Z]{12}[0-9]{2}$/.test(cnpj)) return false;
  if (/^(\d)\1{13}$/.test(cnpj)) return false; // 00000000000000, 11111111111111…
  return calcularDigitosCnpj(cnpj.slice(0, 12)) === cnpj.slice(12);
}

export function formatarCnpj(valor: string): string {
  const c = limparCnpj(valor);
  if (c.length !== 14) return valor;
  return `${c.slice(0, 2)}.${c.slice(2, 5)}.${c.slice(5, 8)}/${c.slice(8, 12)}-${c.slice(12)}`;
}
