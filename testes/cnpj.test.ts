import { describe, expect, it } from "vitest";
import { calcularDigitosCnpj, cnpjValido, formatarCnpj, limparCnpj } from "@/modulos/empresas/cnpj";

describe("CNPJ", () => {
  it("aceita CNPJ numérico válido, com ou sem máscara", () => {
    expect(cnpjValido("11.222.333/0001-81")).toBe(true);
    expect(cnpjValido("11222333000181")).toBe(true);
  });
  it("recusa dígito verificador errado, tamanho errado e sequências repetidas", () => {
    expect(cnpjValido("11.222.333/0001-82")).toBe(false);
    expect(cnpjValido("1122233300018")).toBe(false);
    expect(cnpjValido("00000000000000")).toBe(false);
    expect(cnpjValido("11111111111111")).toBe(false);
  });
  it("aceita CNPJ alfanumérico (exemplo oficial da Receita: 12.ABC.345/01DE-35)", () => {
    expect(calcularDigitosCnpj("12ABC34501DE")).toBe("35");
    expect(cnpjValido("12.ABC.345/01DE-35")).toBe(true);
    expect(cnpjValido("12.abc.345/01de-35")).toBe(true); // minúsculas são normalizadas
    expect(cnpjValido("12.ABC.345/01DE-36")).toBe(false);
  });
  it("recusa letras nos dígitos verificadores", () => {
    expect(cnpjValido("12ABC34501DE3A")).toBe(false);
  });
  it("formata e limpa", () => {
    expect(limparCnpj("11.222.333/0001-81")).toBe("11222333000181");
    expect(formatarCnpj("11222333000181")).toBe("11.222.333/0001-81");
  });
});
