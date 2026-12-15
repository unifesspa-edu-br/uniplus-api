namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Confere o conjunto de titulares, suplentes, presidência e vice-presidência com o que a banca declara.</summary>
internal static class ConferenciaDaComposicaoDeclarada
{
    internal static IEnumerable<FieldError> Erros(ComposicaoDeclarada declarada, IReadOnlyCollection<DesignacaoNaBanca> conjunto)
    {
        int titulares = conjunto.Count(d => d.Titularidade == TitularidadeNaBanca.Titular);
        if (titulares < declarada.MinimoDeTitulares || titulares > declarada.MaximoDeTitulares)
        { yield return new(null, ComposicaoDaBancaErrors.TitularesForaDoDeclarado(titulares, declarada.MinimoDeTitulares, declarada.MaximoDeTitulares)); }
        if (SuplentesAcima(declarada, conjunto) is { } excesso) { yield return excesso; }
        if (!PresidenciaConforme(declarada, Contar(conjunto, FuncaoNaBanca.Presidencia)))
        { yield return new(null, ComposicaoDaBancaErrors.PresidenciaForaDoDeclarado()); }
        if (!ViceConforme(declarada, Contar(conjunto, FuncaoNaBanca.VicePresidencia)))
        { yield return new(null, ComposicaoDaBancaErrors.ViceForaDoDeclarado()); }
    }

    /// <summary>Os suplentes passam do máximo declarado; o mínimo é dispensado, e zero suplentes é permitido.</summary>
    internal static FieldError? SuplentesAcima(ComposicaoDeclarada declarada, IReadOnlyCollection<DesignacaoNaBanca> conjunto)
    {
        int suplentes = conjunto.Count(d => d.Titularidade == TitularidadeNaBanca.Suplente);
        return suplentes > declarada.MaximoDeSuplentes
            ? new(null, ComposicaoDaBancaErrors.SuplentesAcimaDoDeclarado(suplentes, declarada.MaximoDeSuplentes))
            : null;
    }

    private static int Contar(IReadOnlyCollection<DesignacaoNaBanca> conjunto, FuncaoNaBanca funcao) =>
        conjunto.Count(d => d.FuncaoNaBanca == funcao && d.Titularidade == TitularidadeNaBanca.Titular);

    private static bool PresidenciaConforme(ComposicaoDeclarada declarada, int presidencias) =>
        declarada.ExigePresidencia ? presidencias == 1 : presidencias <= 1;

    private static bool ViceConforme(ComposicaoDeclarada declarada, int vices) =>
        declarada.AdmiteVice ? vices <= 1 : vices == 0;
}
