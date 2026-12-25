namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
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

    internal ConfiguracaoComBancasDeTeste ComBancaNaFase(string chave, TipoDeBanca tipo, string[]? modalidades, params string[] categorias) =>
        ComBancaNaFase(chave, TiposDeBancaCopiadosDeTeste.De(tipo), modalidades, categorias);

    internal ConfiguracaoComBancasDeTeste ComBancaNaFase(string chave, TipoDeBancaCopiado tipo, string[]? modalidades, params string[] categorias)
    {
        _daFase.Add(BancaRequerida.Criar(Chave(chave), tipo,
            [.. categorias.Select(static codigo => CategoriaJulgada.Criar(Guid.CreateVersion7(), codigo, codigo))]));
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
        etapa.DefinirBancas([.. chaves.Select(chave => BancaDaEtapa.Criar(Chave(chave), TiposDeBancaCopiadosDeTeste.De(tipo)))]);
        _etapas.Add(etapa);
        _conferencias.AddRange(chaves.Select(chave => Conferencia(chave, modalidades)));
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
        _outrasFases.Add(NovaFase($"fase_{ordem}", codigo, new(ordem, null, null, unidade), bancas));
        return this;
    }

    /// <summary>Muda as modalidades que a banca atende, mantendo a banca, como numa retificação.</summary>
    internal void MudarModalidades(string chave, string[] modalidades)
    {
        _conferencias.RemoveAll(conferencia => conferencia.Chave == Chave(chave));
        _conferencias.Add(Conferencia(chave, modalidades));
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
            demais.Vagas, demais.Exigencias, demais.Coleta, demais.DivulgacaoETaxa, null);
    }

    internal Guid DaFase(string chave) => _daFase.Concat(_outrasFases.SelectMany(static fase => fase.BancasRequeridas))
        .Single(banca => banca.Chave == Chave(chave)).Id;

    internal Guid DaEtapa(string chave) => _etapas.SelectMany(static etapa => etapa.Bancas).Single(banca => banca.Chave == Chave(chave)).Id;

    internal Guid EtapaDa(string chave) => _etapas.Single(etapa => etapa.Bancas.Any(banca => banca.Chave == Chave(chave))).Id;

    private FaseCronograma Fase() => NovaFase("fase", CodigoDaFase, new(1, _periodoDaFase.Inicio, _periodoDaFase.Fim, UnidadesDeTeste.Ceps), _daFase);

    private FaseCronograma NovaFase(string chave, string codigo, DecisoesDeCronogramaDaFase decisoes, IReadOnlyList<BancaRequerida> bancas) =>
        FaseCronograma.Criar(
            Chave(chave),
            OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), codigo, OrigemDataFase.NaExecucao, agrupaEtapas: true,
                permitePedidoDeReenvio: true, coletaInscricao: false, coletaSolicitacaoIsencao: false).ComChamadas(organizadaEmChamadas),
            decisoes,
            new PublicacoesDaFase([], RegraRecurso: null), bancas).Value!;

    private static TipoEtapaSnapshot TipoDaEtapa() => TipoEtapaSnapshot.CriarComCaracteristicas(
        Guid.CreateVersion7(), "ANALISE_DE_TESTE", "Análise de teste", new(false, true, false, false, false)).Value!;

    private static ConferenciaDaBancaDeclarada Conferencia(string chave, string[]? modalidades) => new(
        Chave(chave), modalidades?.Select(static codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7())).ToList(), []);

    private static ChaveLocal Chave(string valor) => ChaveLocal.Criar(valor).Value!;
}
