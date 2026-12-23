namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;

using System.Globalization;
using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class InicioDaAnaliseDaConvocacaoTests
{
    private const string Habilitacao = "HABILITACAO";
    private const string Facultativa = "DECLARACAO_FACULTATIVA";

    // Horário de Belém, três horas atrás do horário universal: a chamada termina em 10/02/2026 às 18:00.
    private static readonly DateTimeOffset Inicio = Belem("2026-02-01T08:00:00");
    private static readonly DateTimeOffset FimDaChamada = Belem("2026-02-10T18:00:00");

    private readonly IChamadasPublicadasReader _chamadas = Substitute.For<IChamadasPublicadasReader>();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly List<VersaoConfiguracao> _versoes = [];
    private readonly List<ChamadaPublicadaView> _publicadas = [];

    [Theory]
    [InlineData("2026-02-10T18:01:00", true)]
    [InlineData("2026-02-10T23:59:00", true)]
    [InlineData("2026-02-11T00:00:00", false)]
    public async Task Ler_AteOUltimoDiaDoEnvioInclusive_RecusaNoFusoDeBelem(string instante, bool recusa)
    {
        Guid chamada = Chamar(Publicar(Versao()));

        InicioDaAnalise inicio = await LerAsync(chamada, Belem(instante));

        inicio.PrimeiroDia.Should().Be(new DateOnly(2026, 2, 11));
        (inicio.Recusa()?.Code).Should().Be(recusa ? AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento : null);
    }

    [Fact]
    public async Task RecusaPara_DuranteOEnvio_SoABancaQueConfereEPedeReenvioFicaDeFora()
    {
        InicioDaAnalise inicio = await LerAsync(Chamar(Publicar(Versao())), Inicio);

        (inicio.RecusaPara(BancaQueAvaliaCadastrosDeTeste.Criar())?.Code).Should().Be(AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento);
        inicio.RecusaPara(BancaQueAvaliaCadastrosDeTeste.QueConfereEPedeReenvio()).Should().BeNull();
    }

    [Theory]
    [InlineData("2026-02-13T18:00:00", "2026-02-14")]
    [InlineData("2026-02-08T18:00:00", "2026-02-11")]
    public async Task Ler_FormularioObrigatorioComFimProprio_ValeOFimMaiorEntreEleEODaChamada(string fimDoFormulario, string primeiroDia)
    {
        Guid chamada = Chamar(Publicar(Versao(daHabilitacao: Belem(fimDoFormulario))));

        InicioDaAnalise inicio = await LerAsync(chamada, Inicio);

        inicio.PrimeiroDia.Should().Be(Dia(primeiroDia));
    }

    // O formulário termina em 13/02: a retificação publicada antes disso o adia, a publicada depois não o reabre.
    [Theory]
    [InlineData("2026-02-12T10:00:00", "2026-02-18")]
    [InlineData("2026-02-14T10:00:00", "2026-02-14")]
    public async Task Ler_RetificacaoDoFimDoFormulario_SoAdiaSePublicadaAntesDeVencer(string publicadaEm, string primeiroDia)
    {
        VersaoConfiguracao daChamada = Publicar(Versao(daHabilitacao: Belem("2026-02-13T18:00:00")));
        Publicar(Versao(daHabilitacao: Belem("2026-02-17T18:00:00")), Belem(publicadaEm));
        Guid chamada = Chamar(daChamada);

        InicioDaAnalise inicio = await LerAsync(chamada, Inicio);

        inicio.PrimeiroDia.Should().Be(Dia(primeiroDia));
    }

    [Fact]
    public async Task Ler_FormularioFacultativoQueTerminaDepois_NaoConta()
    {
        Guid chamada = Chamar(Publicar(Versao(daFacultativa: Belem("2026-02-20T18:00:00"))));

        InicioDaAnalise inicio = await LerAsync(chamada, Inicio);

        inicio.PrimeiroDia.Should().Be(new DateOnly(2026, 2, 11));
    }

    [Fact]
    public async Task Ler_FormularioDeOutraFase_NaoConta()
    {
        EnvelopeReidratado envelope = ComOutraFase(Versao(daHabilitacao: Belem("2026-02-20T18:00:00")));
        Guid chamada = Chamar(Publicar(envelope), BancasDaChamadaDeTeste.ChaveDaFase.Valor);

        InicioDaAnalise inicio = await LerAsync(chamada, Inicio);

        inicio.PrimeiroDia.Should().Be(new DateOnly(2026, 2, 11));
    }

    [Fact]
    public async Task Ler_DuasChamadasComFinsDiferentes_CadaUmaTemOSeuInicio()
    {
        VersaoConfiguracao versao = Publicar(Versao());
        Guid primeira = Chamar(versao);
        Guid segunda = Chamar(versao, fim: FimDaChamada.AddDays(30));

        Result<IReadOnlyDictionary<Guid, InicioDaAnalise>> inicios = await Leitura()
            .LerDasChamadasAsync(_processoId, [primeira, segunda, primeira], Inicio, CancellationToken.None);

        inicios.Value!.Should().HaveCount(2);
        inicios.Value![primeira].PrimeiroDia.Should().Be(new DateOnly(2026, 2, 11));
        inicios.Value![segunda].PrimeiroDia.Should().Be(new DateOnly(2026, 3, 13));
    }

    [Fact]
    public async Task Ler_NenhumaChamada_NaoConsultaNada()
    {
        Result<IReadOnlyDictionary<Guid, InicioDaAnalise>> inicios = await Leitura()
            .LerDasChamadasAsync(_processoId, [], Inicio, CancellationToken.None);

        inicios.Value.Should().BeEmpty();
        (await Leitura().LerPrimeirosDiasAsync(_processoId, [], CancellationToken.None)).Value.Should().BeEmpty();
        await _chamadas.DidNotReceiveWithAnyArgs().DoProcessoAsync(default, default);
    }

    [Fact]
    public async Task Ler_ChamadaQueALeituraNaoTraz_InterrompeComoErro()
    {
        Guid chamada = Chamar(Publicar(Versao()));
        _publicadas.Clear();

        Func<Task> ler = () => LerAsync(chamada, Inicio);

        await ler.Should().ThrowAsync<InvalidOperationException>().WithMessage($"*{chamada}*");
    }

    [Fact]
    public async Task Ler_FusoInstitucionalIndisponivel_FalhaSemLiberarAAnalise()
    {
        Guid chamada = Chamar(Publicar(Versao()));
        DomainError indisponivel = new("Fuso.Indisponivel", "Fuso indisponível.");
        IResolvedorFusoInstitucional fuso = Substitute.For<IResolvedorFusoInstitucional>();
        fuso.Resolver().Returns(Result<TimeZoneInfo>.Failure(indisponivel));

        Result<InicioDaAnalise> resultado = await Leitura(fuso)
            .LerDaChamadaAsync(_processoId, chamada, Inicio, CancellationToken.None);

        resultado.Error.Should().Be(indisponivel);
    }

    [Fact]
    public async Task Ler_FaseDaChamadaAusenteNaVersao_InterrompeComoErro()
    {
        Guid chamada = Chamar(Publicar(Versao()), "outra_fase");

        Func<Task> ler = () => LerAsync(chamada, Inicio);

        await ler.Should().ThrowAsync<InvalidOperationException>().WithMessage("*outra_fase*");
    }

    [Fact]
    public async Task LerPrimeirosDias_DuasChamadas_CadaUmaTemODiaSeguinteAoFimDoSeuEnvio()
    {
        VersaoConfiguracao versao = Publicar(Versao(daHabilitacao: Belem("2026-02-13T18:00:00")));
        Guid primeira = Chamar(versao);
        Guid segunda = Chamar(versao, fim: FimDaChamada.AddDays(30));

        Result<IReadOnlyDictionary<Guid, PrimeiroDiaPermitido>> dias = await Leitura()
            .LerPrimeirosDiasAsync(_processoId, [primeira, segunda], CancellationToken.None);

        (dias.Value![primeira].Dia, dias.Value![segunda].Dia).Should().Be((Dia("2026-02-14"), Dia("2026-03-13")));
    }

    [Fact]
    public async Task LerPrimeirosDias_FusoInstitucionalIndisponivel_Falha()
    {
        Guid chamada = Chamar(Publicar(Versao()));

        Result<IReadOnlyDictionary<Guid, PrimeiroDiaPermitido>> dias = await Leitura(new ResolvedorFusoIndisponivelDeTeste())
            .LerPrimeirosDiasAsync(_processoId, [chamada], CancellationToken.None);

        dias.IsFailure.Should().BeTrue();
    }

    private async Task<InicioDaAnalise> LerAsync(Guid chamada, DateTimeOffset instante) =>
        (await Leitura().LerDaChamadaAsync(_processoId, chamada, instante, CancellationToken.None)).Value!;

    private InicioDaAnaliseDaConvocacao Leitura(IResolvedorFusoInstitucional? fuso = null) =>
        new(_chamadas, _processos, _codecs, fuso ?? DivulgacaoDeTeste.Fuso());

    private static DateTimeOffset Belem(string local) =>
        DateTimeOffset.Parse($"{local}-03:00", CultureInfo.InvariantCulture);

    private static DateOnly Dia(string dia) => DateOnly.Parse(dia, CultureInfo.InvariantCulture);

    private static EnvelopeReidratado Versao(DateTimeOffset? daHabilitacao = null, DateTimeOffset? daFacultativa = null)
    {
        EnvelopeReidratado envelope = FormularioDaInscricaoDeTeste.EnvelopeCom(
            new(Habilitacao, Obrigatorio: true, [], []), new(Facultativa, Obrigatorio: false, [], []));
        DeclararFim(envelope, Habilitacao, daHabilitacao);
        DeclararFim(envelope, Facultativa, daFacultativa);
        return envelope;
    }

    // A fase acrescentada não tem formulário: os da versão continuam na fase em que foram declarados.
    private static EnvelopeReidratado ComOutraFase(EnvelopeReidratado envelope)
    {
        ConfiguracaoPublicada atual = envelope.Configuracao;
        CronogramaDeclarado cronograma = new(ConfiguracaoPublicadaDeTeste.Localidade, null,
            [.. atual.Cronograma.CronogramaFases, BancasDaChamadaDeTeste.Fase()]);
        return new(new ConfiguracaoPublicada(cronograma, atual.Avaliacao, atual.Vagas, atual.Exigencias, atual.Coleta, atual.DivulgacaoETaxa, null),
            envelope.Dados, new string('a', 64), "America/Belem", retificacao: null, conformidade: null, envelope.DadosDeCatalogo);
    }

    private static void DeclararFim(EnvelopeReidratado envelope, string codigo, DateTimeOffset? fim) =>
        envelope.Configuracao.Coleta.Formularios.Single(formulario => formulario.Codigo.Valor == codigo)
            .DeclararPrazoDeEnvio(new JanelaDeTempo(null, fim));

    private VersaoConfiguracao Publicar(EnvelopeReidratado envelope, DateTimeOffset? publicadaEm = null)
    {
        DocumentoCongelado documento = new(Encoding.UTF8.GetBytes("{}"), "0.0.22", "canonical-json/sha256@v1", new string('a', 64));
        VersaoConfiguracao versao = _versoes.Count == 0
            ? VersaoConfiguracao.Abrir(_processoId, documento, Guid.CreateVersion7(), "conta-de-teste", Inicio.AddDays(-30))
            : VersaoConfiguracao.Suceder(_versoes[^1], documento, Guid.CreateVersion7(), "conta-de-teste", publicadaEm!.Value);
        _versoes.Add(versao);
        _codecs.LeAVersao(Arg.Any<string>()).Returns(true);
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(envelope));
        _processos.ObterVersoesAsync(_processoId, Arg.Any<CancellationToken>()).Returns([.. _versoes]);
        return versao;
    }

    /// <summary>Uma chamada da fase do primeiro formulário, ou da fase informada.</summary>
    private Guid Chamar(VersaoConfiguracao versao, string? faseChave = null, DateTimeOffset? fim = null)
    {
        ConfiguracaoPublicada configuracao = _codecs.Reidratar(versao).Value!.Configuracao;
        string fase = faseChave
            ?? configuracao.Cronograma.CronogramaFases.Single(f => f.Id == configuracao.Coleta.Formularios[0].FaseId).Chave.Valor;
        Guid chamada = Guid.CreateVersion7();
        _publicadas.Add(new(chamada, _publicadas.Count + 1, fase, versao.Id, Inicio, Inicio, fim ?? FimDaChamada, Excluida: false));
        _chamadas.DoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns(_ => [.. _publicadas]);
        return chamada;
    }
}
