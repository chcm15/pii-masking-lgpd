using Microsoft.Extensions.Logging;

namespace PiiMasking;

/// <summary>
/// Envolve outro provedor de log e mascara a mensagem já formatada antes de repassar.
/// Exceções são convertidas em texto mascarado, porque a mensagem de uma exceção costuma carregar o dado de entrada.
/// </summary>
public sealed class ProvedorDeLogComMascara(ILoggerProvider interno) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new LoggerComMascara(interno.CreateLogger(categoryName));

    public void Dispose() => interno.Dispose();

    private sealed class LoggerComMascara(ILogger interno) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => interno.BeginScope(Mascara.Aplicar(state.ToString()));

        public bool IsEnabled(LogLevel logLevel) => interno.IsEnabled(logLevel);

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            var mensagem = Mascara.Aplicar(formatter(state, exception));
            if (exception is not null)
            {
                mensagem += Environment.NewLine + Mascara.Aplicar(exception.ToString());
            }

            // O estado estruturado original fica para trás: ele carrega os valores em claro.
            interno.Log(logLevel, eventId, mensagem, null, static (m, _) => m);
        }
    }
}

public static class ExtensoesDeLog
{
    /// <summary>Envolve um provedor existente: <c>builder.AddProvider(new ConsoleLoggerProvider(...).ComMascara())</c>.</summary>
    public static ILoggerProvider ComMascara(this ILoggerProvider provedor) => new ProvedorDeLogComMascara(provedor);
}
