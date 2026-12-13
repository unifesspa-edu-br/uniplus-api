namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Xunit;

public sealed class SessaoELiberacaoDaBancaTests
{
    private static readonly DateTimeOffset Data = new(2027, 2, 1, 3, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Criar_SessaoPresencialELiberacaoUtc_ConservaOsDois()
    {
        Result<SessaoELiberacaoDaBanca> resultado = SessaoELiberacaoDaBanca.Criar(new("PRESENCIAL", "Sala 3"), new(Data), "Entrevista 1");

        resultado.IsSuccess.Should().BeTrue();
        (resultado.Value!.Sessao!.Forma, resultado.Value.Sessao.Local, resultado.Value.Liberacao!.Data).Should().Be(("PRESENCIAL", "Sala 3", Data));
    }

    [Fact]
    public void Criar_SessaoPorVideoconferencia_NormalizaOEndereco()
    {
        Result<SessaoELiberacaoDaBanca> resultado = SessaoELiberacaoDaBanca.Criar(new("VIDEOCONFERENCIA", EnderecoInstitucional: " HTTPS://Sala.Exemplo.test/a "), null, "Entrevista 1");

        resultado.Value!.Sessao!.EnderecoInstitucional.Should().Be("https://sala.exemplo.test/a");
    }

    [Fact]
    public void Criar_SemNenhumaDeclaracao_DevolveAmbasAusentes()
    {
        Result<SessaoELiberacaoDaBanca> resultado = SessaoELiberacaoDaBanca.Criar(null, null, "Entrevista 1");

        (resultado.IsSuccess, resultado.Value!.Sessao, resultado.Value.Liberacao).Should().Be((true, null, null));
    }

    [Fact]
    public void Criar_SessaoELiberacaoInvalidas_AcumulaNaOrdemCitandoValorEBanca()
    {
        Result<SessaoELiberacaoDaBanca> resultado = SessaoELiberacaoDaBanca.Criar(new("OUTRA"), new(Data, "MARCO_DESCONHECIDO"), "Entrevista 2");

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            ("formaDaSessao", BancaErrorCodes.FormaDaSessaoIncoerente, "A forma da sessão \"OUTRA\" informada na banca \"Entrevista 2\" não é aceita com os dados enviados. Para sessão presencial, informe só o local; para videoconferência, informe só o endereço institucional de acesso."),
            ("declaracaoDeParticipacao.liberacao", BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente, "O marco de liberação \"MARCO_DESCONHECIDO\" informado na banca \"Entrevista 2\" não é reconhecido. Informe uma data de liberação válida."));
    }

    [Fact]
    public void Criar_FormaAusenteNoBlocoDaSessao_Recusa()
    {
        Result<SessaoELiberacaoDaBanca> resultado = SessaoELiberacaoDaBanca.Criar(new(null, "Sala 3"), null, "Entrevista 1");

        resultado.Errors.Should().ContainSingle().Which.Error.Message.Should().StartWith("A forma da sessão não foi informada na banca \"Entrevista 1\".");
    }

    [Theory]
    [InlineData("PRESENCIAL", null, null)]
    [InlineData("PRESENCIAL", "Sala 3", "https://sala.exemplo.test")]
    [InlineData("VIDEOCONFERENCIA", "Sala 3", "https://sala.exemplo.test")]
    [InlineData("VIDEOCONFERENCIA", null, "http://sala.exemplo.test")]
    [InlineData("VIDEOCONFERENCIA", null, null)]
    public void Criar_FormaComDadoDeOutraForma_RecusaComOCodigoDaSessao(string forma, string? local, string? endereco)
    {
        Result<SessaoELiberacaoDaBanca> resultado = SessaoELiberacaoDaBanca.Criar(new(forma, local, endereco), null, "Entrevista 1");

        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(BancaErrorCodes.FormaDaSessaoIncoerente);
    }

    [Fact]
    public void Criar_EnderecoComCredenciais_RecusaSemCitarOEndereco()
    {
        Result<SessaoELiberacaoDaBanca> resultado = SessaoELiberacaoDaBanca.Criar(new("VIDEOCONFERENCIA", EnderecoInstitucional: "https://usuario:segredo@sala.exemplo.test"), null, "Entrevista 1");

        resultado.Errors.Single().Error.Message.Should().NotContain("segredo").And.NotContain("usuario");
    }

    [Fact]
    public void Criar_FormaLongaDemais_CitaNoMaximo60CaracteresContandoAsReticencias()
    {
        string forma = new('F', 70);

        Result<SessaoELiberacaoDaBanca> resultado = SessaoELiberacaoDaBanca.Criar(new(forma), null, "Entrevista 1");

        resultado.Errors.Single().Error.Message.Should().Contain($"\"{new string('F', 59)}…\"").And.NotContain(new string('F', 60));
    }

    [Fact]
    public void Criar_FormaComExatos60Caracteres_CitaSemReticencias()
    {
        string forma = new('F', 60);

        Result<SessaoELiberacaoDaBanca> resultado = SessaoELiberacaoDaBanca.Criar(new(forma), null, "Entrevista 1");

        resultado.Errors.Single().Error.Message.Should().Contain($"\"{forma}\"").And.NotContain("…");
    }

    [Fact]
    public void Criar_LiberacaoSemDataNemMarco_RecusaDizendoQueFaltaAData()
    {
        Result<SessaoELiberacaoDaBanca> resultado = SessaoELiberacaoDaBanca.Criar(null, new(null), "Entrevista 1");

        resultado.Errors.Select(static erro => (erro.Error.Code, erro.Error.Message)).Should().Equal(
            (BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente, "A data de liberação da declaração não foi informada na banca \"Entrevista 1\". Informe uma data de liberação válida."));
    }

    [Fact]
    public void Criar_LiberacaoForaDoUtc_RecusaCitandoOInstanteEscrito()
    {
        DateTimeOffset local = Data.ToOffset(TimeSpan.FromHours(-3));

        Result<SessaoELiberacaoDaBanca> resultado = SessaoELiberacaoDaBanca.Criar(null, new(local), "Entrevista 1");

        resultado.Errors.Single().Error.Message.Should().Contain("\"2027-02-01T00:00:00.0000000-03:00\"")
            .And.Contain("-03:00").And.Contain("não está em UTC");
    }

    [Fact]
    public void Criar_MarcoQueSoChegaComData_ContinuaRecusado()
    {
        Result<SessaoELiberacaoDaBanca> resultado = SessaoELiberacaoDaBanca.Criar(null, new(Data, "RESULTADO_DEFINITIVO_PUBLICADO"), "Entrevista 1");

        resultado.Errors.Select(static erro => erro.Error.Code).Should().Equal(BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente);
    }
}
