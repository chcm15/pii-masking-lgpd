using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace PiiMasking.Tests;

public sealed class IntegracaoTests
{
    [Fact]
    public void Log_sai_mascarado_inclusive_na_excecao_e_no_escopo()
    {
        var destino = new ProvedorQueGrava();
        using var fabrica = LoggerFactory.Create(b => b.AddProvider(destino.ComMascara()));
        var log = fabrica.CreateLogger("Cadastro");

        using (log.BeginScope("cliente {Email}", "pessoa@example.com"))
        {
            log.LogWarning(new InvalidOperationException("CPF 100.007.919-89 já existe"), "Falha ao cadastrar {Cpf} com {Telefone}", "100.007.919-89", "(11) 91234-5678");
        }

        var linha = Assert.Single(destino.Linhas);
        Assert.Contains("***.007.919-**", linha);
        Assert.Contains("(11) *****-5678", linha);
        Assert.DoesNotContain("100.007.919-89", linha);
        Assert.DoesNotContain("91234-5678", linha);
        Assert.Equal("cliente p***@example.com", Assert.Single(destino.Escopos));
    }

    [Fact]
    public async Task Llm_so_ve_marcadores_e_quem_chama_recebe_os_valores_reais()
    {
        var modelo = new ModeloFalso();
        using var http = new HttpClient(new HandlerDePseudonimizacao(modelo)) { BaseAddress = new Uri("https://llm.example.com/") };
        var pedido = new
        {
            model = "modelo-local",
            temperature = 0.2,
            messages = new[]
            {
                new { role = "system", content = "Resuma o atendimento." },
                new { role = "user", content = "Cliente CPF 100.007.919-89, e-mail pessoa@example.com, pediu retorno no (11) 91234-5678." },
            },
        };

        var resposta = await http.PostAsync("v1/chat/completions", new StringContent(JsonSerializer.Serialize(pedido), Encoding.UTF8, "application/json"));
        var texto = await resposta.Content.ReadAsStringAsync();

        Assert.DoesNotContain("100.007.919-89", modelo.Recebido);
        Assert.DoesNotContain("pessoa@example.com", modelo.Recebido);
        Assert.DoesNotContain("91234-5678", modelo.Recebido);
        Assert.Contains("[CPF_1]", modelo.Recebido);
        Assert.Contains("\"temperature\":0.2", modelo.Recebido);

        var conteudo = JsonDocument.Parse(texto).RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
        Assert.Equal("Retornar para pessoa@example.com ou (11) 91234-5678; titular 100.007.919-89.", conteudo);
    }

    [Fact]
    public async Task Corpo_que_nao_e_json_passa_sem_mudanca()
    {
        var modelo = new ModeloFalso();
        using var http = new HttpClient(new HandlerDePseudonimizacao(modelo));

        await http.PostAsync("https://llm.example.com/x", new StringContent("texto 100.007.919-89", Encoding.UTF8, "text/plain"));

        Assert.Equal("texto 100.007.919-89", modelo.Recebido);
    }

    private sealed class ModeloFalso : HttpMessageHandler
    {
        public string Recebido { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Recebido = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            const string corpo = """{"choices":[{"message":{"role":"assistant","content":"Retornar para [EMAIL_1] ou [TELEFONE_1]; titular [CPF_1]."}}]}""";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class ProvedorQueGrava : ILoggerProvider
    {
        public List<string> Linhas { get; } = [];

        public List<string> Escopos { get; } = [];

        public ILogger CreateLogger(string categoryName) => new Gravador(this);

        public void Dispose()
        {
        }

        private sealed class Gravador(ProvedorQueGrava dono) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull
            {
                dono.Escopos.Add(state.ToString()!);
                return null;
            }

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                dono.Linhas.Add(formatter(state, exception) + (exception is null ? "" : exception.ToString()));
        }
    }
}
