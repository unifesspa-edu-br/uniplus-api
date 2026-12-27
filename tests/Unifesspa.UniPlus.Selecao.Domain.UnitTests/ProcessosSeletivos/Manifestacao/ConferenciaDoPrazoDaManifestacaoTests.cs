namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Manifestacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

using static PrazosDeTeste;

public sealed class ConferenciaDoPrazoDaManifestacaoTests
{
    [Theory(DisplayName = "Uma só manifestação admite só a 1ª chamada; a confirmação a cada chamada admite qualquer uma")]
    [InlineData(ManifestacaoDeInteresse.UmaVez, 1, true)]
    [InlineData(ManifestacaoDeInteresse.UmaVez, 2, false)]
    [InlineData(ManifestacaoDeInteresse.ConfirmaACadaChamada, 1, true)]
    [InlineData(ManifestacaoDeInteresse.ConfirmaACadaChamada, 7, true)]
    public void Primeiro_ChamadaAdmitidaConformeADeclaracao(ManifestacaoDeInteresse declaracao, int chamada, bool admitida) =>
        Recusas(Primeiro(declaracao, chamada)).Should().Equal(
            admitida ? [] : [("numero", ManifestacaoDeInteresseErrorCodes.ChamadaNaoAdmitida)]);

    [Fact(DisplayName = "A declaração fora do catálogo é erro de programação")]
    public void Chamada_DeclaracaoInvalida_Lanca() =>
        FluentActions.Invoking(() => ChamadaDaManifestacao.Conferir(default, NumeroDaChamada.Criar(1).Value!))
            .Should().Throw<ArgumentOutOfRangeException>();

    [Fact(DisplayName = "O primeiro prazo válido devolve a chamada e o período conferidos")]
    public void Primeiro_Valido_DevolveChamadaEPeriodo() =>
        Primeiro(ManifestacaoDeInteresse.UmaVez, 1).Value.Should().Be(Conferido(1, Inicio, Fim));

    [Fact(DisplayName = "Sem manifestação prevista, a chamada não é conferida contra a declaração")]
    public void Primeiro_NaoPrevista_NaoConfereAChamadaAdmitida() =>
        Recusas(Primeiro(null, 2)).Should().Equal((null, ManifestacaoDeInteresseErrorCodes.NaoPrevista));

    [Theory(DisplayName = "O número de chamada inválido é recusado sem a recusa da chamada admitida")]
    [InlineData(null)]
    [InlineData(0)]
    public void Primeiro_NumeroInvalido_Recusa(int? chamada) =>
        Recusas(Primeiro(ManifestacaoDeInteresse.UmaVez, chamada)).Should().Equal(("numero", CadastroDeReservaErrorCodes.NumeroDaChamadaInvalido));

    [Fact(DisplayName = "No primeiro prazo, as recusas saem todas de uma vez, na ordem das conferências")]
    public void Primeiro_TodasAsRecusas_SaemJuntasEmOrdem()
    {
        Recusas(ConferenciaDoPrazoDaManifestacao.ConferirPrimeiro(false, null, 0, Fim, Inicio)).Should().Equal(
            (null, ManifestacaoDeInteresseErrorCodes.FaseSemChamadas),
            (null, ManifestacaoDeInteresseErrorCodes.NaoPrevista),
            ("numero", CadastroDeReservaErrorCodes.NumeroDaChamadaInvalido),
            ("fim", ManifestacaoDeInteresseErrorCodes.PrazoComFimNaoPosterior));

        Recusas(ConferenciaDoPrazoDaManifestacao.ConferirPrimeiro(false, ManifestacaoDeInteresse.UmaVez, 2, null, null)).Should().Equal(
            (null, ManifestacaoDeInteresseErrorCodes.FaseSemChamadas),
            ("numero", ManifestacaoDeInteresseErrorCodes.ChamadaNaoAdmitida),
            ("inicio", CodigosDeValidacao.Obrigatorio),
            ("fim", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "Na alteração, as recusas saem todas de uma vez, e a do prazo que já começou vem por último")]
    public void Alteracao_TodasAsRecusas_SaemJuntasEmOrdem()
    {
        Recusas(Alteracao(false, Fim, Inicio, Inicio)).Should().Equal(
            (null, ManifestacaoDeInteresseErrorCodes.FaseSemChamadas),
            ("fim", ManifestacaoDeInteresseErrorCodes.PrazoComFimNaoPosterior),
            ("inicio", ManifestacaoDeInteresseErrorCodes.PrazoIniciadoSoPodeSerAdiado),
            ("fim", ManifestacaoDeInteresseErrorCodes.PrazoIniciadoSoPodeSerAdiado));

        Recusas(Alteracao(false, null, Fim.AddDays(-1), Inicio)).Should().Equal(
            (null, ManifestacaoDeInteresseErrorCodes.FaseSemChamadas),
            ("inicio", CodigosDeValidacao.Obrigatorio),
            ("fim", ManifestacaoDeInteresseErrorCodes.PrazoIniciadoSoPodeSerAdiado));
    }

    [Fact(DisplayName = "Antes de começar, a alteração muda as duas datas")]
    public void Alteracao_AntesDoInicio_Aceita() =>
        Alteracao(true, Inicio.AddDays(1), Fim.AddDays(-1), AntesDoInicio).Value.Should().Be(Periodo(Inicio.AddDays(1), Fim.AddDays(-1)));

    [Fact(DisplayName = "O adiamento do prazo encerrado é aceito e o reabre")]
    public void Alteracao_PrazoEncerradoAdiado_Reabre() =>
        Alteracao(true, Inicio, Fim.AddDays(5), DepoisDoFim).Value!.PosicaoDe(DepoisDoFim)
            .Should().Be(PosicaoNaJanela.Dentro);

    [Fact(DisplayName = "A consulta recusa junto a fase sem chamadas e o número inválido, e devolve o número conferido")]
    public void Consulta_ConfereFaseENumero()
    {
        Recusas(ConferenciaDoPrazoDaManifestacao.ConferirConsulta(false, 0)).Should().Equal(
            (null, ManifestacaoDeInteresseErrorCodes.FaseSemChamadas),
            ("numero", CadastroDeReservaErrorCodes.NumeroDaChamadaInvalido));

        ConferenciaDoPrazoDaManifestacao.ConferirConsulta(true, 3).Value!.Valor.Should().Be(3);
    }

    private static Result<PrazoDaManifestacaoConferido> Primeiro(ManifestacaoDeInteresse? declaracao, int? chamada) =>
        ConferenciaDoPrazoDaManifestacao.ConferirPrimeiro(true, declaracao, chamada, Inicio, Fim);

    private static Result<PeriodoDaManifestacao> Alteracao(bool faseComChamadas, DateTimeOffset? inicio, DateTimeOffset? fim, DateTimeOffset agora) =>
        ConferenciaDoPrazoDaManifestacao.ConferirAlteracao(faseComChamadas, Prazo(chamada: 2), inicio, fim, agora, Belem);

    private static IEnumerable<(string?, string)> Recusas<T>(Result<T> resultado) =>
        resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code));
}
