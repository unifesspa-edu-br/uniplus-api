namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Manifestacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

using static PrazosDeTeste;

public sealed class PeriodoDaManifestacaoTests
{
    [Fact(DisplayName = "O período guarda as datas em UTC e descarta o que passa de microssegundos")]
    public void Criar_GuardaEmUtcEMicrossegundos()
    {
        PeriodoDaManifestacao periodo = Periodo(Inicio.AddTicks(9), Fim.AddTicks(9));

        periodo.Inicio.Should().BeExactly(new DateTimeOffset(2027, 1, 29, 15, 0, 0, TimeSpan.Zero));
        periodo.Fim.Should().BeExactly(new DateTimeOffset(2027, 2, 13, 2, 59, 0, TimeSpan.Zero));
    }

    [Fact(DisplayName = "Sem as duas datas, as duas são pedidas de uma vez")]
    public void Criar_SemDatas_PedeAsDuas() =>
        CamposECodigos(PeriodoDaManifestacao.Criar(null, null).Errors).Should().Equal(
            ("inicio", CodigosDeValidacao.Obrigatorio), ("fim", CodigosDeValidacao.Obrigatorio));

    [Fact(DisplayName = "Sem uma das datas, só ela é pedida e a ordem entre elas não é conferida")]
    public void Criar_SemUmaData_PedeSoEla()
    {
        CamposECodigos(PeriodoDaManifestacao.Criar(null, Fim).Errors).Should().Equal(("inicio", CodigosDeValidacao.Obrigatorio));
        CamposECodigos(PeriodoDaManifestacao.Criar(Inicio, null).Errors).Should().Equal(("fim", CodigosDeValidacao.Obrigatorio));
    }

    [Theory(DisplayName = "O fim igual ou anterior ao início é recusado, contado em microssegundos")]
    [InlineData(-10)]
    [InlineData(0)]
    [InlineData(9)]
    public void Criar_FimNaoPosterior_Recusa(long ticksDepoisDoInicio) =>
        CamposECodigos(PeriodoDaManifestacao.Criar(Inicio, Inicio.AddTicks(ticksDepoisDoInicio)).Errors)
            .Should().Equal(("fim", ManifestacaoDeInteresseErrorCodes.PrazoComFimNaoPosterior));

    [Fact(DisplayName = "O fim um microssegundo depois do início é aceito")]
    public void Criar_FimUmMicrossegundoDepois_Aceita() =>
        PeriodoDaManifestacao.Criar(Inicio, Inicio.AddMicroseconds(1)).IsSuccess.Should().BeTrue();

    [Fact(DisplayName = "O início e o fim fazem parte do prazo")]
    public void SituacaoEm_BordasInclusivas()
    {
        PeriodoDaManifestacao periodo = Periodo();

        periodo.SituacaoEm(AntesDoInicio).Should().Be(SituacaoDoPrazoDaManifestacao.AindaNaoAberto);
        periodo.SituacaoEm(Inicio).Should().Be(SituacaoDoPrazoDaManifestacao.Aberto);
        periodo.SituacaoEm(Fim).Should().Be(SituacaoDoPrazoDaManifestacao.Aberto);
        periodo.SituacaoEm(DepoisDoFim).Should().Be(SituacaoDoPrazoDaManifestacao.Encerrado);
    }

    [Fact(DisplayName = "Antes de começar, o prazo muda livremente")]
    public void RecusasDaAlteracao_AntesDoInicio_Nenhuma() =>
        Periodo().RecusasDaAlteracao(Inicio.AddDays(-1), Fim.AddDays(-1), AntesDoInicio, Belem).Should().BeEmpty();

    [Fact(DisplayName = "No instante do início, o início já não muda e o fim já não se antecipa")]
    public void RecusasDaAlteracao_NoInstanteDoInicio_Recusa() =>
        CamposECodigos(Periodo().RecusasDaAlteracao(Inicio.AddDays(1), Fim.AddMicroseconds(-1), Inicio, Belem)).Should().Equal(
            ("inicio", ManifestacaoDeInteresseErrorCodes.PrazoIniciadoSoPodeSerAdiado),
            ("fim", ManifestacaoDeInteresseErrorCodes.PrazoIniciadoSoPodeSerAdiado));

    [Theory(DisplayName = "Depois de começar, o início não se adianta nem se atrasa, mesmo sem o fim informado")]
    [InlineData(-1)]
    [InlineData(1)]
    public void RecusasDaAlteracao_InicioMudado_Recusa(double microssegundos) =>
        CamposECodigos(Periodo().RecusasDaAlteracao(Inicio.AddMicroseconds(microssegundos), null, Fim, Belem))
            .Should().Equal(("inicio", ManifestacaoDeInteresseErrorCodes.PrazoIniciadoSoPodeSerAdiado));

    [Fact(DisplayName = "Depois de começar, o fim antecipado é recusado, mesmo sem o início informado")]
    public void RecusasDaAlteracao_FimAntecipado_Recusa() =>
        CamposECodigos(Periodo().RecusasDaAlteracao(null, Fim.AddMicroseconds(-1), Fim, Belem))
            .Should().Equal(("fim", ManifestacaoDeInteresseErrorCodes.PrazoIniciadoSoPodeSerAdiado));

    [Fact(DisplayName = "O prazo aberto ou encerrado aceita o adiamento e as mesmas datas")]
    public void RecusasDaAlteracao_AdiamentoOuMesmasDatas_Nenhuma()
    {
        Periodo().RecusasDaAlteracao(Inicio, Fim.AddMicroseconds(1), Inicio, Belem).Should().BeEmpty();
        Periodo().RecusasDaAlteracao(Inicio, Fim, Inicio, Belem).Should().BeEmpty();
        Periodo().RecusasDaAlteracao(Inicio, Fim.AddDays(5), DepoisDoFim, Belem).Should().BeEmpty();
    }

    [Fact(DisplayName = "O prazo encerrado reabre com o adiamento")]
    public void Adiamento_ReabreOPrazoEncerrado()
    {
        Periodo().SituacaoEm(DepoisDoFim).Should().Be(SituacaoDoPrazoDaManifestacao.Encerrado);
        Periodo(Inicio, Fim.AddDays(5)).SituacaoEm(DepoisDoFim).Should().Be(SituacaoDoPrazoDaManifestacao.Aberto);
    }

    [Fact(DisplayName = "A recusa da alteração diz quando o prazo começou, a data-limite atual e o fuso")]
    public void RecusasDaAlteracao_MensagemDizAsDatas() =>
        Periodo().RecusasDaAlteracao(null, Inicio, Inicio, Belem).Should().ContainSingle().Which.Error.Message.Should().Be(
            "O prazo da manifestação de interesse desta chamada começou em 29/01/2027 às 12h00, e a data-limite só pode ser adiada. "
            + "Informe um fim igual ou posterior ao atual. A data-limite atual é 12/02/2027 às 23h59, no horário de Belém (PA).");

    private static IEnumerable<(string?, string)> CamposECodigos(IEnumerable<FieldError> recusas) =>
        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code));
}
