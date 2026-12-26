namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Xunit;

/// <summary>Quem pode recorrer, pela declaração do edital e pela participação da pessoa no resultado (UNI-REQ-0270).</summary>
public sealed class DireitoDeRecorrerTests
{
    private static readonly DecisaoContestada Primeira = Decisao();
    private static readonly DecisaoContestada Segunda = Decisao();

    [Theory(DisplayName = "Quem participou contesta qualquer decisão sua quando o edital não exige resultado desfavorável")]
    [InlineData(QuemPodeRecorrer.TodosOsParticipantesDoAto)]
    [InlineData(QuemPodeRecorrer.CadaUmContraOProprioResultado)]
    public void Conferir_SemExigirDesfavoravel_DevolveTodas(QuemPodeRecorrer quemPode)
    {
        ParticipacaoNoResultado participacao = ParticipacaoNoResultado.Com(new DecisaoDaPessoa(Primeira, false), new DecisaoDaPessoa(Segunda, null));

        DireitoDeRecorrer.Conferir(quemPode, participacao).Value.Should().Equal(Primeira, Segunda);
    }

    [Fact(DisplayName = "Com resultado desfavorável exigido, só as decisões desfavoráveis podem ser contestadas")]
    public void Conferir_SoDesfavoravel_DevolveSoAsDesfavoraveis()
    {
        ParticipacaoNoResultado participacao = ParticipacaoNoResultado.Com(new DecisaoDaPessoa(Primeira, false), new DecisaoDaPessoa(Segunda, true));

        DireitoDeRecorrer.Conferir(QuemPodeRecorrer.SoQuemTeveResultadoDesfavoravel, participacao).Value.Should().Equal(Segunda);
    }

    [Fact(DisplayName = "Sem decisão desfavorável, a pessoa não recorre quando o edital a exige")]
    public void Conferir_SoDesfavoravelSemNenhuma_Recusa() =>
        Codigo(QuemPodeRecorrer.SoQuemTeveResultadoDesfavoravel, ParticipacaoNoResultado.Com(new DecisaoDaPessoa(Primeira, false)))
            .Should().Be(RecursoErrorCodes.ResultadoNaoDesfavoravel);

    [Fact(DisplayName = "Uma decisão que o sistema não sabe classificar impede a lista quando o edital exige resultado desfavorável")]
    public void Conferir_SoDesfavoravelComDesconhecida_Recusa() =>
        Codigo(
            QuemPodeRecorrer.SoQuemTeveResultadoDesfavoravel,
            ParticipacaoNoResultado.Com(new DecisaoDaPessoa(Primeira, true), new DecisaoDaPessoa(Segunda, null)))
            .Should().Be(RecursoErrorCodes.ResultadoAindaNaoDisponivel);

    [Theory(DisplayName = "Participação desconhecida e ausência de participação têm recusas próprias, seja quem for que possa recorrer")]
    [InlineData(QuemPodeRecorrer.TodosOsParticipantesDoAto)]
    [InlineData(QuemPodeRecorrer.CadaUmContraOProprioResultado)]
    [InlineData(QuemPodeRecorrer.SoQuemTeveResultadoDesfavoravel)]
    public void Conferir_SemParticipacao_Recusa(QuemPodeRecorrer quemPode)
    {
        Codigo(quemPode, ParticipacaoNoResultado.Desconhecida).Should().Be(RecursoErrorCodes.ResultadoAindaNaoDisponivel);
        Codigo(quemPode, ParticipacaoNoResultado.NaoParticipou).Should().Be(RecursoErrorCodes.NaoParticipouDoResultado);
    }

    [Fact(DisplayName = "Participação sem decisão é erro de programação")]
    public void Com_SemDecisao_Lanca() =>
        FluentActions.Invoking(static () => ParticipacaoNoResultado.Com()).Should().Throw<ArgumentException>();

    private static string Codigo(QuemPodeRecorrer quemPode, ParticipacaoNoResultado participacao) =>
        DireitoDeRecorrer.Conferir(quemPode, participacao).Error!.Code;

    private static DecisaoContestada Decisao() =>
        DecisaoContestada.Criar(LugarDaDecisao.DaFase(Guid.CreateVersion7()), TipoMotivoDeDecisao.Classificacao, null, null);
}
