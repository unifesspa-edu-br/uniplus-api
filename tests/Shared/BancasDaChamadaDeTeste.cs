namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A fase organizada em chamadas, as etapas dela e as modalidades que cada banca atende, como o teste declarar.</summary>
internal static class BancasDaChamadaDeTeste
{
    internal const string ModalidadeDaConvocacao = "MODALIDADE_CONVOCACAO";

    private const string CodigoDaFase = "HABILITACAO";

    internal static ChaveLocal ChaveDaFase { get; } = Chave("fase_da_chamada");

    internal static ChaveLocal Chave(string valor) => ChaveLocal.Criar(valor).Value!;

    internal static PredicadoDnf Convocado(params string[] modalidades) =>
        ExibicaoDeTeste.Quando(ModalidadeDaConvocacao, Operador.AlgumDe, modalidades);

    internal static FaseCronograma Fase(params BancaRequerida[] bancas) => FaseCronograma.Criar(
        ChaveDaFase,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), CodigoDaFase, OrigemDataFase.NaExecucao, agrupaEtapas: true,
            permitePedidoDeReenvio: true, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(2, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Cga),
        new PublicacoesDaFase([], null), bancas).Value!;

    internal static BancaDaEtapa Banca(string chave, TipoDeBanca tipo, PapelDaBanca papel = PapelDaBanca.AvaliaOMerito) =>
        BancaDaEtapa.Criar(Chave(chave), TiposDeBancaCopiadosDeTeste.Com(tipo, papel), BancasDeTeste.Regra());

    internal static EtapaProcesso Etapa(int ordem, PredicadoDnf? condicaoDoPublico, params BancaDaEtapa[] bancas) =>
        EtapaDaFase(CodigoDaFase, ordem, condicaoDoPublico, bancas);

    /// <summary>A etapa de conferência ligada à fase ou à etapa que produz os dados que ela confere.</summary>
    internal static EtapaProcesso PreAnalise(int ordem, VinculosDaPreAnalise vinculos, params BancaDaEtapa[] bancas) =>
        Criar(CodigoDaFase, ordem, CaraterEtapa.Conferencia, vinculos, null, bancas);

    internal static EtapaProcesso EtapaDaFase(string codigoDaFase, int ordem, PredicadoDnf? condicaoDoPublico, params BancaDaEtapa[] bancas) =>
        Criar(codigoDaFase, ordem, CaraterEtapa.Eliminatoria, VinculosDaPreAnalise.Nenhum, condicaoDoPublico, bancas);

    private static EtapaProcesso Criar(string codigoDaFase, int ordem, CaraterEtapa carater, VinculosDaPreAnalise vinculos,
        PredicadoDnf? condicaoDoPublico, BancaDaEtapa[] bancas)
    {
        bool conferencia = carater == CaraterEtapa.Conferencia;
        EtapaProcesso etapa = EtapaProcesso.Criar(
            Chave($"etapa_{ordem}"),
            new IdentificacaoDaEtapa($"Etapa {ordem}", carater,
                TipoEtapaSnapshot.CriarComCaracteristicas(Guid.CreateVersion7(), "CONFERENCIA_DE_TESTE", "Conferência de teste",
                    new(false, !conferencia, false, false, conferencia)).Value!, ordem, codigoDaFase, vinculos),
            new DeclaracaoDaAvaliacaoDaEtapa(null, null, null, null, null, null, null)).Value!;
        etapa.DefinirCondicaoDoPublico(condicaoDoPublico);
        etapa.DefinirBancas(bancas);
        return etapa;
    }

    /// <param name="atende">Por chave da banca, as modalidades que ela atende; nulo é a lista não declarada.</param>
    /// <param name="itens">Por chave da banca, os itens que ela confere; a banca só entra por aqui quando também está em <paramref name="atende"/>.</param>
    internal static ConfiguracaoPublicada Configuracao(FaseCronograma fase, IReadOnlyList<EtapaProcesso> etapas,
        IReadOnlyDictionary<string, string[]?> atende, ConfiguracaoPublicada? modelo = null, IReadOnlyDictionary<string, ItemDeConferencia[]>? itens = null)
    {
        ConfiguracaoPublicada demais = modelo ?? VersoesPublicadasDeTeste.Versao([], []);
        ConferenciasDasBancasPorChave conferencias = new(atende.Select(banca => new ConferenciaDaBancaDeclarada(
            Chave(banca.Key), banca.Value?.Select(static codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7())).ToList(),
            itens?.GetValueOrDefault(banca.Key) ?? [])));

        return new(
            new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, [fase, .. demais.Cronograma.CronogramaFases], conferencias),
            new AvaliacaoDeclarada(etapas, [], demais.Avaliacao.Classificacao, conferencias),
            demais.Vagas, demais.Exigencias, demais.Coleta, demais.DivulgacaoETaxa, null);
    }
}
