namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A configuração publicada de uma fase com as bancas dela e das etapas; cada banca atende as modalidades que o teste declarar.</summary>
internal sealed class ConfiguracaoComBancasDeTeste(bool organizadaEmChamadas = true)
{
    private const string CodigoDaFase = "HABILITACAO";

    private readonly List<BancaRequerida> _daFase = [];
    private readonly List<EtapaProcesso> _etapas = [];
    private readonly List<ConferenciaDaBancaDeclarada> _conferencias = [];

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

    internal IReadOnlyList<AnaliseComBancas> Analises()
    {
        FaseCronograma fase = Fase();
        ConferenciasDasBancasPorChave conferencias = new(_conferencias);
        ConfiguracaoPublicada demais = VersoesPublicadasDeTeste.Versao([], []);

        return AnaliseComBancas.Da(fase, new(
            new CronogramaDeclarado(demais.Cronograma.Localidade, null, [fase], conferencias),
            new AvaliacaoDeclarada(_etapas, [], demais.Avaliacao.Classificacao, conferencias),
            demais.Vagas, demais.Exigencias, demais.Coleta, demais.DivulgacaoETaxa, null));
    }

    internal Guid DaFase(string chave) => _daFase.Single(banca => banca.Chave == Chave(chave)).Id;

    internal Guid DaEtapa(string chave) => _etapas.SelectMany(static etapa => etapa.Bancas).Single(banca => banca.Chave == Chave(chave)).Id;

    private FaseCronograma Fase() => FaseCronograma.Criar(
        Chave("fase"),
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), CodigoDaFase, OrigemDataFase.NaExecucao, agrupaEtapas: true,
            permitePedidoDeReenvio: true, coletaInscricao: false, coletaSolicitacaoIsencao: false).ComChamadas(organizadaEmChamadas),
        new DecisoesDeCronogramaDaFase(1, null, null, UnidadesDeTeste.Ceps),
        new PublicacoesDaFase([], RegraRecurso: null), _daFase).Value!;

    private static TipoEtapaSnapshot TipoDaEtapa() => TipoEtapaSnapshot.CriarComCaracteristicas(
        Guid.CreateVersion7(), "ANALISE_DE_TESTE", "Análise de teste", new(false, true, false, false, false)).Value!;

    private static ConferenciaDaBancaDeclarada Conferencia(string chave, string[]? modalidades) => new(
        Chave(chave), modalidades?.Select(static codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7())).ToList(), []);

    private static ChaveLocal Chave(string valor) => ChaveLocal.Criar(valor).Value!;
}
