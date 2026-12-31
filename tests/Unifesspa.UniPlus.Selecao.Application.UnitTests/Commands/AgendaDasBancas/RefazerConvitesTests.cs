namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;

public sealed class RefazerConvitesTests
{
    [Fact]
    public async Task Handle_ComSessoesFuturas_PedeConvitesParaCadaSessao()
    {
        CenarioDaAgendaDeTeste c = new("VIDEOCONFERENCIA");
        SessaoAgendada primeira = c.NovaSessao(Videoconferencia).Sessao;
        SessaoAgendada segunda = c.NovaSessao(Videoconferencia).Sessao;
        primeira.AtualizarSalas(true);
        segunda.AtualizarSalas(true);
        c.Agenda.ListarSessoesFuturasComSalasAsync(default, default!, default, default).ReturnsForAnyArgs([primeira, segunda]);
        IEnumerable<object> mensagens = await RefazerConvitesDasBancasHandler.Handle(new(c.Banca.ProcessoSeletivoId, [c.Banca.BancaId]), c.Agenda, c.Unidade, c.Relogio, default);
        mensagens.OfType<AtualizarSalasDaSessao>().Select(m => m.SessaoId).Should().BeEquivalentTo(new[] { primeira.Id, segunda.Id });
        await c.Unidade.Received(1).SalvarAlteracoesAsync(default);
    }

    [Fact]
    public async Task Handle_SemSessoes_NaoPublica()
    {
        CenarioDaAgendaDeTeste c = new("VIDEOCONFERENCIA");
        c.Agenda.ListarSessoesFuturasComSalasAsync(default, default!, default, default).ReturnsForAnyArgs([]);
        IEnumerable<object> mensagens = await RefazerConvitesDasBancasHandler.Handle(new(c.Banca.ProcessoSeletivoId, [c.Banca.BancaId]), c.Agenda, c.Unidade, c.Relogio, default);
        mensagens.Should().BeEmpty();
    }
}
