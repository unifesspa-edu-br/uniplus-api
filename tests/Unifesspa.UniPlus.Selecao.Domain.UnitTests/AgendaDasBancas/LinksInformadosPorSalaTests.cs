namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

public sealed class LinksInformadosPorSalaTests
{
    private static readonly DateTimeOffset Agora = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(SituacaoDaSala.PorCriar, false)]
    [InlineData(SituacaoDaSala.AguardandoConferencia, false)]
    [InlineData(SituacaoDaSala.Configurando, false)]
    [InlineData(SituacaoDaSala.Pronta, false)]
    [InlineData(SituacaoDaSala.NaoCriada, true)]
    [InlineData(SituacaoDaSala.PorCancelar, false)]
    [InlineData(SituacaoDaSala.Cancelada, false)]
    [InlineData(SituacaoDaSala.LinkInformado, true)]
    public void RecusasParaInformarLinks_CadaSituacao_ConsideraIntegracao(SituacaoDaSala situacao, bool aceitaLigada)
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        sessao.AtualizarSalas(true);
        Preparar(sessao.Salas!.Entrevista, situacao);
        Preparar(sessao.Salas.Discussao, situacao);
        RecusasDosLinks ligada = sessao.RecusasParaInformarLinks(true);
        (ligada.Entrevista is null, ligada.Discussao is null).Should().Be((aceitaLigada, aceitaLigada));
        sessao.RecusasParaInformarLinks(false).Should().Be(new RecusasDosLinks(null, null));
    }

    [Fact]
    public void ConferirLinks_SituacaoEFormatoInvalidos_SomaAsRecusas()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        sessao.AtualizarSalas(true);
        Result<LinksConferidos> resultado = sessao.ConferirLinks(new("inválido", null), new(null, null), Agora, true);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("linkDaEntrevista", SessaoDaBancaErrorCodes.SalaAindaEmCriacao),
            ("linkDaEntrevista", SessaoDaBancaErrorCodes.AcessoInvalido));
        sessao.LinkDaEntrevista.Should().BeNull();
    }

    [Fact]
    public void ConferirLinks_SalaRecusadaEIgual_SomaAsRecusas()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        sessao.AtualizarSalas(true);
        sessao.Salas!.Discussao.FalhaDefinitiva(Agora);
        Result<LinksConferidos> resultado = sessao.ConferirLinks(new("https://salas.example.org/a", "https://salas.example.org/a"), new(null, null), Agora, true);
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("linkDaEntrevista", SessaoDaBancaErrorCodes.SalaAindaEmCriacao),
            (null, SessaoDaBancaErrorCodes.LinksDaMesmaSala));
        sessao.LinkDaDiscussao.Should().BeNull();
    }

    private static void Preparar(SalaDaSessao sala, SituacaoDaSala situacao)
    {
        if (situacao == SituacaoDaSala.PorCriar) return;
        if (situacao == SituacaoDaSala.LinkInformado) { sala.InformarLink(); return; }
        if (situacao == SituacaoDaSala.NaoCriada) { sala.FalhaDefinitiva(Agora); return; }
        sala.ReservarEvento("evento");
        if (situacao is SituacaoDaSala.PorCancelar or SituacaoDaSala.Cancelada)
        {
            PrepararCancelamento(sala, situacao);
            return;
        }
        sala.EventoCriado();
        if (situacao == SituacaoDaSala.AguardandoConferencia) return;
        sala.ConferenciaDisponivel("sala");
        if (situacao == SituacaoDaSala.Pronta) sala.RegistrarConfiguracao(true, true);
    }

    private static void PrepararCancelamento(SalaDaSessao sala, SituacaoDaSala situacao)
    {
        sala.Cancelar();
        if (situacao == SituacaoDaSala.Cancelada) sala.CancelamentoConfirmado();
    }
}
