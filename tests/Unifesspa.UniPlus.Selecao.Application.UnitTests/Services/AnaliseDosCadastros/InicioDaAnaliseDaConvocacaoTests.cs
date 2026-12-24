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
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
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

    private readonly IConvocacaoReader _convocacoes = Substitute.For<IConvocacaoReader>();
    private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly List<VersaoConfiguracao> _versoes = [];

    [Theory]
    [InlineData("2026-02-10T18:01:00", true)]
    [InlineData("2026-02-10T23:59:00", true)]
    [InlineData("2026-02-11T00:00:00", false)]
    public async Task Ler_AteOUltimoDiaDoEnvioInclusive_RecusaNoFusoDeBelem(string instante, bool recusa)
    {
        EncaminhamentoDaConvocacao encaminhamento = Convocar(Publicar(Versao()));

        InicioDaAnalise inicio = await LerAsync(encaminhamento, Belem(instante));

        inicio.PrimeiroDia.Should().Be(new DateOnly(2026, 2, 11));
        (inicio.Recusa()?.Code).Should().Be(recusa ? AvaliacaoDaConvocacaoErrorCodes.EnvioEmAndamento : null);
    }

    [Theory]
    [InlineData("2026-02-13T18:00:00", "2026-02-14")]
    [InlineData("2026-02-08T18:00:00", "2026-02-11")]
    public async Task Ler_FormularioObrigatorioComFimProprio_ValeOFimMaiorEntreEleEODaChamada(string fimDoFormulario, string primeiroDia)
    {
        EncaminhamentoDaConvocacao encaminhamento = Convocar(Publicar(Versao(daHabilitacao: Belem(fimDoFormulario))));

        InicioDaAnalise inicio = await LerAsync(encaminhamento, Inicio);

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
        EncaminhamentoDaConvocacao encaminhamento = Convocar(daChamada);

        InicioDaAnalise inicio = await LerAsync(encaminhamento, Inicio);

        inicio.PrimeiroDia.Should().Be(Dia(primeiroDia));
    }

    [Fact]
    public async Task Ler_FormularioFacultativoQueTerminaDepois_NaoConta()
    {
        EncaminhamentoDaConvocacao encaminhamento = Convocar(Publicar(Versao(daFacultativa: Belem("2026-02-20T18:00:00"))));

        InicioDaAnalise inicio = await LerAsync(encaminhamento, Inicio);

        inicio.PrimeiroDia.Should().Be(new DateOnly(2026, 2, 11));
    }

    [Fact]
    public async Task Ler_FormularioDeOutraFase_NaoConta()
    {
        EnvelopeReidratado envelope = ComOutraFase(Versao(daHabilitacao: Belem("2026-02-20T18:00:00")));
        EncaminhamentoDaConvocacao encaminhamento = Convocar(Publicar(envelope), BancasDaChamadaDeTeste.ChaveDaFase.Valor);

        InicioDaAnalise inicio = await LerAsync(encaminhamento, Inicio);

        inicio.PrimeiroDia.Should().Be(new DateOnly(2026, 2, 11));
    }

    [Fact]
    public async Task Ler_OutraConvocacaoDaInscricaoAindaAberta_NaoInterfere()
    {
        EncaminhamentoDaConvocacao encaminhamento = Convocar(Publicar(Versao()));
        ConvocacaoView daConvocacao = (await _convocacoes.DaInscricaoAsync(encaminhamento.InscricaoId, CancellationToken.None))[0];
        ConvocacaoView posterior = daConvocacao with { Id = Guid.CreateVersion7(), PeriodoDeEnvio = new(Inicio, FimDaChamada.AddDays(30)) };
        _convocacoes.DaInscricaoAsync(encaminhamento.InscricaoId, Arg.Any<CancellationToken>()).Returns([daConvocacao, posterior]);

        InicioDaAnalise inicio = await LerAsync(encaminhamento, Inicio);

        inicio.PrimeiroDia.Should().Be(new DateOnly(2026, 2, 11));
    }

    [Fact]
    public async Task Ler_ConvocacaoQueALeituraNaoTraz_InterrompeComoErro()
    {
        EncaminhamentoDaConvocacao encaminhamento = Convocar(Publicar(Versao()));
        _convocacoes.DaInscricaoAsync(encaminhamento.InscricaoId, Arg.Any<CancellationToken>()).Returns([]);

        Func<Task> ler = () => LerAsync(encaminhamento, Inicio);

        await ler.Should().ThrowAsync<InvalidOperationException>().WithMessage($"*{encaminhamento.ConvocacaoId}*");
    }

    [Fact]
    public async Task Ler_FusoInstitucionalIndisponivel_FalhaSemLiberarAAnalise()
    {
        EncaminhamentoDaConvocacao encaminhamento = Convocar(Publicar(Versao()));
        DomainError indisponivel = new("Fuso.Indisponivel", "Fuso indisponível.");
        IResolvedorFusoInstitucional fuso = Substitute.For<IResolvedorFusoInstitucional>();
        fuso.Resolver().Returns(Result<TimeZoneInfo>.Failure(indisponivel));

        Result<InicioDaAnalise> resultado = await new InicioDaAnaliseDaConvocacao(_convocacoes, _processos, _codecs, fuso)
            .LerAsync(encaminhamento, Inicio, CancellationToken.None);

        resultado.Error.Should().Be(indisponivel);
    }

    private async Task<InicioDaAnalise> LerAsync(EncaminhamentoDaConvocacao encaminhamento, DateTimeOffset instante) =>
        (await new InicioDaAnaliseDaConvocacao(_convocacoes, _processos, _codecs, DivulgacaoDeTeste.Fuso())
            .LerAsync(encaminhamento, instante, CancellationToken.None)).Value!;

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

    /// <summary>A convocação para a fase do primeiro formulário, ou para a fase informada.</summary>
    private EncaminhamentoDaConvocacao Convocar(VersaoConfiguracao daChamada, string? faseChave = null)
    {
        ConfiguracaoPublicada configuracao = _codecs.Reidratar(daChamada).Value!.Configuracao;
        string fase = faseChave
            ?? configuracao.Cronograma.CronogramaFases.Single(f => f.Id == configuracao.Coleta.Formularios[0].FaseId).Chave.Valor;
        Guid banca = Guid.CreateVersion7();
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDaConvocacao.Criar(
            new(Guid.CreateVersion7(), NumeroDaChamada.Criar(1).Value!, _processoId, daChamada.Id),
            new(Guid.CreateVersion7(), Guid.CreateVersion7(), "AC"), banca, banca, Inicio);
        _convocacoes.DaInscricaoAsync(encaminhamento.InscricaoId, Arg.Any<CancellationToken>()).Returns([new ConvocacaoView(
            encaminhamento.ConvocacaoId, encaminhamento.ChamadaId, encaminhamento.InscricaoId, 1, _processoId, fase, daChamada.Id, new PeriodoDeEnvioView(Inicio, FimDaChamada),
            new GrupoDeVagasDeOrigemView(Guid.CreateVersion7(), "AC", "Ampla concorrência"))]);
        return encaminhamento;
    }
}
