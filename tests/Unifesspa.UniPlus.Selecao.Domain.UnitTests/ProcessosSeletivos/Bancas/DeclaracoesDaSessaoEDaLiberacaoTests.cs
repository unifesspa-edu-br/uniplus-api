namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Results;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

public sealed class DeclaracoesDaSessaoEDaLiberacaoTests
{
    [Theory]
    [InlineData("PRESENCIAL", "Sala 1", null)]
    [InlineData("VIDEOCONFERENCIA", null, "https://instituicao.example/sala")]
    public void Violacoes_SessaoCoerente_NaoRecusa(string forma, string? local, string? endereco)
    {
        SessaoDaBanca.Criar(forma, local, endereco).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("PRESENCIAL", null, null)]
    [InlineData("PRESENCIAL", "Sala 1", "https://instituicao.example")]
    [InlineData("VIDEOCONFERENCIA", null, "http://instituicao.example")]
    [InlineData("VIDEOCONFERENCIA", "Sala 1", "https://instituicao.example")]
    [InlineData("VIDEOCONFERENCIA", null, "https://usuario@instituicao.example")]
    [InlineData("OUTRA", null, null)]
    public void Violacoes_SessaoIncoerente_Recusa(string forma, string? local, string? endereco)
    {
        SessaoDaBanca.Criar(forma, local, endereco).Errors
            .Select(static erro => erro.Error.Code).Should().Equal(BancaErrorCodes.FormaDaSessaoIncoerente);
    }

    [Theory]
    [InlineData("2026-12-12T12:00:00Z", true)]
    [InlineData("2026-12-12T12:00:00+00:00", true)]
    [InlineData("2026-12-12T12:00:00-03:00", false)]
    [InlineData("2026-12-12T12:00:00", false)]
    [InlineData("invalida", false)]
    [InlineData(null, false)]
    public void TentarLerData_ExigeInstanteUtc(string? texto, bool valido)
    {
        LeituraDaDataDeLiberacao.Ler(texto).HasValue.Should().Be(valido);
    }

    [Fact]
    public void Violacoes_DeclaracoesIndependentesInvalidas_AcumulaNaOrdem()
    {
        Result<SessaoDaBanca> sessao = SessaoDaBanca.Criar("PRESENCIAL", null, null);
        Result<LiberacaoDaDeclaracaoDeParticipacao> liberacao = LiberacaoDaDeclaracaoDeParticipacao.Criar(null, "qualquer");
        sessao.Errors.Concat(liberacao.Errors).Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            ("formaDaSessao", BancaErrorCodes.FormaDaSessaoIncoerente, "Informe apenas o local para sessão presencial ou apenas o endereço institucional HTTPS para videoconferência."),
            ("declaracaoDeParticipacao.liberacao", BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente, "Informe uma data de liberação."));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("RESULTADO_DEFINITIVO_PUBLICADO")]
    public void Criar_MarcoOuDataAusente_Recusa(string? marco)
    {
        LiberacaoDaDeclaracaoDeParticipacao.Criar(null, marco).IsFailure.Should().BeTrue();
    }
    [Fact]
    public void Criar_DataUtcComMarco_RecusaMesmoMarcoConhecido()
    {
        DateTimeOffset data = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
        LiberacaoDaDeclaracaoDeParticipacao.Criar(data, "RESULTADO_DEFINITIVO_PUBLICADO").IsFailure.Should().BeTrue();
        LiberacaoDaDeclaracaoDeParticipacao.Criar(data).Value?.Data.Should().Be(data);
        LiberacaoDaDeclaracaoDeParticipacao.Criar(data.ToOffset(TimeSpan.FromHours(-3))).IsFailure.Should().BeTrue();
    }
}
