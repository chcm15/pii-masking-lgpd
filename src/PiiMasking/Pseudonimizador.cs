using System.Text;
using System.Text.RegularExpressions;

namespace PiiMasking;

/// <summary>
/// Troca cada dado pessoal por um marcador estável, como [CPF_1], antes de mandar o texto para um LLM.
/// O mapa fica só na memória desta conversa e serve para restaurar os valores na resposta.
/// O mesmo valor recebe o mesmo marcador, então o modelo ainda percebe que duas menções são da mesma pessoa.
/// </summary>
public sealed partial class Pseudonimizador
{
    private readonly Dictionary<string, string> _marcadorPorValor = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _valorPorMarcador = new(StringComparer.Ordinal);
    private readonly Dictionary<TipoDeDado, int> _contadores = [];

    [GeneratedRegex(@"\[(CPF|EMAIL|TELEFONE)_\d{1,6}\]", RegexOptions.CultureInvariant)]
    private static partial Regex MarcadorRegex();

    public int Quantidade => _valorPorMarcador.Count;

    public string Substituir(string? texto)
    {
        if (string.IsNullOrEmpty(texto))
        {
            return texto ?? string.Empty;
        }

        var achados = Detector.Encontrar(texto);
        var saida = new StringBuilder(texto.Length);
        var posicao = 0;
        foreach (var achado in achados)
        {
            saida.Append(texto, posicao, achado.Inicio - posicao);
            saida.Append(Marcador(achado));
            posicao = achado.Fim;
        }

        saida.Append(texto, posicao, texto.Length - posicao);
        return saida.ToString();
    }

    /// <summary>Devolve os valores reais. Marcador que o modelo inventou e não está no mapa fica como veio.</summary>
    public string Restaurar(string? texto)
    {
        if (string.IsNullOrEmpty(texto))
        {
            return texto ?? string.Empty;
        }

        return MarcadorRegex().Replace(texto, m => _valorPorMarcador.TryGetValue(m.Value, out var valor) ? valor : m.Value);
    }

    private string Marcador(Achado achado)
    {
        // Chave normalizada: "123.456.789-09" e "12345678909" são a mesma pessoa.
        var chave = $"{achado.Tipo}:{Normalizar(achado)}";
        if (_marcadorPorValor.TryGetValue(chave, out var existente))
        {
            return existente;
        }

        var numero = _contadores[achado.Tipo] = _contadores.GetValueOrDefault(achado.Tipo) + 1;
        var marcador = $"[{Rotulo(achado.Tipo)}_{numero}]";
        _marcadorPorValor[chave] = marcador;
        _valorPorMarcador[marcador] = achado.Valor;
        return marcador;
    }

    private static string Normalizar(Achado achado) => achado.Tipo == TipoDeDado.Email
        ? achado.Valor.ToLowerInvariant()
        : new string(achado.Valor.Where(char.IsAsciiDigit).ToArray());

    private static string Rotulo(TipoDeDado tipo) => tipo switch
    {
        TipoDeDado.Cpf => "CPF",
        TipoDeDado.Email => "EMAIL",
        _ => "TELEFONE",
    };
}
