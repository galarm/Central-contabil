# Respostas reais da calculadora da Receita

Gravadas em 17/12/2026 com `validar-calculadora.bat`, chamando a calculadora de CBS/IBS do Simples Nacional
**1.0.2** (banco **V0074**) ligada no PC do escritório, perfil offline, porta 8082. Os dados enviados eram
fictícios (atividade 01, anexo I, alíquotas de exemplo).

| Arquivo | Chamada | HTTP |
|---|---|---|
| `calcula.json` | `POST …/simples-nacional/nao-assistido` com 2 itens válidos | 200 |
| `erros-por-item.json` | mesmo endereço; item 2 com NCM e NBS, item 3 com atividade 99 | 200 |
| `recusa-422.json` | mesmo endereço, sem `aliquotasEfetivas` | 422 |
| `erro-VSN-039.json` | `GET …/simples-nacional/erros?codigo=VSN-039` | 200 |
| `versao.json` | `GET /versao` | 200 |

Os cabeçalhos `X-CALC-APP-VERSION: 1.0.2` e `X-CALC-DB-VERSION: V0074` vieram nas respostas 200 e
**não** vieram na 422. Não edite estes arquivos à mão: eles existem para provar que a Central lê a
resposta como a calculadora realmente devolve.
