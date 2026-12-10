using System.Text.RegularExpressions;

namespace PiiMasking;

public enum TipoDeDado
{
    Email,
    Cpf,
    Telefone,
}

/// <summary>Um dado pessoal encontrado no texto.</summary>
public sealed record Achado(TipoDeDado Tipo, int Inicio, int Tamanho, string Valor)
{
    public int Fim => Inicio + Tamanho;
}

/// <summary>
/// Acha CPF, e-mail e telefone brasileiros em texto livre. Regex só propõe candidatos; a decisão final é
/// de uma validação em código (dígito verificador do CPF, DDD e formato do telefone), o que derruba
/// a maioria dos falsos positivos: número de pedido, CEP, data, valor.
/// </summary>
public static partial class Detector
{
    private const int TimeoutMs = 200;

    // Fronteiras: não pode haver letra, dígito ou separador colado, senão o candidato faz parte de algo maior.
    [GeneratedRegex(@"(?<![\w.%+\-])[A-Za-z0-9._%+\-]{1,64}@(?:[A-Za-z0-9](?:[A-Za-z0-9\-]{0,61}[A-Za-z0-9])?\.){1,8}[A-Za-z]{2,24}(?![\w\-])", RegexOptions.CultureInvariant, TimeoutMs)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"(?<![\w.\-/])\d{3}[.\s]?\d{3}[.\s]?\d{3}[\-\s]?\d{2}(?![\w\-/]|[.,]\d)", RegexOptions.CultureInvariant, TimeoutMs)]
    private static partial Regex CpfRegex();

    [GeneratedRegex(@"(?<![\w.\-/+])(?:\+?55[\s\-]?)?(?:\(\s?[1-9]{2}\s?\)|[1-9]{2})[\s\-]?(?:9\d{4}|[2-5]\d{3})[\s\-]?\d{4}(?![\w\-/]|[.,]\d)", RegexOptions.CultureInvariant, TimeoutMs)]
    private static partial Regex TelefoneRegex();

    public static IReadOnlyList<Achado> Encontrar(string? texto)
    {
        if (string.IsNullOrEmpty(texto))
        {
            return [];
        }

        // Ordem de prioridade: e-mail antes (pode conter dígitos), CPF antes de telefone (ambos podem ter 11 dígitos).
        var achados = new List<Achado>();
        Adicionar(achados, EmailRegex(), texto, TipoDeDado.Email, _ => true);
        Adicionar(achados, CpfRegex(), texto, TipoDeDado.Cpf, CpfValido);
        Adicionar(achados, TelefoneRegex(), texto, TipoDeDado.Telefone, TelefonePlausivel);
        achados.Sort((a, b) => a.Inicio.CompareTo(b.Inicio));
        return achados;
    }

    public static bool CpfValido(string valor)
    {
        Span<int> d = stackalloc int[11];
        var n = 0;
        foreach (var c in valor)
        {
            if (char.IsAsciiDigit(c))
            {
                if (n == 11)
                {
                    return false;
                }

                d[n++] = c - '0';
            }
        }

        if (n != 11)
        {
            return false;
        }

        var todosIguais = true;
        for (var i = 1; i < 11; i++)
        {
            todosIguais &= d[i] == d[0];
        }

        return !todosIguais && Digito(d, 9) == d[9] && Digito(d, 10) == d[10];

        static int Digito(Span<int> d, int tamanho)
        {
            var soma = 0;
            for (var i = 0; i < tamanho; i++)
            {
                soma += d[i] * (tamanho + 1 - i);
            }

            var resto = soma % 11;
            return resto < 2 ? 0 : 11 - resto;
        }
    }

    /// <summary>
    /// Só dígitos, sem formatação e sem +55, com 10 dígitos parece mais um código ou número de pedido do que
    /// um telefone fixo: fica de fora. Celular de 11 dígitos começando com 9 depois do DDD é aceito mesmo cru.
    /// </summary>
    private static bool TelefonePlausivel(string valor)
    {
        var digitos = new string(valor.Where(char.IsAsciiDigit).ToArray());
        var formatado = valor.Length != digitos.Length;
        var nacional = digitos.Length is 12 or 13 && digitos.StartsWith("55", StringComparison.Ordinal) ? digitos[2..] : digitos;

        return nacional.Length switch
        {
            11 => nacional[2] == '9',
            10 => formatado && nacional[2] is >= '2' and <= '5',
            _ => false,
        };
    }

    private static void Adicionar(List<Achado> achados, Regex regex, string texto, TipoDeDado tipo, Func<string, bool> valida)
    {
        foreach (Match m in regex.Matches(texto))
        {
            if (!valida(m.Value) || achados.Any(a => m.Index < a.Fim && a.Inicio < m.Index + m.Length))
            {
                continue;
            }

            achados.Add(new Achado(tipo, m.Index, m.Length, m.Value));
        }
    }
}
