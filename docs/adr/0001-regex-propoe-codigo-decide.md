# ADR 0001: regex propõe, código decide

## Contexto

Texto de atendimento tem muito número: pedido, CEP, data, valor, protocolo. Uma regex que acha "11 dígitos" acha tudo isso. Mascarar demais estraga o log e o contexto do LLM. Mascarar de menos vaza dado pessoal.

## Decisão

Cada detector tem duas etapas. A regex, com fronteiras explícitas (não pode haver letra, dígito ou separador colado), só propõe candidatos. Uma validação em código decide:

- CPF: dígito verificador e rejeição de sequências repetidas.
- Telefone: DDD de 11 a 99, celular com 9 depois do DDD, fixo começando de 2 a 5. Dez dígitos crus, sem formatação nem +55, ficam de fora porque parecem mais um código.
- E-mail: domínio com ponto e TLD de letras.

A ordem é e-mail, CPF, telefone, e um trecho já achado não é achado de novo. Onze dígitos que são CPF válido e também têm cara de celular viram CPF: os dois são dados pessoais, e o que importa é mascarar.

As regex são geradas em tempo de compilação e têm tempo-limite de 200 ms.

## Consequências

- Poucos falsos positivos nos casos comuns, verificados em teste.
- Um CPF com dígito errado de digitação não é mascarado. Foi aceito: sem o dígito não dá para separar CPF de número de pedido.
- Fixo de 10 dígitos sem formatação também passa. Foi aceito pelo mesmo motivo.
