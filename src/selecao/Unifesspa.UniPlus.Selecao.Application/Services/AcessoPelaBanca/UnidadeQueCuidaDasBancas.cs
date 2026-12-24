namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// A regra única de qual unidade cuida das bancas de um lugar do processo: a que a etapa declara e, sem ela, a da fase. A banca da
/// própria fase não tem etapa e segue a da fase.
/// </summary>
public static class UnidadeQueCuidaDasBancas
{
    /// <summary>A fase com a unidade que cuida das bancas, ou nulo quando nem a etapa nem a fase têm unidade.</summary>
    public static UnidadeDaFase? Da(Guid faseId, Guid? unidadeDaFase, Guid? declaradaNaEtapa) =>
        (declaradaNaEtapa ?? unidadeDaFase) is { } unidade ? new UnidadeDaFase(faseId, unidade) : null;
}
