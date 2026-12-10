namespace PiiMasking.Tests;

public sealed class PseudonimizadorTests
{
    [Fact]
    public void Troca_por_marcadores_e_restaura_o_original()
    {
        var p = new Pseudonimizador();
        const string original = "Cliente 100.007.919-89 (pessoa@example.com) ligou do (11) 91234-5678.";

        var seguro = p.Substituir(original);

        Assert.Equal("Cliente [CPF_1] ([EMAIL_1]) ligou do [TELEFONE_1].", seguro);
        Assert.Equal(original, p.Restaurar(seguro));
    }

    [Fact]
    public void Mesmo_valor_em_formatos_diferentes_recebe_o_mesmo_marcador()
    {
        var p = new Pseudonimizador();

        var seguro = p.Substituir("100.007.919-89 e 10000791989; Pessoa@Example.com e pessoa@example.com; outro 10001583816");

        Assert.Equal("[CPF_1] e [CPF_1]; [EMAIL_1] e [EMAIL_1]; outro [CPF_2]", seguro);
    }

    [Fact]
    public void Resposta_do_modelo_e_restaurada_mesmo_com_marcadores_em_outra_ordem()
    {
        var p = new Pseudonimizador();
        p.Substituir("Dados: 100.007.919-89 e pessoa@example.com");

        Assert.Equal("Confirmei pessoa@example.com para o CPF 100.007.919-89.", p.Restaurar("Confirmei [EMAIL_1] para o CPF [CPF_1]."));
    }

    [Fact]
    public void Marcador_inventado_pelo_modelo_fica_como_veio()
    {
        var p = new Pseudonimizador();
        p.Substituir("CPF 100.007.919-89");

        Assert.Equal("100.007.919-89 e [CPF_7] e [NOME_1]", p.Restaurar("[CPF_1] e [CPF_7] e [NOME_1]"));
    }

    [Fact]
    public void Mapas_de_conversas_diferentes_nao_se_misturam()
    {
        var a = new Pseudonimizador();
        var b = new Pseudonimizador();
        a.Substituir("CPF 100.007.919-89");

        Assert.Equal("[CPF_1]", b.Restaurar("[CPF_1]"));
    }
}
