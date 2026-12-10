# pii-masking-lgpd

Biblioteca .NET 10 que acha CPF, e-mail e telefone em texto livre e protege esses dados antes de irem para o log ou para um LLM.

Projeto de estudo pessoal, com dados sintéticos.

## Problema

Dados pessoais vazam por lugares que ninguém revisa: a mensagem de log que imprime o corpo da requisição, a exceção que repete o valor inválido, o prompt que manda o atendimento inteiro para um modelo externo. A LGPD pede minimização, e o caminho mais curto é não deixar o dado sair. O difícil é acertar o que é dado pessoal num texto cheio de números de pedido, CEPs, datas e valores.

## Arquitetura

```mermaid
flowchart LR
    t["Texto livre"] --> d["Detector<br/>regex propõe candidatos"]
    d --> v{"Validação em código<br/>dígito do CPF, DDD, formato"}
    v -->|"descartado"| x["Número de pedido, CEP, data, valor"]
    v -->|"achado"| m["Mascara<br/>***.456.789-**"]
    v -->|"achado"| p["Pseudonimizador<br/>[CPF_1], [EMAIL_1]"]
    m --> log["ProvedorDeLogComMascara<br/>envolve o provedor real"]
    p --> h["HandlerDePseudonimizacao<br/>no HttpClient do LLM"]
    h -->|"só marcadores"| llm["LLM"]
    llm -->|"resposta com marcadores"| h
    h -->|"valores restaurados"| app["Aplicação"]
```

| Arquivo | Papel |
|---|---|
| `Detector.cs` | Acha CPF, e-mail e telefone com regex geradas em compilação e validação em código |
| `Mascara.cs` | Máscara parcial e irreversível para logs |
| `Pseudonimizador.cs` | Marcadores estáveis e reversíveis por conversa |
| `LoggerComMascara.cs` | Provedor de log que mascara mensagem, escopo e exceção |
| `HandlerDePseudonimizacao.cs` | `DelegatingHandler` que protege o JSON enviado ao LLM e restaura a resposta |

## Como rodar

Só precisa do SDK do .NET 10. Não usa chave, rede nem Docker.

```bash
dotnet run --project samples/PiiMasking.Demo
```

A demo escreve um log mascarado e chama um modelo simulado em memória, mostrando o que o modelo recebeu e o que a aplicação recebeu de volta. Uso na aplicação:

```csharp
builder.Logging.ClearProviders();
builder.Logging.AddProvider(new ConsoleLoggerProvider(options).ComMascara());

builder.Services.AddTransient<HandlerDePseudonimizacao>();
builder.Services.AddHttpClient("llm").AddHttpMessageHandler<HandlerDePseudonimizacao>();
```

## Decisões

- [ADR 0001: regex propõe, código decide](docs/adr/0001-regex-propoe-codigo-decide.md). Porque só a regex mascara número de pedido e CEP, e só a validação deixa passar formatos reais.
- [ADR 0002: máscara para log, marcador para LLM](docs/adr/0002-mascara-para-log-marcador-para-llm.md). Porque o log precisa de reconhecimento e nunca de volta, e o LLM precisa de sentido e de volta.
- Regex geradas em compilação, com tempo-limite. Porque texto de entrada é hostil e uma regex mal comportada vira negação de serviço.
- Sem dependência além de `Microsoft.Extensions.Logging.Abstractions`. Porque a biblioteca entra em qualquer aplicação sem arrastar pacotes.

## Testes

```bash
dotnet test
```

| Arquivo | O que cobre |
|---|---|
| `DetectorTests` | CPF em vários formatos e com dígito errado, CPF dentro de número maior ou colado em letra, e-mail com pontuação vizinha, `+tag`, subdomínio e maiúsculas, telefone com e sem +55, DDD e formatação, CEP, data, valor e número de pedido que não podem ser mascarados, 11 dígitos ambíguos, ordem sem sobreposição, entrada patológica |
| `MascaraTests` | Formato de cada máscara, texto em volta intacto, mascarar duas vezes não muda nada |
| `PseudonimizadorTests` | Ida e volta, mesmo valor com formato diferente recebe o mesmo marcador, marcador inventado, isolamento entre conversas |
| `IntegracaoTests` | Log com escopo e exceção mascarados, LLM simulado que só vê marcadores e resposta restaurada, corpo que não é JSON |

Os CPFs dos testes são sintéticos, com dígito verificador calculado, e os e-mails usam `example.com`. Os testes usam xUnit v3 no Microsoft Testing Platform e nenhum usa rede. O CI compila, roda os testes e faz varredura de segredos com gitleaks.

## Limitações e próximos passos

- Só CPF, e-mail e telefone. Nome, endereço e CNPJ ficam para depois; nome em texto livre pede um modelo de entidades, não regex.
- CPF com dígito digitado errado e fixo de 10 dígitos sem formatação não são achados (ADR 0001).
- O log perde as propriedades estruturadas. Um próximo passo é mascarar propriedade por propriedade e mantê-las.
- O handler lê o corpo inteiro na memória e não trata respostas em streaming (SSE).
- Detecção por padrão não é garantia. Serve como rede de proteção, não substitui não coletar o dado.

## Licença

[MIT](LICENSE).
