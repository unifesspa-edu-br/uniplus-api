namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ListarSessoesDaInscricaoQueryHandlerTests
{
    private const string Conta = "conta-da-pessoa";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly Guid _processoId;
    private readonly Guid _inscricaoId = Guid.CreateVersion7();
    private readonly IConsultasDaInscricaoDoDono _inscricoes = Substitute.For<IConsultasDaInscricaoDoDono>();
    private readonly IUserContext _usuario = Substitute.For<IUserContext>();
    private readonly IAgendaDasBancasReader _reader = Substitute.For<IAgendaDasBancasReader>();
    private readonly CenarioDaAgendaDeTeste _agenda = new("VIDEOCONFERENCIA");

    public ListarSessoesDaInscricaoQueryHandlerTests()
    {
        _usuario.Cpf.Returns(PersonasDeTeste.FernandaDrumond.Valor);
        _usuario.UserId.Returns(Conta);
        _processoId = _agenda.Banca.ProcessoSeletivoId;
        _inscricoes.ObterDonoDaAtivaPorProcessoECpfAsync(_processoId, PersonasDeTeste.FernandaDrumond, Arg.Any<CancellationToken>())
            .Returns(new DonoDaInscricao(_inscricaoId, Conta));
        Participar();
    }

    [Fact(DisplayName = "A videoconferência traz só o horário, a forma e o link da entrevista")]
    public async Task Handle_Videoconferencia_TrazSoOLinkDaEntrevista()
    {
        Participar(PorVideo(CenarioDaAgendaDeTeste.LinkDaEntrevista));

        JsonElement sessao = await UnicaEmJsonAsync();

        sessao.EnumerateObject().Select(campo => campo.Name).Should().Equal("nomeDaEtapa", "inicio", "termino", "forma", "link");
        sessao.GetProperty("link").GetString().Should().Be(CenarioDaAgendaDeTeste.LinkDaEntrevista);
    }

    [Fact]
    public async Task Handle_VideoconferenciaSemLink_OmiteOLink()
    {
        Participar(PorVideo(null));

        (await UnicaEmJsonAsync()).EnumerateObject().Select(campo => campo.Name).Should().Equal("nomeDaEtapa", "inicio", "termino", "forma");
    }

    [Fact]
    public async Task Handle_Presencial_TrazOLocalSemDecifrar()
    {
        Participar(Sessao(FormaDaSessao.Presencial, CenarioDaAgendaDeTeste.Local, null));

        JsonElement sessao = await UnicaEmJsonAsync();

        sessao.EnumerateObject().Select(campo => campo.Name).Should().Equal("nomeDaEtapa", "inicio", "termino", "forma", "local");
        await _agenda.Cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default!, default);
    }

    [Fact(DisplayName = "O que se lê do banco para a pessoa não tem lugar para a sala em que só a banca se reúne")]
    public void SessaoDaPessoaConvocada_Campos_NaoTemADiscussao()
    {
        JsonElement lida = JsonSerializer.SerializeToElement(PorVideo(null), Json);

        lida.EnumerateObject().Select(campo => campo.Name).Should().Equal("iniciaEm", "terminaEm", "forma", "local", "linkDaEntrevista", "bancaId", "versaoConfiguracaoId");
    }

    [Fact]
    public void ToString_RespostaComLink_NaoImprimeOLink() =>
        new SessaoDaInscricaoDto("Entrevista", default, default, null!, CenarioDaAgendaDeTeste.LinkDaEntrevista, null).ToString().Should().NotContain("example.org");

    [Fact(DisplayName = "Cada sessão traz o nome da etapa da sua banca na versão que a chamada segue, lida uma só vez")]
    public async Task Handle_DuasSessoesDaMesmaVersao_TrazemAEtapaComUmaLeitura()
    {
        Participar(PorVideo(null), PorVideo(null));

        IReadOnlyList<SessaoDaInscricaoDto> sessoes = (await ListarAsync()).Value!;

        sessoes.Select(sessao => sessao.NomeDaEtapa).Should().Equal("ENTREVISTA", "ENTREVISTA");
        await _agenda.Processos.Received(1).ObterVersaoDoProcessoAsync(_processoId, _agenda.VersaoDaChamada.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_BancaForaDaVersao_Interrompe()
    {
        Participar(PorVideo(null) with { BancaId = Guid.CreateVersion7() });

        await FluentActions.Awaiting(ListarAsync).Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Handle_SemSessao_DevolveListaVazia()
    {
        (await ListarAsync()).Value.Should().BeEmpty();

        await _agenda.Processos.DidNotReceiveWithAnyArgs().ObterVersaoDoProcessoAsync(default, default, default);
    }

    [Fact]
    public async Task Handle_ContaDeOutraPessoa_RecusaSemLerAsSessoes()
    {
        _usuario.UserId.Returns("outra-conta");

        (await ListarAsync()).Error!.Code.Should().Be("Inscricao.DonoDivergente");

        await _reader.DidNotReceiveWithAnyArgs().ListarDaInscricaoAsync(default, default);
    }

    private SessaoDaPessoaConvocada PorVideo(string? link) =>
        Sessao(FormaDaSessao.Videoconferencia, null, link is null ? null : CenarioDaAgendaDeTeste.Cifrar(link));

    private SessaoDaPessoaConvocada Sessao(FormaDaSessao forma, string? local, LinkDaSalaCifrado? link) => new(
        CenarioDaAgendaDeTeste.Inicio, CenarioDaAgendaDeTeste.Termino, forma, local, link, _agenda.Banca.BancaId, _agenda.VersaoDaChamada.Id);

    private void Participar(params SessaoDaPessoaConvocada[] sessoes) =>
        _reader.ListarDaInscricaoAsync(_inscricaoId, Arg.Any<CancellationToken>()).Returns(sessoes);

    private async Task<JsonElement> UnicaEmJsonAsync() =>
        JsonSerializer.SerializeToElement((await ListarAsync()).Value!.Single(), Json);

    private Task<Result<IReadOnlyList<SessaoDaInscricaoDto>>> ListarAsync() => ListarSessoesDaInscricaoQueryHandler.Handle(
        new(_processoId), new InscricaoDoDono(_inscricoes, _usuario), new(_reader, _agenda.Configuracoes(), _agenda.Cifrador), CancellationToken.None);
}
