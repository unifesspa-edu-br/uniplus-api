namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed class ObterLinksDaSessaoQueryHandlerTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly CenarioDasConsultasDaAgenda _cenario = new(PermissaoSelecao.SessoesDaBancaConsultar, "VIDEOCONFERENCIA");

    [Fact]
    public async Task Handle_SessaoComLinks_RegistraAntesDeDecifrar()
    {
        SessaoAgendada sessao = _cenario.Agenda.NovaSessaoComLinks(CenarioDaAgendaDeTeste.LinkDaEntrevista, CenarioDaAgendaDeTeste.LinkDaDiscussao);
        List<string> ordem = [];
        _cenario.Verificador.WhenForAnyArgs(v => v.RegistrarParaCadaAsync(default!, default!, default!, default, default)).Do(_ => ordem.Add("registro"));
        _cenario.Agenda.Cifrador.WhenForAnyArgs(c => c.DecifrarAsync(default!, default)).Do(_ => ordem.Add("decifrar"));

        LinksDaSessaoDto links = (await _cenario.AbrirLinksAsync(sessao.Id)).Value!;

        links.Should().Be(new LinksDaSessaoDto(CenarioDaAgendaDeTeste.LinkDaEntrevista, CenarioDaAgendaDeTeste.LinkDaDiscussao));
        links.ToString().Should().NotContain("example.org");
        ordem.Should().Equal("registro", "decifrar", "decifrar");
        await _cenario.ConferirRegistroAsync(ResourceTiposSelecao.SessaoDaBanca, false, sessao.Id);
    }

    [Fact]
    public async Task Handle_SemLinkInformado_OmiteOsDois()
    {
        SessaoAgendada sessao = _cenario.Agenda.NovaSessaoComLinks(entrevista: null, discussao: null);

        LinksDaSessaoDto links = (await _cenario.AbrirLinksAsync(sessao.Id)).Value!;

        JsonSerializer.Serialize(links, Json).Should().Be("{}");
    }

    [Fact]
    public async Task Handle_SessaoDeOutraBanca_NaoEncontradaSemRegistrarNemDecifrar()
    {
        Result<LinksDaSessaoDto> links = await _cenario.AbrirLinksAsync(Guid.CreateVersion7());

        links.Error.Should().Be(SessaoDaBancaErrors.NaoEncontrada());
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await _cenario.Agenda.Cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default!, default);
    }

    [Fact]
    public async Task Handle_RegistroDeAcessoFalho_NaoDecifra()
    {
        SessaoAgendada sessao = _cenario.Agenda.NovaSessaoComLinks(CenarioDaAgendaDeTeste.LinkDaEntrevista, CenarioDaAgendaDeTeste.LinkDaDiscussao);
        _cenario.FalharNoRegistro();

        await _cenario.Invoking(alvo => alvo.AbrirLinksAsync(sessao.Id)).Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();

        await _cenario.Agenda.Cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default!, default);
    }
}
