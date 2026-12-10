namespace PiiMasking.Tests;

/// <summary>Os CPFs daqui são sintéticos: gerados a partir de bases arbitrárias, com dígito verificador calculado.</summary>
public sealed class DetectorTests
{
    public const string Cpf = "10000791989";
    public const string CpfFormatado = "100.007.919-89";

    private static Achado Unico(string texto) => Assert.Single(Detector.Encontrar(texto));

    [Theory]
    [InlineData("CPF: 100.007.919-89.")]
    [InlineData("cpf 10000791989, ok")]
    [InlineData("100 007 919 89")]
    [InlineData("100007919-89")]
    [InlineData("(100.007.919-89)")]
    [InlineData("Titular: João; CPF=100.007.919-89; ativo")]
    public void Cpf_valido_em_varios_formatos_e_encontrado(string texto)
    {
        var achado = Unico(texto);
        Assert.Equal(TipoDeDado.Cpf, achado.Tipo);
        Assert.Equal(Cpf, new string(achado.Valor.Where(char.IsAsciiDigit).ToArray()));
    }

    [Theory]
    [InlineData("pedido 10000791988")]            // dígito verificador errado
    [InlineData("111.111.111-11")]                // todos iguais passam na conta, mas não são CPF
    [InlineData("nota 210000791989")]             // CPF dentro de um número maior
    [InlineData("código 10000791989A")]           // colado em letra
    [InlineData("ref ABC10000791989")]
    [InlineData("1.100.007.919-89")]
    [InlineData("10000791989.5")]
    public void Sequencia_que_parece_cpf_mas_nao_e_fica_de_fora(string texto) =>
        Assert.DoesNotContain(Detector.Encontrar(texto), a => a.Tipo == TipoDeDado.Cpf);

    [Theory]
    [InlineData("contato: pessoa@example.com.", "pessoa@example.com")]
    [InlineData("<Pessoa.Nome+tag@Sub.Example.COM>", "Pessoa.Nome+tag@Sub.Example.COM")]
    [InlineData("e-mail:pessoa_1@example.com;", "pessoa_1@example.com")]
    [InlineData("\"a@example.com\"", "a@example.com")]
    public void Email_e_encontrado_sem_pontuacao_vizinha(string texto, string esperado) =>
        Assert.Equal(esperado, Unico(texto).Valor);

    [Theory]
    [InlineData("pessoa@localhost")]
    [InlineData("arroba solta @ aqui")]
    [InlineData("@example.com")]
    [InlineData("pessoa@.com")]
    public void Texto_com_arroba_que_nao_e_email_fica_de_fora(string texto) =>
        Assert.Empty(Detector.Encontrar(texto));

    [Fact]
    public void Email_com_digitos_de_cpf_e_um_achado_so_do_tipo_email()
    {
        var achado = Unico($"{Cpf}@example.com");
        Assert.Equal(TipoDeDado.Email, achado.Tipo);
    }

    [Theory]
    [InlineData("(11) 91234-5678")]
    [InlineData("11 91234-5678")]
    [InlineData("+55 11 91234-5678")]
    [InlineData("+5511912345678")]
    [InlineData("11912345678")]
    [InlineData("(21) 3123-4567")]
    [InlineData("21 3123 4567")]
    [InlineData("tel:(11)91234-5678.")]
    public void Telefone_em_varios_formatos_e_encontrado(string texto) =>
        Assert.Equal(TipoDeDado.Telefone, Unico(texto).Tipo);

    [Theory]
    [InlineData("pedido 1231234567")]           // 10 dígitos crus: parece código, não telefone
    [InlineData("CEP 01310-100")]
    [InlineData("data 2026-12-10")]
    [InlineData("10/12/2026 às 14:30")]
    [InlineData("R$ 1.234.567,89")]
    [InlineData("(11) 1234-5678")]              // fixo começa de 2 a 5
    [InlineData("(01) 91234-5678")]             // DDD não começa com 0
    [InlineData("versão 11.91234.5678")]
    [InlineData("id 119123456789")]
    public void Numero_que_nao_e_telefone_fica_de_fora(string texto) =>
        Assert.DoesNotContain(Detector.Encontrar(texto), a => a.Tipo == TipoDeDado.Telefone);

    [Fact]
    public void Onze_digitos_que_sao_cpf_valido_e_tambem_parecem_celular_sao_mascarados_de_qualquer_jeito()
    {
        // 11912345684 tem dígito de CPF válido e formato de celular de São Paulo. Os dois são dados pessoais.
        var achado = Unico("ligar ou consultar 11912345684");

        Assert.Equal(TipoDeDado.Cpf, achado.Tipo);
        Assert.DoesNotContain("11912345684", Mascara.Aplicar("ligar ou consultar 11912345684"));
    }

    [Fact]
    public void Varios_dados_no_mesmo_texto_saem_em_ordem_e_sem_sobreposicao()
    {
        var texto = $"Cliente CPF {CpfFormatado}, e-mail cliente@example.com, celular (11) 91234-5678 e outro CPF 10001583816.";

        var achados = Detector.Encontrar(texto);

        Assert.Equal([TipoDeDado.Cpf, TipoDeDado.Email, TipoDeDado.Telefone, TipoDeDado.Cpf], achados.Select(a => a.Tipo));
        Assert.True(achados.Zip(achados.Skip(1)).All(p => p.First.Fim <= p.Second.Inicio));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Texto sem nenhum dado pessoal, com acentuação: ação, côco, pão.")]
    public void Texto_vazio_ou_sem_dados_nao_tem_achados(string? texto) =>
        Assert.Empty(Detector.Encontrar(texto));

    [Fact]
    public async Task Entrada_patologica_termina_rapido()
    {
        var hostil = new string('a', 200_000) + "@" + string.Concat(Enumerable.Repeat("a.", 50_000)) + "!";

        var tarefa = Task.Run(() => Detector.Encontrar(hostil));

        Assert.Same(tarefa, await Task.WhenAny(tarefa, Task.Delay(TimeSpan.FromSeconds(10))));
    }
}
