namespace PiiMasking.Tests;

public sealed class MascaraTests
{
    [Theory]
    [InlineData("CPF 100.007.919-89", "CPF ***.007.919-**")]
    [InlineData("CPF 10000791989", "CPF ***.007.919-**")]
    [InlineData("pessoa@example.com", "p***@example.com")]
    [InlineData("a@Example.com", "***@example.com")]
    [InlineData("(11) 91234-5678", "(11) *****-5678")]
    [InlineData("+55 21 3123-4567", "(21) ****-4567")]
    public void Mascara_parcial_mantem_so_o_que_ajuda_o_suporte(string entrada, string esperado) =>
        Assert.Equal(esperado, Mascara.Aplicar(entrada));

    [Fact]
    public void Texto_em_volta_fica_igual()
    {
        var entrada = "Olá, João! Seu CPF 100.007.919-89 foi atualizado. Dúvidas: (11) 91234-5678.";

        Assert.Equal("Olá, João! Seu CPF ***.007.919-** foi atualizado. Dúvidas: (11) *****-5678.", Mascara.Aplicar(entrada));
    }

    [Fact]
    public void Mascarar_de_novo_nao_muda_nada()
    {
        var uma = Mascara.Aplicar("CPF 100.007.919-89, pessoa@example.com, (11) 91234-5678");

        Assert.Equal(uma, Mascara.Aplicar(uma));
    }

    [Fact]
    public void Texto_sem_dados_volta_a_mesma_instancia()
    {
        const string texto = "pedido 1231234567 entregue em 10/12/2026";

        Assert.Same(texto, Mascara.Aplicar(texto));
    }
}
