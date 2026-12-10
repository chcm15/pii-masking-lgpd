# ADR 0002: máscara parcial para log, marcador reversível para LLM

## Contexto

Log e LLM têm necessidades diferentes. No log, quem investiga precisa reconhecer o registro sem ver o dado inteiro, e o dado nunca volta. No LLM, o modelo precisa entender a frase e a resposta precisa chegar ao usuário com os valores certos.

## Decisão

- Log: máscara parcial e irreversível. CPF vira `***.456.789-**`, e-mail vira `p***@example.com`, telefone vira `(11) *****-5678`. Um provedor de log envolve o provedor real e mascara a mensagem formatada, o escopo e o texto da exceção.
- LLM: pseudonimização reversível. Cada valor vira um marcador como `[CPF_1]`, sempre o mesmo para o mesmo valor normalizado. Um `DelegatingHandler` no `HttpClient` aplica isso em todas as strings do JSON enviado e restaura nas strings do JSON recebido. O mapa vive só na memória daquela requisição.

## Consequências

- O provedor do modelo nunca recebe o dado real, e o código que chama o LLM não muda.
- O modelo ainda percebe que duas menções são da mesma pessoa, porque o marcador se repete.
- No log, as propriedades estruturadas do evento são descartadas, porque carregam o valor em claro. Só a mensagem mascarada segue.
- Marcador que o modelo inventa fica como veio. Marcador que o modelo altera (por exemplo `CPF 1`) não é restaurado.
