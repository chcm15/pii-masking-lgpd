using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace PiiMasking;

/// <summary>
/// Fica no HttpClient que fala com o LLM. Troca dados pessoais por marcadores em todas as strings do JSON
/// enviado e restaura os valores em todas as strings do JSON recebido. O provedor do modelo nunca vê o dado real,
/// e quem chamou recebe a resposta como se nada tivesse mudado. Um mapa novo por requisição.
/// </summary>
public sealed class HandlerDePseudonimizacao : DelegatingHandler
{
    public HandlerDePseudonimizacao()
    {
    }

    public HandlerDePseudonimizacao(HttpMessageHandler interno)
        : base(interno)
    {
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var pseudonimizador = new Pseudonimizador();

        if (request.Content is not null && EhJson(request.Content.Headers.ContentType))
        {
            var corpo = await request.Content.ReadAsStringAsync(cancellationToken);
            request.Content = Json(Transformar(corpo, pseudonimizador.Substituir), request.Content.Headers.ContentType);
        }

        var resposta = await base.SendAsync(request, cancellationToken);

        if (pseudonimizador.Quantidade > 0 && EhJson(resposta.Content.Headers.ContentType))
        {
            var corpo = await resposta.Content.ReadAsStringAsync(cancellationToken);
            resposta.Content = Json(Transformar(corpo, pseudonimizador.Restaurar), resposta.Content.Headers.ContentType);
        }

        return resposta;
    }

    /// <summary>Percorre o JSON e aplica a função só nos valores string. Chaves e números ficam intactos.</summary>
    public static string Transformar(string json, Func<string, string> funcao)
    {
        var raiz = JsonNode.Parse(json);
        if (raiz is null)
        {
            return json;
        }

        if (raiz is JsonValue valor && valor.TryGetValue<string>(out var texto))
        {
            return JsonValue.Create(funcao(texto))!.ToJsonString();
        }

        Visitar(raiz, funcao);
        return raiz.ToJsonString();
    }

    private static void Visitar(JsonNode no, Func<string, string> funcao)
    {
        if (no is JsonObject objeto)
        {
            foreach (var chave in objeto.Select(p => p.Key).ToList())
            {
                Trocar(objeto[chave], funcao, novo => objeto[chave] = novo);
            }
        }
        else if (no is JsonArray lista)
        {
            for (var i = 0; i < lista.Count; i++)
            {
                var indice = i;
                Trocar(lista[i], funcao, novo => lista[indice] = novo);
            }
        }
    }

    private static void Trocar(JsonNode? filho, Func<string, string> funcao, Action<JsonNode?> substituir)
    {
        if (filho is JsonValue valor && valor.TryGetValue<string>(out var texto))
        {
            substituir(JsonValue.Create(funcao(texto)));
        }
        else if (filho is not null)
        {
            Visitar(filho, funcao);
        }
    }

    private static bool EhJson(MediaTypeHeaderValue? tipo) =>
        tipo?.MediaType is { } m && (m == "application/json" || m.EndsWith("+json", StringComparison.OrdinalIgnoreCase));

    private static StringContent Json(string corpo, MediaTypeHeaderValue? tipo)
    {
        var conteudo = new StringContent(corpo, Encoding.UTF8);
        conteudo.Headers.ContentType = new MediaTypeHeaderValue(tipo?.MediaType ?? "application/json") { CharSet = "utf-8" };
        return conteudo;
    }
}
