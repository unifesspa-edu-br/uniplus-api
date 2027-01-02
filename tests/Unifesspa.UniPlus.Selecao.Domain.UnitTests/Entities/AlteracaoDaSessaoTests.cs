namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.SessaoAgendadaBuilder;

public sealed class AlteracaoDaSessaoTests
{
    [Fact]
    public void Alterar_LocalDaPresencial_AumentaOAvisoEGuardaOAnterior()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Presencial().Build();
        AlteracaoDaSessao alteracao = Alterar(sessao, new SessaoAgendadaBuilder().ComLocal("Sala 9").Pedida());
        (sessao.NumeroDoAviso, sessao.Local, alteracao.LocalAnterior).Should().Be((2, "Sala 9", Local));
    }

    [Fact]
    public void Alterar_Horario_GuardaComoASessaoEstavaEQuemAlterou()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        AlteracaoDaSessao alteracao = Alterar(sessao, UmaHoraDepois());
        (sessao.IniciaEm, sessao.TerminaEm).Should().Be((Inicio.AddHours(1), Termino.AddHours(1)));
        (alteracao.SessaoId, alteracao.Numero, alteracao.InicioAnterior, alteracao.TerminoAnterior).Should().Be((sessao.Id, 1, Inicio, Termino));
        (alteracao.AlteradaPorEmissor, alteracao.AlteradaPorContaId, alteracao.AlteradaEm).Should().Be((Autor.Emissor, Autor.ContaId, Agora));
        (sessao.VersaoDaSessao, sessao.NumeroDoAviso, sessao.NumeroDaUltimaAlteracao).Should().Be((2, 2, 1));
    }

    [Fact]
    public void Alterar_PeloSistema_RegistraSemAutor()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Build();
        AlteracaoDaSessao alteracao = sessao.Alterar(Conferir(sessao, UmaHoraDepois()), null, autor: null, []);
        (alteracao.AlteradaPorEmissor, alteracao.AlteradaPorContaId).Should().Be((null, null));
    }

    [Fact]
    public void Alterar_DuasVezes_NumeraEmSequencia()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Presencial().Build();
        Alterar(sessao, new SessaoAgendadaBuilder().ComLocal("Sala 8").Pedida());
        Alterar(sessao, new SessaoAgendadaBuilder().ComLocal("Sala 9").Pedida()).Numero.Should().Be(2);
        (sessao.VersaoDaSessao, sessao.NumeroDoAviso, sessao.NumeroDaUltimaAlteracao).Should().Be((3, 3, 2));
    }

    [Fact]
    public void Alterar_ConferidaAntesDeOutraMudanca_LancaPorErroDeProgramacao()
    {
        SessaoAgendada sessao = new SessaoAgendadaBuilder().Presencial().Build();
        SessaoPedida pedida = new SessaoAgendadaBuilder().ComLocal("Sala 8").Pedida();
        AlteracaoConferida antiga = Conferir(sessao, pedida);
        Alterar(sessao, pedida);
        FluentActions.Invoking(() => sessao.Alterar(antiga, null, Autor, [])).Should().Throw<InvalidOperationException>();
    }

    private static SessaoPedida UmaHoraDepois() => new SessaoAgendadaBuilder().Das(Inicio.AddHours(1), Termino.AddHours(1)).Pedida();

    private static AlteracaoConferida Conferir(SessaoAgendada sessao, SessaoPedida pedida) =>
        sessao.ConferirAlteracao(pedida, RegrasCompletas, SemRegistro, [], Agora).Value!;

    private static AlteracaoDaSessao Alterar(SessaoAgendada sessao, SessaoPedida pedida) => sessao.Alterar(Conferir(sessao, pedida), null, Autor, []);
}
