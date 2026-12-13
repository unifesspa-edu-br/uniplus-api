namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Publicacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

using Xunit;

public sealed class ConferenciaDaSituacaoParaRetificarTests
{
    [Fact(DisplayName = "Processo publicado pode ser retificado")]
    public void ConferirSituacaoParaRetificar_Publicado_Aceita() =>
        TransicoesDaVersao.ConferirSituacaoParaRetificar(SituacaoDoProcessoSeletivo.Publicado).IsSuccess.Should().BeTrue();

    [Theory(DisplayName = "Situação não publicada conserva a causa da recusa")]
    [InlineData(SituacaoDoProcessoSeletivo.Rascunho, "Rascunho")]
    [InlineData(SituacaoDoProcessoSeletivo.Encerrado, "Encerrado")]
    [InlineData(SituacaoDoProcessoSeletivo.Cancelado, "Cancelado")]
    public void ConferirSituacaoParaRetificar_NaoPublicado_Recusa(SituacaoDoProcessoSeletivo situacao, string rotulo)
    {
        Result resultado = TransicoesDaVersao.ConferirSituacaoParaRetificar(situacao);
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.TransicaoInvalida");
        resultado.Error.Message.Should().Be($"Só é possível retificar um processo publicado — situação atual: {rotulo}.");
    }
}
