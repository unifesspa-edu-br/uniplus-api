namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.AgendaDasBancas;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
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
    private readonly List<string> _leituras = [];
    private readonly ParametrosDaEntrevistaEmMemoria _parametros;

    public ListarSessoesDaInscricaoQueryHandlerTests()
    {
        _usuario.Cpf.Returns(PersonasDeTeste.FernandaDrumond.Valor);
        _usuario.UserId.Returns(Conta);
        _processoId = _agenda.Banca.ProcessoSeletivoId;
        _inscricoes.ObterDonoDaAtivaPorProcessoECpfAsync(_processoId, PersonasDeTeste.FernandaDrumond, Arg.Any<CancellationToken>())
            .Returns(new DonoDaInscricao(_inscricaoId, Conta));
        _parametros = new(_leituras);
        _agenda.Processos.ObterVersoesAsync(_processoId, Arg.Any<CancellationToken>()).Returns([_agenda.VersaoDaChamada]);
        Participar();
    }

    [Fact(DisplayName = "A videoconferência traz só o horário, a forma e o link da entrevista")]
    public async Task Handle_Videoconferencia_TrazSoOLinkDaEntrevista()
    {
        Participar(PorVideo(CenarioDaAgendaDeTeste.LinkDaEntrevista));

        JsonElement sessao = await UnicaEmJsonAsync();

        sessao.EnumerateObject().Select(campo => campo.Name).Should().Equal("nomeDaEtapa", "inicio", "termino", "forma", "link");
        sessao.GetProperty("link").GetString().Should().Be(CenarioDaAgendaDeTeste.LinkDaEntrevista);
        sessao.GetRawText().Should().NotContain("salaDaEntrevista").And.NotContain("salaDaDiscussao").And.NotContain("linkDaDiscussao");
        sessao.GetRawText().Should().NotContain("convitesDaEntrevista").And.NotContain("convitesDaDiscussao");
        sessao.GetRawText().Should().NotContain("tentarSalasDeNovo");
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

        lida.EnumerateObject().Select(campo => campo.Name).Should().Equal("iniciaEm", "terminaEm", "forma", "local", "linkDaEntrevista", "bancaId", "versaoConfiguracaoId", "agendadaEm");
    }

    [Fact]
    public void ToString_RespostaComLink_NaoImprimeOLink() =>
        new SessaoDaInscricaoDto("Entrevista", default, default, null!, CenarioDaAgendaDeTeste.LinkDaEntrevista, null, null).ToString().Should().NotContain("example.org");

    [Fact(DisplayName = "Cada sessão traz o nome da etapa da sua banca na versão que a chamada segue, lida uma só vez")]
    public async Task Handle_DuasSessoesDaMesmaVersao_TrazemAEtapaComUmaLeitura()
    {
        Participar(PorVideo(null), PorVideo(null));

        IReadOnlyList<SessaoDaInscricaoDto> sessoes = (await ListarAsync()).Value!;

        sessoes.Select(sessao => sessao.NomeDaEtapa).Should().Equal("ENTREVISTA", "ENTREVISTA");
        await _agenda.Processos.Received(1).ObterVersaoDoProcessoAsync(_processoId, _agenda.VersaoDaChamada.Id, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A pessoa vê a tolerância de atraso que valia quando a sessão foi marcada")]
    public async Task Handle_ComTolerancia_TrazAQueValiaAoMarcar()
    {
        DefinirTolerancia(15);
        DefinirTolerancia(25, CenarioDaAgendaDeTeste.Instante.AddMinutes(1));
        Participar(PorVideo(null));

        (await ListarAsync()).Value!.Single().ToleranciaDeAtrasoDaPessoaCandidataEmMinutos.Should().Be(15);
    }

    [Fact(DisplayName = "Sessões marcadas em momentos diferentes têm cada uma a sua tolerância, com uma leitura das versões e uma do histórico")]
    public async Task Handle_SessoesMarcadasEmMomentosDiferentes_LeemCadaBaseUmaVez()
    {
        DefinirTolerancia(15, CenarioDaAgendaDeTeste.Instante.AddHours(-2));
        DefinirTolerancia(25, CenarioDaAgendaDeTeste.Instante.AddHours(-1));
        Participar(MarcadaEm(CenarioDaAgendaDeTeste.Instante.AddHours(-3)), MarcadaEm(CenarioDaAgendaDeTeste.Instante.AddHours(-2)),
            MarcadaEm(CenarioDaAgendaDeTeste.Instante));

        IReadOnlyList<SessaoDaInscricaoDto> sessoes = (await ListarAsync()).Value!;

        sessoes.Select(sessao => sessao.ToleranciaDeAtrasoDaPessoaCandidataEmMinutos).Should().Equal(null, 15, 25);
        _leituras.Should().ContainSingle(leitura => leitura == "lê o histórico dos parâmetros");
        await _agenda.Processos.Received(1).ObterVersoesAsync(_processoId, Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "Sessão marcada antes de qualquer versão do edital vigorar interrompe a consulta")]
    public async Task Handle_SessaoMarcadaSemVersaoVigente_Interrompe()
    {
        Participar(MarcadaEm(_agenda.VersaoDaChamada.VigenteAPartirDe.AddTicks(-1)));

        await FluentActions.Awaiting(ListarAsync).Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact(DisplayName = "Sem tolerância informada até a marcação, o campo não vem")]
    public async Task Handle_SemTolerancia_OmiteOCampo()
    {
        DefinirTolerancia(null);
        Participar(PorVideo(null));

        (await UnicaEmJsonAsync()).EnumerateObject().Select(campo => campo.Name).Should().NotContain("toleranciaDeAtrasoDaPessoaCandidataEmMinutos");
    }

    [Fact(DisplayName = "A sessão de banca cadastrada usa a tolerância definida para a primeira banca do edital na análise")]
    public async Task Handle_BancaCadastrada_UsaADaPrimeiraBancaDoEdital()
    {
        Guid cadastrada = Guid.CreateVersion7();
        _agenda.Processos.ListarBancasNoCadastroDaUnidadeAsync(_processoId, Arg.Any<CancellationToken>())
            .Returns([new BancaNoCadastroDaUnidade(cadastrada, _agenda.Banca.BancaId, "Banca da tarde")]);
        DefinirTolerancia(10);
        Participar(PorVideo(null) with { BancaId = cadastrada });

        (await ListarAsync()).Value!.Single().ToleranciaDeAtrasoDaPessoaCandidataEmMinutos.Should().Be(10);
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
        CenarioDaAgendaDeTeste.Inicio, CenarioDaAgendaDeTeste.Termino, forma, local, link, _agenda.Banca.BancaId, _agenda.VersaoDaChamada.Id)
    {
        AgendadaEm = CenarioDaAgendaDeTeste.Instante,
    };

    private SessaoDaPessoaConvocada MarcadaEm(DateTimeOffset instante) => PorVideo(null) with { AgendadaEm = instante };

    // A unidade define os parâmetros da análise, que a primeira banca do edital identifica; sem instante, no da marcação das sessões.
    private void DefinirTolerancia(int? minutos, DateTimeOffset? instante = null) => _parametros.Definicoes.Add(
        DefinicaoDosParametrosDaEntrevista.Registrar(_processoId, _agenda.Banca.BancaId, _parametros.Definicoes.LastOrDefault(),
            ParametrosDaEntrevista.Conferir(30, minutos, null, null, null).Value!, CenarioDaAgendaDeTeste.Presidencia,
            instante ?? CenarioDaAgendaDeTeste.Instante));

    private void Participar(params SessaoDaPessoaConvocada[] sessoes) =>
        _reader.ListarDaInscricaoAsync(_inscricaoId, Arg.Any<CancellationToken>()).Returns(sessoes);

    private async Task<JsonElement> UnicaEmJsonAsync() =>
        JsonSerializer.SerializeToElement((await ListarAsync()).Value!.Single(), Json);

    private Task<Result<IReadOnlyList<SessaoDaInscricaoDto>>> ListarAsync() => ListarSessoesDaInscricaoQueryHandler.Handle(
        new(_processoId), new InscricaoDoDono(_inscricoes, _usuario), new(_reader, _agenda.Configuracoes(), _agenda.Cifrador, new(_agenda.Processos, _agenda.Codecs, _parametros)), CancellationToken.None);
}
