namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ParametrosDaEntrevistaTests
{
    [Theory(DisplayName = "A discussão é gravada quando a unidade não escolheu ou escolheu gravar")]
    [InlineData(null, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void GravaADiscussao_ConformeEscolha_RetornaSeGrava(bool? escolha, bool grava) =>
        ParametrosDaEntrevista.Conferir(20, null, null, null, escolha).Value!.GravaADiscussao.Should().Be(grava);

    [Theory(DisplayName = "A duração é obrigatória e começa em um minuto")]
    [InlineData(null, false)]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Conferir_Duracao_ExigeUmMinuto(int? duracao, bool aceita) =>
        Recusas(ParametrosDaEntrevista.Conferir(duracao, null, null, null, null)).Should()
            .Equal(aceita ? [] : [("duracaoEmMinutos", CadastroDaBancaErrorCodes.DuracaoDaEntrevistaInvalida)]);

    [Theory(DisplayName = "A tolerância de atraso da pessoa candidata é opcional e aceita zero")]
    [InlineData(null, true)]
    [InlineData(0, true)]
    [InlineData(90, true)]
    [InlineData(-1, false)]
    public void Conferir_ToleranciaDaPessoaCandidata_AceitaZeroOuMais(int? tolerancia, bool aceita) =>
        Recusas(ParametrosDaEntrevista.Conferir(20, tolerancia, null, null, null)).Should()
            .Equal(aceita ? [] : [("toleranciaDeAtrasoDaPessoaCandidataEmMinutos", CadastroDaBancaErrorCodes.ToleranciaDeAtrasoInvalida)]);

    [Theory(DisplayName = "A tolerância de atraso da banca é opcional e aceita zero")]
    [InlineData(null, true)]
    [InlineData(0, true)]
    [InlineData(90, true)]
    [InlineData(-1, false)]
    public void Conferir_ToleranciaDaBanca_AceitaZeroOuMais(int? tolerancia, bool aceita) =>
        Recusas(ParametrosDaEntrevista.Conferir(20, null, tolerancia, null, null)).Should()
            .Equal(aceita ? [] : [("toleranciaDeAtrasoDaBancaEmMinutos", CadastroDaBancaErrorCodes.ToleranciaDeAtrasoInvalida)]);

    [Fact(DisplayName = "As duas tolerâncias inválidas são recusadas juntas, e cada mensagem diz de quem é")]
    public void Conferir_DuasTolerancias_DizemDeQuemSao() =>
        ParametrosDaEntrevista.Conferir(20, -1, -1, null, null).Errors.Select(static erro => (erro.Field, erro.Error.Message)).Should().Equal(
            ("toleranciaDeAtrasoDaPessoaCandidataEmMinutos",
                "Informe a tolerância de atraso da pessoa candidata em minutos, a partir de zero, ou deixe em branco."),
            ("toleranciaDeAtrasoDaBancaEmMinutos", "Informe a tolerância de atraso da banca em minutos, a partir de zero, ou deixe em branco."));

    [Theory(DisplayName = "A antecedência mínima do aviso é opcional e aceita zero")]
    [InlineData(null, true)]
    [InlineData(0, true)]
    [InlineData(48, true)]
    [InlineData(-1, false)]
    public void Conferir_Antecedencia_AceitaZeroOuMais(int? antecedencia, bool aceita) =>
        Recusas(ParametrosDaEntrevista.Conferir(20, null, null, antecedencia, null)).Should()
            .Equal(aceita ? [] : [("antecedenciaMinimaDeAvisoEmHoras", CadastroDaBancaErrorCodes.AntecedenciaMinimaDeAvisoInvalida)]);

    [Fact(DisplayName = "As quatro recusas saem juntas, na ordem dos parâmetros")]
    public void Conferir_TudoInvalido_AcumulaAsRecusas() =>
        Recusas(ParametrosDaEntrevista.Conferir(0, -1, -1, -1, null)).Should().Equal(
            ("duracaoEmMinutos", CadastroDaBancaErrorCodes.DuracaoDaEntrevistaInvalida),
            ("toleranciaDeAtrasoDaPessoaCandidataEmMinutos", CadastroDaBancaErrorCodes.ToleranciaDeAtrasoInvalida),
            ("toleranciaDeAtrasoDaBancaEmMinutos", CadastroDaBancaErrorCodes.ToleranciaDeAtrasoInvalida),
            ("antecedenciaMinimaDeAvisoEmHoras", CadastroDaBancaErrorCodes.AntecedenciaMinimaDeAvisoInvalida));

    [Fact(DisplayName = "Parâmetros são iguais quando cada um é igual")]
    public void Igualdade_ComparaCadaUm()
    {
        ParametrosDaEntrevista referencia = Conferidos(20, 10, 5, 48);

        referencia.Should().Be(Conferidos(20, 10, 5, 48));
        new[] { Conferidos(30, 10, 5, 48), Conferidos(20, null, 5, 48), Conferidos(20, 10, null, 48), Conferidos(20, 5, 10, 48),
                Conferidos(20, 10, 5, null) }
            .Should().NotContain(referencia);
    }

    private static ParametrosDaEntrevista Conferidos(int duracao, int? daPessoaCandidata, int? daBanca, int? antecedencia) =>
        ParametrosDaEntrevista.Conferir(duracao, daPessoaCandidata, daBanca, antecedencia, null).Value!;

    private static IEnumerable<(string?, string)> Recusas(Result<ParametrosDaEntrevista> conferidos) =>
        conferidos.Errors.Select(static erro => (erro.Field, erro.Error.Code));
}
