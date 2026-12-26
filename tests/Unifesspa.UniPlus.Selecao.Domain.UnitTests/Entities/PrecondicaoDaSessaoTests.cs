namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class PrecondicaoDaSessaoTests
{
    private readonly SessaoAgendada _sessao = new SessaoAgendadaBuilder().Build();

    [Fact]
    public void ConferirPrecondicao_VersaoAtualOuCuringa_Aceita()
    {
        _sessao.ETag.Should().Be("\"1\"");
        _sessao.ConferirPrecondicao(PrecondicaoIfMatch.DeTags(["\"9\"", "\"1\""])).IsSuccess.Should().BeTrue();
        _sessao.ConferirPrecondicao(PrecondicaoIfMatch.Curinga).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void ConferirPrecondicao_AusenteOuDeOutraVersao_Recusa()
    {
        _sessao.ConferirPrecondicao(PrecondicaoIfMatch.Ausente).Error!.Code.Should().Be(SessaoDaBancaErrorCodes.PrecondicaoRequerida);
        _sessao.ConferirPrecondicao(PrecondicaoIfMatch.DeTags(["\"2\""])).Error!.Code.Should().Be(SessaoDaBancaErrorCodes.PrecondicaoFalhou);
    }

    [Fact]
    public void ExigirPrecondicao_AntesDeLerASessao_RecusaSoAAusente()
    {
        SessaoAgendada.ExigirPrecondicao(PrecondicaoIfMatch.Ausente).Error!.Code.Should().Be(SessaoDaBancaErrorCodes.PrecondicaoRequerida);
        SessaoAgendada.ExigirPrecondicao(PrecondicaoIfMatch.DeTags(["\"2\""])).IsSuccess.Should().BeTrue();
    }
}
