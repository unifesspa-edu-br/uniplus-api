namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma banca que recebe convocados e as modalidades da convocação que ela atende.</summary>
internal sealed record BancaQueRecebeConvocados(Guid Id, FiltroDeModalidades Modalidades);

/// <summary>
/// A fase, ou uma etapa dela, com banca que recebe convocados: quem passa por ela e as bancas, na ordem do edital, reunidas
/// pelo tipo e pelos candidatos que atendem. De cada grupo sai uma banca para cada convocado que passa pelo lugar.
/// </summary>
/// <param name="CondicaoDoPublico">Quem passa pelo lugar; nula, todos passam.</param>
internal sealed record LugarQueRecebeConvocados(PredicadoDnf? CondicaoDoPublico, IReadOnlyList<IReadOnlyList<BancaQueRecebeConvocados>> Grupos)
{
    /// <summary>A fase e as etapas dela, na ordem do edital; o lugar sem banca que receba convocados fica fora.</summary>
    internal static IReadOnlyList<LugarQueRecebeConvocados> Da(FaseCronograma fase, ConfiguracaoPublicada configuracao)
    {
        IEnumerable<EtapaProcesso> etapas = configuracao.Avaliacao.Etapas
            .Where(etapa => string.Equals(etapa.FaseCodigo, fase.Codigo, StringComparison.Ordinal));
        IEnumerable<LugarQueRecebeConvocados> lugares =
            OrdemDaConfiguracao.Etapas(etapas).Select(etapa => DaEtapa(etapa, configuracao.Avaliacao.ConferenciasDasBancas))
                .Prepend(DaFase(fase, configuracao.Cronograma.ConferenciasDasBancas));

        return [.. lugares.Where(static lugar => lugar.Grupos.Count > 0)];
    }

    internal Ternario Recebe(IReadOnlyDictionary<string, DadoResolvido> dados) => CondicaoDoPublico?.Avaliar(dados) ?? Ternario.Verdadeiro;

    private static LugarQueRecebeConvocados DaFase(FaseCronograma fase, ConferenciasDasBancasPorChave conferencias) => new(
        null,
        Agrupar([.. fase.BancasRequeridas.Where(static banca => banca.Tipo.RecebeConvocados)],
            static banca => (banca.Tipo.Codigo, banca.ChaveDosCandidatosAtendidos()), banca => Banca(banca.Id, banca.Chave, conferencias)));

    private static LugarQueRecebeConvocados DaEtapa(EtapaProcesso etapa, ConferenciasDasBancasPorChave conferencias) => new(
        etapa.CondicaoDoPublico,
        Agrupar([.. etapa.Bancas.Where(static banca => banca.Tipo.RecebeConvocados)],
            static banca => (banca.Tipo.Codigo, []), banca => Banca(banca.Id, banca.Chave, conferencias)));

    private static List<IReadOnlyList<BancaQueRecebeConvocados>> Agrupar<TBanca>(
        IReadOnlyList<TBanca> bancas, Func<TBanca, (TipoDeBanca Tipo, IReadOnlyList<string> Categorias)> atendidos, Func<TBanca, BancaQueRecebeConvocados> criar) =>
        [.. GrupoDeCandidatosAtendidos.Agrupar([.. bancas.Select(atendidos)])
            .Select(grupo => (IReadOnlyList<BancaQueRecebeConvocados>)[.. grupo.Posicoes.Select(posicao => criar(bancas[posicao]))])];

    private static BancaQueRecebeConvocados Banca(Guid id, ChaveLocal chave, ConferenciasDasBancasPorChave conferencias) =>
        new(id, conferencias.Buscar(chave)?.Filtro ?? FiltroDeModalidades.Ausente);
}
