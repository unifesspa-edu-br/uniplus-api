namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.PublicacaoDeTeste;

/// <summary>
/// Uma retificação que prorroga o término de uma fase cujo resultado preliminar já foi publicado e segue com o ciclo recursal
/// aberto: a versão publicada e o processo têm a mesma fase, e só o prazo muda. A conferência das condições da retificação lê
/// os atos do processo uma só vez, e o nome do tipo de ato vem da cópia que a versão publicada guarda.
/// </summary>
internal sealed class CenarioDoCicloNovoNaConferencia
{
    public const string TipoDoResultado = "RESULTADO_PROVA";
    public const string ChaveDaFase = "fase";
    public const string NomeDoTipoNaVersaoPublicada = "Resultado da prova publicado";

    private readonly ServicosDoCongelamentoDeTeste _servicos;
    private readonly BaseDaRetificacao _base;

    private CenarioDoCicloNovoNaConferencia(
        ProcessoSeletivo processo, ServicosDoCongelamentoDeTeste servicos, BaseDaRetificacao baseDaRetificacao, FaseCronograma faseDaBase, ProdutoDaFase preliminar, ProdutoDaFase definitivo)
    {
        Processo = processo;
        _servicos = servicos;
        _base = baseDaRetificacao;
        FaseDaBase = faseDaBase;
        Preliminar = preliminar;
        Definitivo = definitivo;
    }

    internal ServicosDoCongelamentoDeTeste Servicos => _servicos;

    public ProcessoSeletivo Processo { get; }

    public FaseCronograma FaseDaBase { get; }

    public ProdutoDaFase Preliminar { get; }

    public ProdutoDaFase Definitivo { get; }

    /// <summary>As leituras de atos que a conferência fez no registro local.</summary>
    public IAtoDoProcessoRepository Atos => _servicos.Atos;

    /// <summary>
    /// O preliminar da fase foi publicado, o definitivo não, e a retificação leva o término da fase em andamento
    /// <paramref name="diasAMaisNoTermino"/> dias adiante: prorroga quando positivo, antecipa quando negativo e não muda o prazo
    /// quando zero.
    /// </summary>
    public static CenarioDoCicloNovoNaConferencia ComPreliminarAberto(int diasAMaisNoTermino = 5)
    {
        ProdutoDaFase preliminar = ProdutoDaFase.Criar(TipoDoResultado, PapelDaPublicacaoPrevista.Preliminar);
        ProdutoDaFase definitivo = ProdutoDaFase.Criar(TipoDoResultado, PapelDaPublicacaoPrevista.Definitivo);
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("PS Ciclo novo", out _);
        (FaseCronograma daBase, FaseCronograma comOTerminoNovo) = DaBaseEDaRetificacao(processo, [preliminar, definitivo], diasAMaisNoTermino);

        Result definida = processo.DefinirCronogramaFases([comOTerminoNovo], [], new([]));
        definida.IsSuccess.Should().BeTrue(definida.Error?.Message);
        VersaoConfiguracao vigente = Publicar(processo);

        ServicosDoCongelamentoDeTeste servicos = ServicosDoCongelamentoDeTeste.Para(processo);
        servicos.Atos.ListarDoProcessoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns([PreliminarPublicado(processo.Id, daBase, preliminar)]);

        return new(processo, servicos, new BaseDaRetificacao(vigente, PrecondicaoIfMatch.Curinga, "Prorrogação da prova", Envelope(processo, daBase)), daBase, preliminar, definitivo);
    }

    /// <summary>O pedido declara estes ciclos novos, na ordem dada.</summary>
    public Task<CondicoesConferidas> ConferirAsync(params CicloNovoNoPedido?[] ciclosNovos)
    {
        ConferenciaDasCondicoesDaRetificacao conferencia = new(_servicos.DadosDaExecucao(), _servicos.Comparacao, _servicos.Portarias());

        return conferencia.ConferirAsync(Processo, OrigemCom(ciclosNovos), new InstanteDoComando(Agora, DateOnly.FromDateTime(Agora.UtcDateTime)), CancellationToken.None);
    }

    /// <summary>A origem da retificação que declara estes ciclos novos.</summary>
    public RetificacaoPeloDocumento OrigemCom(params CicloNovoNoPedido?[] ciclosNovos) =>
        new(_base, ConfiguracaoDeTeste.SemAlteracoes, CiclosNovosDoPedido.Ler(ciclosNovos).Value!);

    public static CicloNovoNoPedido DaFase(string papel) => new(ChaveDaFase, null, TipoDoResultado, papel);

    // A fase como a versão publicada a tem e como a retificação a deixa, com o término adiado ou adiantado.
    private static (FaseCronograma DaBase, FaseCronograma ComOTerminoNovo) DaBaseEDaRetificacao(ProcessoSeletivo processo, IReadOnlyList<ProdutoDaFase> produtos, int diasAMaisNoTermino)
    {
        FaseCronograma doProcesso = processo.CronogramaFases.Single();
        DateTimeOffset fimPublicado = doProcesso.Fim!.Value;

        return (ComOsProdutos(doProcesso, produtos, fimPublicado), ComOsProdutos(doProcesso, produtos, fimPublicado.AddDays(diasAMaisNoTermino)));
    }

    // A mesma fase que o processo tem, com os produtos do resultado da prova a mais e o término dado.
    private static FaseCronograma ComOsProdutos(FaseCronograma fase, IReadOnlyList<ProdutoDaFase> produtos, DateTimeOffset fim) => FaseCronograma.Criar(
        fase.Chave,
        OrigensDoTipoDeFaseDeTeste.Da(
            fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao),
        new DecisoesDeCronogramaDaFase(fase.Ordem, fase.Inicio, fim, fase.UnidadeResponsavel),
        HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologa([.. fase.Produtos, .. produtos], fase.RegraRecurso),
        [.. fase.BancasRequeridas]).Value!;

    private static Result<EnvelopeReidratado> Envelope(ProcessoSeletivo processo, FaseCronograma faseDaBase)
    {
        ConfiguracaoPublicada configuracao = ConfiguracaoPublicadaDeTeste.ComCronograma(
            ConfiguracaoPublicadaDeTeste.DoProcesso(processo), new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, [faseDaBase]));
        Dictionary<string, TipoDeAtoCongelado> tipos = new(StringComparer.Ordinal)
        {
            [TipoDoResultado] = new(TipoDoResultado, NomeDoTipoNaVersaoPublicada, UnicoPorObjeto: false, EhResultado: true, CongelaConfiguracao: false),
        };

        return Result<EnvelopeReidratado>.Success(new EnvelopeReidratado(
            configuracao, DadosDoEdital(), ProcessoSeletivoConformeBuilder.HashFixo, "America/Sao_Paulo", retificacao: null, conformidade: null,
            dadosDeCatalogo: new DadosDeCatalogoDaConfiguracaoPublicada(TiposDeAtoCongelados: tipos)));
    }

    private static AtoDoProcesso PreliminarPublicado(Guid processoId, FaseCronograma fase, ProdutoDaFase preliminar) => AtoDoProcesso.Registrar(
        new NovoAtoDoProcesso(
            Guid.CreateVersion7(), processoId, TipoDoResultado, "Resultado da prova", "1/2026", new DateOnly(2026, 1, 20),
            "Diretor do CEPS", "ceps", "ps-eixos", Guid.CreateVersion7(), [], PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(IdentidadeDoItemDoEdital.DaFase(fase, preliminar), 1)),
        new RelogioFixo(Agora).GetUtcNow()).Value!;
}
