using System.Text;

namespace PiiMasking;

/// <summary>
/// Máscara parcial para logs: deixa o suficiente para alguém do suporte reconhecer o registro
/// (final do CPF, domínio do e-mail, DDD e final do telefone) sem expor o dado inteiro.
/// </summary>
public static class Mascara
{
    public static string Aplicar(string? texto)
    {
        if (string.IsNullOrEmpty(texto))
        {
            return texto ?? string.Empty;
        }

        var achados = Detector.Encontrar(texto);
        if (achados.Count == 0)
        {
            return texto;
        }

        var saida = new StringBuilder(texto.Length);
        var posicao = 0;
        foreach (var achado in achados)
        {
            saida.Append(texto, posicao, achado.Inicio - posicao);
            saida.Append(Mascarar(achado));
            posicao = achado.Fim;
        }

        saida.Append(texto, posicao, texto.Length - posicao);
        return saida.ToString();
    }

    public static string Mascarar(Achado achado) => achado.Tipo switch
    {
        TipoDeDado.Cpf => Cpf(achado.Valor),
        TipoDeDado.Email => Email(achado.Valor),
        TipoDeDado.Telefone => Telefone(achado.Valor),
        _ => "***",
    };

    /// <summary>"123.456.789-09" vira "***.456.789-**": o mesmo recorte usado em publicações oficiais.</summary>
    public static string Cpf(string cpf)
    {
        var d = Digitos(cpf);
        return $"***.{d[3..6]}.{d[6..9]}-**";
    }

    /// <summary>"pessoa@example.com" vira "p***@example.com".</summary>
    public static string Email(string email)
    {
        var arroba = email.LastIndexOf('@');
        var local = email[..arroba];
        var inicio = local.Length > 1 ? local[..1] : string.Empty;
        return $"{inicio}***{email[arroba..].ToLowerInvariant()}";
    }

    /// <summary>"(11) 91234-5678" vira "(11) *****-5678".</summary>
    public static string Telefone(string telefone)
    {
        var d = Digitos(telefone);
        if (d.Length > 11)
        {
            d = d[2..];
        }

        return $"({d[..2]}) {new string('*', d.Length - 6)}-{d[^4..]}";
    }

    private static string Digitos(string valor) => new(valor.Where(char.IsAsciiDigit).ToArray());
}
