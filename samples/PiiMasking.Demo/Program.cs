using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using PiiMasking;

// Demonstração sem rede: um log mascarado e uma chamada a um "LLM" simulado em memória.
const string atendimento = "Cliente CPF 100.007.919-89, e-mail pessoa@example.com, pediu retorno no (11) 91234-5678.";

Console.WriteLine("1) Log com máscara parcial");
var console = new ConsoleLoggerProvider(new OptionsMonitorFixo(new ConsoleLoggerOptions()));
using (var fabrica = LoggerFactory.Create(b => b.AddProvider(console.ComMascara())))
{
    fabrica.CreateLogger("Atendimento").LogInformation("Novo chamado: {Texto}", atendimento);
}

Console.WriteLine();
Console.WriteLine("2) Chamada ao LLM com pseudonimização");
var modelo = new ModeloQueEcoa();
using var http = new HttpClient(new HandlerDePseudonimizacao(modelo));
var pedido = JsonSerializer.Serialize(new { messages = new[] { new { role = "user", content = atendimento } } });
var resposta = await http.PostAsync("https://llm.example.com/v1/chat/completions", new StringContent(pedido, Encoding.UTF8, "application/json"));

Console.WriteLine($"   O modelo recebeu: {modelo.Recebido}");
Console.WriteLine($"   Quem chamou recebeu: {await resposta.Content.ReadAsStringAsync()}");

internal sealed class ModeloQueEcoa : HttpMessageHandler
{
    public string Recebido { get; private set; } = "";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Recebido = await request.Content!.ReadAsStringAsync(cancellationToken);
        var conteudo = JsonDocument.Parse(Recebido).RootElement.GetProperty("messages")[0].GetProperty("content").GetString();
        var corpo = JsonSerializer.Serialize(new { resumo = $"Resumo: {conteudo}" });
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };
    }
}

internal sealed class OptionsMonitorFixo(ConsoleLoggerOptions valor) : IOptionsMonitor<ConsoleLoggerOptions>
{
    public ConsoleLoggerOptions CurrentValue => valor;

    public ConsoleLoggerOptions Get(string? name) => valor;

    public IDisposable? OnChange(Action<ConsoleLoggerOptions, string?> listener) => null;
}
