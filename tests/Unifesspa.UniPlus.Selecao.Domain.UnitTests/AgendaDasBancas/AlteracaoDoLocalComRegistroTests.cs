namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.AgendaDasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class AlteracaoDoLocalComRegistroTests
{
    [Fact]
    public void Alterar_LocalComFalta_MantemORegistro()
    {
        PresencasDeTeste presencas = new();
        presencas.Registrar(presencas.Falta());
        SessaoPedida pedida = new SessaoAgendadaBuilder().Presencial("Outra sala").Pedida();
        Result<AlteracaoConferida> conferida = presencas.Sessao.ConferirAlteracao(pedida, RegrasCompletas, new(SituacaoParaRemarcar.Impedida, false), [], Termino.AddMinutes(1));

        conferida.IsSuccess.Should().BeTrue();
        presencas.Sessao.Alterar(conferida.Value!, null, Autor, []);
        presencas.Vigentes().Should().ContainSingle().Which.Situacao.Should().Be(SituacaoDaPresenca.Falta);
        presencas.Sessao.NumeroDaRemarcacao.Should().Be(0);
    }

    [Fact]
    public void Alterar_LocalComPresenca_NaoExigeMotivoEMantemORegistro()
    {
        PresencasDeTeste presencas = new();
        presencas.Registrar(presencas.Presente());
        SessaoPedida pedida = new SessaoAgendadaBuilder().Presencial("Outra sala").Pedida();
        Result<AlteracaoConferida> conferida = presencas.Sessao.ConferirAlteracao(pedida, RegrasCompletas, new(SituacaoParaRemarcar.ExigeMotivo, false), [], Termino.AddMinutes(1));

        conferida.IsSuccess.Should().BeTrue();
        presencas.Sessao.Alterar(conferida.Value!, null, Autor, []);
        presencas.Vigentes().Should().ContainSingle().Which.Situacao.Should().Be(SituacaoDaPresenca.Presente);
        presencas.Sessao.NumeroDaRemarcacao.Should().Be(0);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Alterar_LocalComVotoOuParecer_NaoExigeMotivo(bool voto, bool parecer)
    {
        PresencasDeTeste presencas = new();
        presencas.Registrar(presencas.Presente());
        SituacaoParaRemarcar situacao = new RegistroDaBancaNaParticipacao(presencas.Participantes[0].Id, SituacaoDaPresenca.Presente, voto, parecer).ParaRemarcar;
        SessaoPedida pedida = new SessaoAgendadaBuilder().Presencial("Outra sala").Pedida();
        Result<AlteracaoConferida> conferida = presencas.Sessao.ConferirAlteracao(pedida, RegrasCompletas, new(situacao, false), [], Termino.AddMinutes(1));
        presencas.Sessao.Alterar(conferida.Value!, null, Autor, []);
        presencas.Vigentes().Should().ContainSingle();
    }

    [Fact]
    public void Alterar_LocalEHorarioComFalta_RecusaARemarcacao()
    {
        PresencasDeTeste presencas = new();
        presencas.Registrar(presencas.Falta());
        SessaoPedida pedida = new SessaoAgendadaBuilder().Presencial("Outra sala").Das(Inicio.AddDays(1), Termino.AddDays(1)).Pedida();
        Result<AlteracaoConferida> resultado = presencas.Sessao.ConferirAlteracao(pedida, RegrasCompletas, new(SituacaoParaRemarcar.Impedida, false), [], Termino.AddMinutes(1));
        resultado.IsSuccess.Should().BeFalse();
        presencas.Vigentes().Should().ContainSingle();
    }
}
