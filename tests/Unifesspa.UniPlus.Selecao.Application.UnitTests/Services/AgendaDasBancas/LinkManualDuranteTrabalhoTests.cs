namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AgendaDasBancas;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class LinkManualDuranteTrabalhoTests
{
    [Fact]
    public async Task RegistrarAsync_LinkInformadoDepoisDaPosse_PreservaLinkManual()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(CenarioDaAgendaDeTeste.Videoconferencia).Sessao;
        sessao.AtualizarSalas(true);
        SalasDaSessao salas = sessao.Salas!;
        salas.Entrevista.ReservarEvento("evento");
        Guid id = Guid.NewGuid();
        salas.TomarPosse(id, CenarioDaAgendaDeTeste.Instante);
        PosseDasSalas posse = new(id, salas.PosseAte!.Value, salas.Revisao, Trabalho(), null);
        await cenario.InformarLinksAsync(sessao, CenarioDaAgendaDeTeste.LinkDaEntrevista, null);
        LinkDaSalaCifrado manual = sessao.LinkDaEntrevista!;
        await RegistrarAsync(cenario, sessao, posse);
        Assert.Same(manual, sessao.LinkDaEntrevista);
        Assert.True(salas.Entrevista.TemEventoALimpar);
    }

    private static async Task RegistrarAsync(CenarioDaAgendaDeTeste cenario, SessaoAgendada sessao, PosseDasSalas posse)
    {
        IGravacaoEmTransacaoCurta gravacao = Substitute.For<IGravacaoEmTransacaoCurta>();
        gravacao.ExecutarAsync(Arg.Any<Func<CancellationToken, Task>>(), Arg.Any<CancellationToken>())
            .Returns(c => c.Arg<Func<CancellationToken, Task>>()(c.Arg<CancellationToken>()));
        cenario.Agenda.ObterNaBancaAsync(sessao.Id, sessao.BancaId, Arg.Any<CancellationToken>()).Returns(sessao);
        ResultadoDaSala resultado = new(DesfechoDoTrabalho.Concluido, true, "sala", "https://salas.example.org/automatica", true, true);
        await new RegistroDoTrabalhoNasSalas(gravacao, cenario.Agenda, cenario.Relogio).RegistrarAsync(
            new AtualizarSalasDaSessao(sessao.ProcessoSeletivoId, sessao.BancaId, sessao.Id), posse,
            new(resultado, null, LinkDaSalaCifrado.Reidratar([1]), null), CancellationToken.None);
    }

    private static TrabalhoDaSala Trabalho() => new(SituacaoDaSala.PorCriar, "evento", "marca", null,
        new(CenarioDaAgendaDeTeste.Instante, CenarioDaAgendaDeTeste.Instante.AddHours(1)), true, CenarioDaAgendaDeTeste.Instante.AddMinutes(1));
}
