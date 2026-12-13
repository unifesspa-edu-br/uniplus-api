namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Xunit;

public sealed class DeclaracoesDaSessaoEDaLiberacaoTests
{
    [Theory]
    [InlineData("PRESENCIAL", "Sala 1", null)]
    [InlineData("VIDEOCONFERENCIA", null, "https://instituicao.example/sala")]
    public void Violacoes_SessaoCoerente_NaoRecusa(string forma, string? local, string? endereco)
    {
        SessaoDaBanca.Criar(forma, local, endereco, "banca de teste").IsSuccess.Should().BeTrue();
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
        SessaoDaBanca.Criar(forma, local, endereco, "banca de teste").Errors
            .Select(static erro => erro.Error.Code).Should().Equal(BancaErrorCodes.FormaDaSessaoIncoerente);
    }

    [Theory]
    [InlineData("2026-12-12T12:00:00Z", true)]
    [InlineData("2026-12-12T12:00:00+00:00", true)]
    [InlineData("2026-12-12T12:00:00-03:00", true)]
    [InlineData("2026-12-12T12:00:00", false)]
    [InlineData("invalida", false)]
    [InlineData(null, false)]
    public void Ler_ExigeDeslocamentoExplicito(string? texto, bool valido)
    {
        LeituraDaDataDeLiberacao.Ler(texto).HasValue.Should().Be(valido);
    }

    [Fact]
    public void Violacoes_DeclaracoesIndependentesInvalidas_AcumulaNaOrdem()
    {
        Result<SessaoDaBanca> sessao = SessaoDaBanca.Criar("PRESENCIAL", null, null, "banca de teste");
        Result<LiberacaoDaDeclaracaoDeParticipacao> liberacao = LiberacaoDaDeclaracaoDeParticipacao.Criar(null, "banca de teste", "qualquer");
        sessao.Errors.Concat(liberacao.Errors).Select(static erro => (erro.Field, erro.Error.Code, erro.Error.Message)).Should().Equal(
            ("formaDaSessao", BancaErrorCodes.FormaDaSessaoIncoerente, "A forma da sessão \"PRESENCIAL\" informada na banca \"banca de teste\" não é aceita com os dados enviados. Para sessão presencial, informe só o local; para videoconferência, informe só o endereço institucional de acesso."),
            ("declaracaoDeParticipacao.liberacao", BancaErrorCodes.LiberacaoDaDeclaracaoIncoerente, "O marco de liberação \"qualquer\" informado na banca \"banca de teste\" não é reconhecido. Informe uma data de liberação válida."));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("RESULTADO_DEFINITIVO_PUBLICADO")]
    public void Criar_MarcoOuDataAusente_Recusa(string? marco)
    {
        LiberacaoDaDeclaracaoDeParticipacao.Criar(null, "banca de teste", marco).IsFailure.Should().BeTrue();
    }
    [Fact]
    public void Criar_DataUtcComMarco_RecusaMesmoMarcoConhecido()
    {
        DateTimeOffset data = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
        LiberacaoDaDeclaracaoDeParticipacao.Criar(data, "banca de teste", "RESULTADO_DEFINITIVO_PUBLICADO").IsFailure.Should().BeTrue();
        LiberacaoDaDeclaracaoDeParticipacao.Criar(data, "banca de teste").Value?.Data.Should().Be(data);
        LiberacaoDaDeclaracaoDeParticipacao.Criar(data.ToOffset(TimeSpan.FromHours(-3)), "banca de teste").IsFailure.Should().BeTrue();
    }
}
