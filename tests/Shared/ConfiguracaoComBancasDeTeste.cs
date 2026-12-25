namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A configuração publicada de uma fase com as bancas dela e das etapas, e das outras fases que o teste acrescentar; cada banca atende as
/// modalidades que o teste declarar.
/// </summary>
internal sealed class ConfiguracaoComBancasDeTeste(bool organizadaEmChamadas = true)
{
    private const string CodigoDaFase = "HABILITACAO";

    private readonly List<BancaRequerida> _daFase = [];
    private readonly List<EtapaProcesso> _etapas = [];
    private readonly List<ConferenciaDaBancaDeclarada> _conferencias = [];
    private readonly List<FaseCronograma> _outrasFases = [];
    private (DateTimeOffset? Inicio, DateTimeOffset? Fim) _periodoDaFase;
    private (RegraDeDeliberacao? Regra, ConsequenciaDoDescumprimento? Consequencia, bool? Impedimento) _declarado;
    private ParametrosDeclaradosDoRecurso? _recursoDaFase;
    private string[] _ofertadas = [];

    internal ConfiguracaoComBancasDeTeste ComBancaNaFase(string chave, TipoDeBanca tipo, string[]? modalidades, params string[] categorias) =>
        ComBancaNaFase(chave, TiposDeBancaCopiadosDeTeste.De(tipo), modalidades, categorias);

    internal ConfiguracaoComBancasDeTeste ComBancaNaFase(string chave, TipoDeBancaCopiado tipo, string[]? modalidades, params string[] categorias)
    {
        BancaRequerida banca = BancaRequerida.Criar(Chave(chave), tipo,
            [.. categorias.Select(static codigo => CategoriaJulgada.Criar(Guid.CreateVersion7(), codigo, codigo))],
            _declarado.Regra, consequenciaDaAusencia: _declarado.Consequencia);
        banca.DeclararImpedimentoDeQuemAvaliou(_declarado.Impedimento);
        _daFase.Add(banca);
        _conferencias.Add(Conferencia(chave, modalidades));
        return this;
    }

