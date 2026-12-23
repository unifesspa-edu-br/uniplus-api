namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Xunit;

public sealed class DistribuicaoDosCadastrosDaBancaTests
{
    [Theory]
    [InlineData("AUTOMATICA", FormaDeAtribuicaoAosAvaliadores.Automatica)]
    [InlineData("MANUAL", FormaDeAtribuicaoAosAvaliadores.Manual)]
    [InlineData("ESCOLHA_DO_AVALIADOR", FormaDeAtribuicaoAosAvaliadores.EscolhaDoAvaliador)]
    public void Criar_ValoresValidos_ConservaDeclaracao(string codigo, FormaDeAtribuicaoAosAvaliadores esperada)
    {
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar(1, codigo, "Entrevista 1");
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.LimiteDeCadastrosPorAvaliador.Should().Be(1);
        resultado.Value.FormaDeAtribuicaoAosAvaliadores.Should().Be(esperada);
    }

    [Fact]
    public void Criar_CamposAusentes_AceitaAusencia()
    {
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar(null, null, "Entrevista 1");
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.LimiteDeCadastrosPorAvaliador.Should().BeNull();
        resultado.Value.FormaDeAtribuicaoAosAvaliadores.Should().BeNull();
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(-1, "-1")]
    [InlineData(1.5, "1,5")]
    [InlineData(2147483648, "2147483648")]
    public void Criar_LimiteInvalidoEFormaDesconhecida_AcumulaRecusas(double limite, string textoDoLimite)
    {
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar((decimal)limite, "DESCONHECIDA", "Entrevista 1");
        resultado.Errors.Select(erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            ("limiteDeCadastrosPorAvaliador", BancaErrorCodes.LimiteDeCadastrosInvalido, $"O limite de cadastros \"{textoDoLimite}\" informado na banca \"Entrevista 1\" não é aceito. Informe um número inteiro maior que zero."),
            ("formaDeAtribuicaoAosAvaliadores", BancaErrorCodes.FormaDeAtribuicaoInvalida, "A forma de atribuição \"DESCONHECIDA\" informada na banca \"Entrevista 1\" não é aceita. Use automática, manual ou escolha pelo avaliador."));
    }

    [Theory]
    [InlineData("AUTOMATICA")]
    [InlineData("MANUAL")]
    [InlineData(null)]
    public void RecusaDaFormaAoAssumir_FormaSemEscolhaOuNaoDeclarada_OrientaAProcurarAPresidencia(string? forma) =>
        Distribuicao(null, forma).RecusaDaFormaAoAssumir().Should().Be(new DomainError(BancaErrorCodes.NaoPermiteAssumir,
            "Nesta banca quem avalia não escolhe os cadastros. Peça a atribuição à presidência."));

    [Fact]
    public void RecusaDaFormaAoAssumir_EscolhaDoAvaliador_NaoRecusa() =>
        Distribuicao(null, "ESCOLHA_DO_AVALIADOR").RecusaDaFormaAoAssumir().Should().BeNull();

    [Theory]
    [InlineData(null, 1000)]
    [InlineData(3, 0)]
    [InlineData(3, 2)]
    public void RecusaDoLimiteAoAssumir_SemLimiteOuAbaixoDele_NaoRecusa(int? limite, int emAnalise) =>
        Distribuicao(limite, null).RecusaDoLimiteAoAssumir(emAnalise).Should().BeNull();

    [Theory]
    [InlineData(3, 3, "3 cadastros")]
    [InlineData(3, 4, "3 cadastros")]
    [InlineData(1, 1, "1 cadastro")]
    public void RecusaDoLimiteAoAssumir_NoLimiteOuAcima_InformaOLimite(int limite, int emAnalise, string quantidade) =>
        Distribuicao(limite, null).RecusaDoLimiteAoAssumir(emAnalise).Should().Be(new DomainError(AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido,
            $"Nesta banca cada pessoa fica com no máximo {quantidade} em análise."));

    [Fact]
    public void RecusaDoLimiteAoAtribuir_SomaAteOLimiteMenor_NaoRecusa() =>
        DistribuicaoDosCadastrosDaBanca.RecusaDoLimiteAoAtribuir([Distribuicao(3, null), Distribuicao(9, null), Distribuicao(null, null)], 0)
            .Should().BeNull();

    [Fact]
    public void RecusaDoLimiteAoAtribuir_SomaAcimaDoMenorLimite_InformaOMenor() =>
        DistribuicaoDosCadastrosDaBanca.RecusaDoLimiteAoAtribuir([Distribuicao(9, null), Distribuicao(3, null)], 2).Should().Be(
            new DomainError(AvaliacaoDaConvocacaoErrorCodes.LimiteAtingido, "Esta atribuição passa do limite de 3 cadastros em análise por pessoa nesta banca."));

    [Fact]
    public void RecusaDoLimiteAoAtribuir_SemLimiteDeclarado_NaoRecusa() =>
        DistribuicaoDosCadastrosDaBanca.RecusaDoLimiteAoAtribuir([Distribuicao(null, null)], 1000).Should().BeNull();

    [Fact]
    public void RecusaDoLimiteAoAtribuir_NenhumCadastroEntrando_NaoRecusa() =>
        DistribuicaoDosCadastrosDaBanca.RecusaDoLimiteAoAtribuir([], 1000).Should().BeNull();

    private static DistribuicaoDosCadastrosDaBanca Distribuicao(int? limite, string? forma) =>
        DistribuicaoDosCadastrosDaBanca.Criar(limite, forma, "Entrevista 1").Value!;

    [Fact]
    public void Criar_FormaMuitoLonga_CitaNoMaximoSessentaCaracteres()
    {
        string longa = new('x', 200);
        Result<DistribuicaoDosCadastrosDaBanca> resultado = DistribuicaoDosCadastrosDaBanca.Criar(null, longa, "Entrevista 1");
        string mensagem = resultado.Errors.Should().ContainSingle().Subject.Error.Message;
        mensagem.Should().Contain(new string('x', 59) + "…").And.NotContain(new string('x', 60));
    }
}
