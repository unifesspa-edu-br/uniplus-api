namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Quem está na banca ao mesmo tempo, do instante da conferência em diante. A banca só ganha gente quando um período começa,
/// por isso os maiores números e os momentos completos se decidem no instante e em cada início posterior.
/// </summary>
internal sealed class MomentosDaComposicao
{
    private readonly DesignacaoNaBanca[][] _momentos;

    private MomentosDaComposicao(DesignacaoNaBanca[][] momentos) => _momentos = momentos;

    internal static MomentosDaComposicao Desde(IReadOnlyCollection<DesignacaoNaBanca> conjunto, DateTimeOffset instante)
    {
        IEnumerable<DateTimeOffset> inicios = conjunto.Select(static d => d.VigenteDe).Where(inicio => inicio > instante).Distinct();
        return new([.. inicios.Prepend(instante).Select(momento => conjunto.Where(d => d.NoPeriodoEm(momento)).ToArray())]);
    }

    /// <summary>O maior número de pessoas ao mesmo tempo entre as designações que o filtro escolhe.</summary>
    internal int MaiorNumero(Func<DesignacaoNaBanca, bool> filtro) => _momentos.Max(momento => Pessoas(momento, filtro));

    /// <summary>
    /// Se a presidência está na banca quando ela tem o mínimo de titulares; quando o mínimo nunca é alcançado, basta que esteja
    /// em algum momento, para as duas recusas saírem separadas.
    /// </summary>
    internal bool TemPresidenciaComOMinimo(int minimoDeTitulares)
    {
        DesignacaoNaBanca[][] comOMinimo = [.. _momentos.Where(momento => TemOMinimo(momento, minimoDeTitulares))];
        return (comOMinimo.Length > 0 ? comOMinimo : _momentos).Any(static momento => momento.Any(EhPresidencia));
    }

    /// <summary>As designações de cada momento em que a banca tem o mínimo de titulares e, se exigida, a presidência.</summary>
    internal IEnumerable<IReadOnlyList<DesignacaoNaBanca>> Completos(int minimoDeTitulares, bool exigePresidencia) =>
        _momentos.Where(momento => TemOMinimo(momento, minimoDeTitulares) && (!exigePresidencia || momento.Any(EhPresidencia)));

    private static bool TemOMinimo(DesignacaoNaBanca[] momento, int minimoDeTitulares) =>
        Pessoas(momento, static d => d.Titularidade == TitularidadeNaBanca.Titular) >= minimoDeTitulares;

    // Só titular ocupa a presidência.
    private static bool EhPresidencia(DesignacaoNaBanca designacao) => designacao.FuncaoNaBanca == FuncaoNaBanca.Presidencia;

    // Quem tem duas designações no mesmo momento conta uma vez.
    private static int Pessoas(DesignacaoNaBanca[] momento, Func<DesignacaoNaBanca, bool> filtro) =>
        momento.Where(filtro).DistinctBy(static d => (d.Pessoa.Emissor, d.Pessoa.ContaId)).Count();
}
