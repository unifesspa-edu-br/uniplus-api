namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas.CenarioDaAgendaDeTeste;

public sealed class PedidosDeConvitesTests
{
    [Fact]
    public async Task Incluir_SalasExistentes_PedeConvites()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        sessao.AtualizarSalas(true);
        cenario.Agenda.ListarConvocacoesQueJaParticiparamAsync(sessao.Id, Arg.Any<CancellationToken>()).Returns([]);
        (await cenario.IncluirAsync(sessao, cenario.NovaPessoa())).IsSuccess.Should().BeTrue();
        cenario.Mensagens.OfType<AtualizarSalasDaSessao>().Should().ContainSingle(p => p.SessaoId == sessao.Id);
        sessao.Salas!.Revisao.Should().Be(2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Agendar_TrocaDeSessao_PedeAtualizacaoDaOrigem(bool permanecePessoa)
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        (SessaoAgendada origem, ParticipantePedido pessoa) = cenario.NovaSessao(Videoconferencia);
        origem.AtualizarSalas(true);
        if (permanecePessoa) cenario.Agenda.ListarParticipacoesVigentesAsync(origem.Id, Arg.Any<CancellationToken>())
            .Returns([pessoa.ParticipacaoAnteriorId!.Value, Guid.NewGuid()]);
        (await cenario.AgendarAsync(Videoconferencia, pessoa)).IsSuccess.Should().BeTrue();
        cenario.Mensagens.OfType<AtualizarSalasDaSessao>().Should().ContainSingle(p => p.SessaoId == origem.Id);
        origem.Salas!.Revisao.Should().Be(2);
    }

    [Fact]
    public void PedirConvites_SemSalasOuComLinks_NaoPublica()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(Videoconferencia).Sessao;
        List<object> mensagens = [];
        PedidosDeAtualizacaoDasSalas.PedirConvites(sessao, mensagens);
        sessao.AtualizarSalas(true);
        sessao.Salas!.InformarLinks(true, true);
        PedidosDeAtualizacaoDasSalas.PedirConvites(sessao, mensagens);
        mensagens.Should().BeEmpty();
    }
}
