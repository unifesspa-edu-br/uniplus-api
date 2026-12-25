namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A regra única de qual unidade cuida das bancas de um lugar do processo: a que a etapa declara e, sem ela, a da fase. A banca da
/// própria fase não tem etapa e segue a da fase.
/// </summary>
public static class UnidadeQueCuidaDasBancas
{
    /// <summary>A fase com a unidade que cuida das bancas, ou nulo quando nem a etapa nem a fase têm unidade.</summary>
    public static UnidadeDaFase? Da(Guid faseId, Guid? unidadeDaFase, Guid? declaradaNaEtapa) =>
        (declaradaNaEtapa ?? unidadeDaFase) is { } unidade ? new UnidadeDaFase(faseId, unidade) : null;

    /// <summary>A mesma regra sobre os dados publicados das unidades, para quem precisa também da sigla e do nome.</summary>
    internal static UnidadeResponsavelSnapshot? Da(UnidadeResponsavelSnapshot? daFase, UnidadeResponsavelSnapshot? declaradaNaEtapa) =>
        declaradaNaEtapa ?? daFase;
}