    /// <summary>Uma etapa com bancas do mesmo tipo, que atendem as mesmas modalidades.</summary>
    internal ConfiguracaoComBancasDeTeste ComEtapa(int ordem, TipoDeBanca tipo, string[] modalidades, string[] chaves, string codigoDaFase = CodigoDaFase)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(
            Chave($"etapa_{ordem}"),
            new IdentificacaoDaEtapa($"Etapa {ordem}", CaraterEtapa.Eliminatoria, TipoDaEtapa(), ordem, codigoDaFase, VinculosDaPreAnalise.Nenhum),
            new DeclaracaoDaAvaliacaoDaEtapa(null, null, null, null, null, null, null)).Value!;
        etapa.DefinirBancas([.. chaves.Select(chave => BancaNaEtapa(chave, tipo))]);
        _etapas.Add(etapa);
        _conferencias.AddRange(chaves.Select(chave => Conferencia(chave, modalidades)));
        return this;
    }

    /// <summary>O que as bancas incluídas depois desta chamada declaram sobre deliberação, ausência e impedimento.</summary>
    internal ConfiguracaoComBancasDeTeste DeclarandoNasProximasBancas(
        RegraDeDeliberacao regra, ConsequenciaDoDescumprimento consequencia, bool impedeQuemAvaliou)
    {
        _declarado = (regra, consequencia, impedeQuemAvaliou);
        return this;
    }

    /// <summary>A fase passa a publicar o resultado preliminar e o definitivo e a admitir recurso contra o preliminar.</summary>
    internal ConfiguracaoComBancasDeTeste ComRecursoNaFase(ParametrosDeclaradosDoRecurso parametros)
    {
        _recursoDaFase = parametros;
        return this;
    }

    /// <summary>A etapa da banca dada publica um resultado preliminar por ato e abre um recurso contra cada um.</summary>
    internal ConfiguracaoComBancasDeTeste ComRecursosNaEtapa(
        string chaveDaBanca, params (string Ato, ParametrosDeclaradosDoRecurso Parametros)[] recursos)
    {
        EtapaProcesso etapa = _etapas.Single(etapa => etapa.Id == EtapaDa(chaveDaBanca));
        ProdutoDaEtapa[] produtos = [.. recursos.Select(static recurso => ProdutoDaEtapa.Criar(recurso.Ato, PapelDaPublicacaoPrevista.Preliminar))];
        Result[] definidos =
        [
            etapa.DefinirProdutos(produtos),
            etapa.DefinirRecursos([.. recursos.Zip(produtos, static (recurso, produto) =>
                RecursoDaEtapa.Criar(RegraDoPrazo(), recurso.Parametros, produto.Id).Value!)]),
        ];
        return definidos.All(static definido => definido.IsSuccess) ? this : throw new InvalidOperationException("Os recursos da etapa do teste foram recusados.");
    }

    /// <summary>As modalidades que a única oferta do processo seleciona.</summary>
    internal ConfiguracaoComBancasDeTeste ComModalidadesOfertadas(params string[] codigos)
    {
        _ofertadas = codigos;
        return this;
    }

    /// <summary>Declara no cronograma o período da fase.</summary>
    internal ConfiguracaoComBancasDeTeste ComPeriodoDaFase(DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        _periodoDaFase = (inicio, fim);
        return this;
    }

    /// <summary>Declara o período próprio das etapas já incluídas.</summary>
    internal ConfiguracaoComBancasDeTeste ComPeriodoDasEtapas(DateTimeOffset? inicio, DateTimeOffset? fim)
    {
        if (_etapas.Any(etapa => etapa.DefinirPeriodo(inicio, fim).IsFailure))
        {
            throw new InvalidOperationException("O período da etapa do teste foi recusado.");
        }

        return this;
    }

    /// <summary>Declara, na etapa da banca dada, a unidade que cuida das bancas dela.</summary>
    internal ConfiguracaoComBancasDeTeste ComUnidadeDasBancas(string chaveDaBanca, UnidadeResponsavelSnapshot unidade)
    {
        _etapas.Single(etapa => etapa.Id == EtapaDa(chaveDaBanca)).DefinirUnidadeDasBancas(unidade);
        return this;
    }

    /// <summary>Declara que as bancas dadas, da fase ou das etapas, recebem as pessoas em sessão presencial.</summary>
    internal ConfiguracaoComBancasDeTeste ComSessao(params string[] chaves)
    {
        SessaoDaBanca? sessao = SessaoDaBanca.Criar("PRESENCIAL", "Sala 1", null, "banca").Value;
        ChaveLocal[] comSessao = [.. chaves.Select(Chave)];
        _daFase.Where(banca => comSessao.Contains(banca.Chave)).ToList().ForEach(banca => banca.DeclararSessaoELiberacao(sessao, null));
        _etapas.SelectMany(static etapa => etapa.Bancas).Where(banca => comSessao.Contains(banca.Chave)).ToList()
            .ForEach(banca => banca.DeclararSessaoELiberacao(sessao, null));
        return this;
    }

    /// <summary>Outra fase, na unidade dada, com uma banca de análise documental para cada chave.</summary>
    internal ConfiguracaoComBancasDeTeste ComOutraFase(int ordem, string codigo, UnidadeResponsavelSnapshot unidade, params string[] chaves)
    {
        BancaRequerida[] bancas = [.. chaves.Select(static chave =>
            BancaRequerida.Criar(Chave(chave), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), []))];
        _conferencias.AddRange(chaves.Select(static chave => Conferencia(chave, ["AC"])));
        _outrasFases.Add(NovaFase($"fase_{ordem}", codigo, new(ordem, null, null, unidade), new([], RegraRecurso: null), bancas));
        return this;
    }

    /// <summary>Muda as modalidades que a banca atende, mantendo a banca, como numa retificação.</summary>
    internal void MudarModalidades(string chave, string[] modalidades)
    {
        _conferencias.RemoveAll(conferencia => conferencia.Chave == Chave(chave));
        _conferencias.Add(Conferencia(chave, modalidades));
    }

    /// <summary>A banca passa a ter, no edital, um item de conferência para cada texto dado, na ordem.</summary>
    internal ConfiguracaoComBancasDeTeste ComItensDeConferencia(string chaveDaBanca, params string[] textos)
    {
        int posicao = _conferencias.FindIndex(conferencia => conferencia.Chave == Chave(chaveDaBanca));
        _conferencias[posicao] = _conferencias[posicao] with
        {
            Itens = [.. textos.Select(static (texto, indice) => ItemDeConferencia.Criar(Chave($"item_{indice + 1}"), texto, indice + 1))],
        };
        return this;
    }

    /// <summary>Retira a banca da fase, como numa retificação.</summary>
    internal void RetirarDaFase(string chave) => _daFase.RemoveAll(banca => banca.Chave == Chave(chave));

    internal IReadOnlyList<AnaliseComBancas> Analises()
    {
        ConfiguracaoPublicada configuracao = Configuracao();
        return AnaliseComBancas.Da(configuracao.Cronograma.CronogramaFases.Single(), configuracao);
    }

    /// <summary>A configuração com as fases; cada chamada dá outro id à primeira fase e conserva os das outras, das bancas e das etapas.</summary>
    internal ConfiguracaoPublicada Configuracao()
    {
        ConferenciasDasBancasPorChave conferencias = new(_conferencias);
        ConfiguracaoPublicada demais = VersoesPublicadasDeTeste.Versao([], []);

        return new(
            new CronogramaDeclarado(demais.Cronograma.Localidade, null, [.. _outrasFases, Fase()], conferencias),
            new AvaliacaoDeclarada(_etapas, [], demais.Avaliacao.Classificacao, conferencias),
            _ofertadas.Length == 0 ? demais.Vagas : Vagas(demais.Vagas), demais.Exigencias, demais.Coleta, demais.DivulgacaoETaxa, null);
    }

    internal Guid DaFase(string chave) => _daFase.Concat(_outrasFases.SelectMany(static fase => fase.BancasRequeridas))
        .Single(banca => banca.Chave == Chave(chave)).Id;

    internal Guid DaEtapa(string chave) => _etapas.SelectMany(static etapa => etapa.Bancas).Single(banca => banca.Chave == Chave(chave)).Id;

    internal Guid EtapaDa(string chave) => _etapas.Single(etapa => etapa.Bancas.Any(banca => banca.Chave == Chave(chave))).Id;

    private FaseCronograma Fase() => NovaFase("fase", CodigoDaFase, new(1, _periodoDaFase.Inicio, _periodoDaFase.Fim, UnidadesDeTeste.Ceps), Publicacoes(), _daFase);

    private FaseCronograma NovaFase(
        string chave, string codigo, DecisoesDeCronogramaDaFase decisoes, PublicacoesDaFase publicacoes, IReadOnlyList<BancaRequerida> bancas) =>
        FaseCronograma.Criar(
            Chave(chave),
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), codigo, OrigemDataFase.NaExecucao, agrupaEtapas: true,
                permitePedidoDeReenvio: true, coletaInscricao: false, coletaSolicitacaoIsencao: false).ComChamadas(organizadaEmChamadas),
            decisoes,
            publicacoes, bancas).Value!;

    private PublicacoesDaFase Publicacoes()
    {
        if (_recursoDaFase is not { } parametros)
        {
            return new([], RegraRecurso: null);
        }

        ProdutoDaFase preliminar = ProdutoDaFase.Criar("RESULTADO_DA_ANALISE", PapelDaPublicacaoPrevista.Preliminar);
        return new([preliminar, ProdutoDaFase.Criar("RESULTADO_DA_ANALISE", PapelDaPublicacaoPrevista.Definitivo)],
            RegraRecursoFase.Criar(RegraDoPrazo(), parametros, preliminar.Id).Value!);
    }

    private BancaDaEtapa BancaNaEtapa(string chave, TipoDeBanca tipo)
    {
        BancaDaEtapa banca = BancaDaEtapa.Criar(
            Chave(chave), TiposDeBancaCopiadosDeTeste.De(tipo), _declarado.Regra, consequenciaDaAusencia: _declarado.Consequencia);
        banca.DeclararImpedimentoDeQuemAvaliou(_declarado.Impedimento);
        return banca;
    }

    private VagasDeclaradas Vagas(VagasDeclaradas demais)
    {
        Result<ConfiguracaoDistribuicaoVagas> criada = ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(), new DistribuicaoDeVagasDeclarada
        {
            // Cada modalidade oferta uma vaga, e o total da oferta tem de fechar com a soma delas.
            VagasOfertadasBase = _ofertadas.Length,
            PercentualDaReservaLegal = 1m,
            RegraDeDistribuicao = ReferenciaRegra.De(RegraDeDistribuicaoDeVagas.Institucional.Codigo(), "v1", new string('a', 64)),
            Modalidades = [.. _ofertadas.Select(Modalidade)],
        }, new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina });
        ConfiguracaoDistribuicaoVagas oferta = criada.IsSuccess
            ? criada.Value!
            : throw new InvalidOperationException($"A distribuição de vagas do teste foi recusada: {criada.Error!.Message}");

        return new([oferta], demais.OpcoesDeCurso, demais.AplicaFada, demais.Fada, demais.Cascata, demais.AtendimentoEspecializado, demais.Preenchimento);
    }

    private static ModalidadeSelecionada Modalidade(string codigo) => ModalidadeSelecionada.Criar(
        ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.SuplementarAoTotal) with
        { BaseLegal = "base legal" }, 1).Value!;

    private static ReferenciaRegra RegraDoPrazo() =>
        ReferenciaRegra.De(RegraDePrazoDoRecurso.ContadoDaPublicacaoDoAto.Codigo(), "1", new string('b', 64));

    private static TipoEtapaSnapshot TipoDaEtapa() => TipoEtapaSnapshot.CriarComCaracteristicas(
        Guid.CreateVersion7(), "ANALISE_DE_TESTE", "Análise de teste", new(false, true, false, false, false)).Value!;

    private static ConferenciaDaBancaDeclarada Conferencia(string chave, string[]? modalidades) => new(
        Chave(chave), modalidades?.Select(static codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7())).ToList(), []);

    private static ChaveLocal Chave(string valor) => ChaveLocal.Criar(valor).Value!;
}
