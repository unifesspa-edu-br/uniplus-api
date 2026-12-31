namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class LimpezaDeSalaAoInformarLinkTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InformarLinks_ComOuSemEvento_PublicaLimpezaQuandoNecessario(bool temEvento)
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(CenarioDaAgendaDeTeste.Videoconferencia).Sessao;
        sessao.AtualizarSalas(true);
        if (temEvento) sessao.Salas!.Entrevista.ReservarEvento("evento");
        Result<SessaoDaBancaGravadaDto> resultado = await cenario.InformarLinksAsync(sessao, CenarioDaAgendaDeTeste.LinkDaEntrevista, null);
        resultado.IsSuccess.Should().BeTrue();
        cenario.Mensagens.OfType<AtualizarSalasDaSessao>().Count().Should().Be(temEvento ? 1 : 0);
    }

    [Fact]
    public async Task InformarLinks_UmaSalaRecusada_NaoGravaNenhumLink()
    {
        CenarioDaAgendaDeTeste cenario = new("VIDEOCONFERENCIA");
        SessaoAgendada sessao = cenario.NovaSessao(CenarioDaAgendaDeTeste.Videoconferencia).Sessao;
        sessao.AtualizarSalas(true);
        sessao.Salas!.Discussao.FalhaDefinitiva(CenarioDaAgendaDeTeste.Instante);
        cenario.IntegracaoDasSalas.Ligada.Returns(true);
        Result<SessaoDaBancaGravadaDto> resultado = await cenario.InformarLinksAsync(sessao, CenarioDaAgendaDeTeste.LinkDaEntrevista, CenarioDaAgendaDeTeste.LinkDaDiscussao);
        resultado.IsFailure.Should().BeTrue();
        sessao.LinkDaEntrevista.Should().BeNull();
        sessao.LinkDaDiscussao.Should().BeNull();
        cenario.Mensagens.Should().BeEmpty();
    }
}
