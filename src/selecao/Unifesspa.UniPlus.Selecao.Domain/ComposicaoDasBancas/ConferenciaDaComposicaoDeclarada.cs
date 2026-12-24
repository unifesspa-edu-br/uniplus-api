namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// Confere titulares, suplentes, presidência e vice-presidência com o que a banca declara, contando quem está na banca ao mesmo
/// tempo, do instante da conferência em diante (UNI-REQ-0276 e UNI-REQ-0477).
/// </summary>
internal static class ConferenciaDaComposicaoDeclarada
{
    /// <param name="declarada">A composição que a banca declara no edital.</param>
    /// <param name="conjunto">As designações que compõem a banca, registradas ou em montagem.</param>
    /// <param name="incluidas">As designações em montagem, na ordem de inclusão.</param>
    /// <param name="instante">O instante da conferência.</param>
    internal static IEnumerable<FieldError> Erros(ComposicaoDeclarada declarada, IReadOnlyCollection<DesignacaoNaBanca> conjunto,
        IReadOnlyList<DesignacaoNaBanca> incluidas, DateTimeOffset instante)
    {
        MomentosDaComposicao momentos = MomentosDaComposicao.Desde(conjunto, instante);
        int titulares = momentos.MaiorNumero(static d => d.Titularidade == TitularidadeNaBanca.Titular);
        if (titulares < declarada.MinimoDeTitulares || titulares > declarada.MaximoDeTitulares)
        { yield return new(null, ComposicaoDaBancaErrors.TitularesForaDoDeclarado(titulares, declarada.MinimoDeTitulares, declarada.MaximoDeTitulares)); }

        if (SuplentesAcima(declarada, momentos) is { } excesso) { yield return excesso; }
        if (!PresidenciaConforme(declarada, momentos)) { yield return new(null, ComposicaoDaBancaErrors.PresidenciaForaDoDeclarado()); }
        if (momentos.MaiorNumero(static d => d.FuncaoNaBanca == FuncaoNaBanca.VicePresidencia) > (declarada.AdmiteVice ? 1 : 0))
        { yield return new(null, ComposicaoDaBancaErrors.ViceForaDoDeclarado()); }

        foreach (FieldError fora in TitularesForaDaBancaCompleta(declarada, momentos, incluidas)) { yield return fora; }
    }

    /// <summary>Os suplentes passam do máximo declarado; o mínimo é dispensado, e zero suplentes é permitido.</summary>
    internal static FieldError? SuplentesAcima(ComposicaoDeclarada declarada, IReadOnlyCollection<DesignacaoNaBanca> conjunto,
        DateTimeOffset instante) => SuplentesAcima(declarada, MomentosDaComposicao.Desde(conjunto, instante));

    private static FieldError? SuplentesAcima(ComposicaoDeclarada declarada, MomentosDaComposicao momentos)
    {
        int suplentes = momentos.MaiorNumero(static d => d.Titularidade == TitularidadeNaBanca.Suplente);
        return suplentes > declarada.MaximoDeSuplentes
            ? new(null, ComposicaoDaBancaErrors.SuplentesAcimaDoDeclarado(suplentes, declarada.MaximoDeSuplentes))
            : null;
    }

    private static bool PresidenciaConforme(ComposicaoDeclarada declarada, MomentosDaComposicao momentos) =>
        momentos.MaiorNumero(static d => d.FuncaoNaBanca == FuncaoNaBanca.Presidencia) <= 1
        && (!declarada.ExigePresidencia || momentos.TemPresidenciaComOMinimo(declarada.MinimoDeTitulares));

    // Sem momento completo, as recusas do conjunto já dizem o que falta.
    private static IEnumerable<FieldError> TitularesForaDaBancaCompleta(ComposicaoDeclarada declarada, MomentosDaComposicao momentos,
        IReadOnlyList<DesignacaoNaBanca> incluidas)
    {
        IReadOnlyList<DesignacaoNaBanca>[] completos = [.. momentos.Completos(declarada.MinimoDeTitulares, declarada.ExigePresidencia)];
        return completos.Length == 0 ? [] : incluidas
            .Where(linha => linha.Titularidade == TitularidadeNaBanca.Titular && !completos.Any(momento => momento.Contains(linha)))
            .Select(static linha => new FieldError(null, ComposicaoDaBancaErrors.TitularForaDaBancaCompleta(linha.Id)));
    }
}
