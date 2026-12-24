namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>
/// O eixo temporal do processo: a localidade e a convenção que regem a contagem dos prazos, e as fases do cronograma. A localidade
/// ausente é a do documento que ainda não a declara, e a pendência dela recusa a publicação.
/// </summary>
public sealed class CronogramaDeclarado
{
    public CronogramaDeclarado(LocalidadeRegente? localidade, ReferenciaRegra? algoritmoContagemPrazo, IReadOnlyList<FaseCronograma> cronogramaFases,
        ConferenciasDasBancasPorChave? conferenciasDasBancas = null)
    {
        ArgumentNullException.ThrowIfNull(cronogramaFases);
        Localidade = localidade;
        AlgoritmoContagemPrazo = algoritmoContagemPrazo;
        CronogramaFases = [.. cronogramaFases];
        ConferenciasDasBancas = conferenciasDasBancas ?? new([]);
    }

    internal static CronogramaDeclarado DasIdentidades(
        LocalidadeRegente? localidade, ReferenciaRegra? algoritmo, IReadOnlyList<FaseCronograma> fases,
        IEnumerable<IdentidadeDaBanca> identidades) => new(localidade, algoritmo, fases)
        {
            ConferenciasDasBancas = ConferenciasDasBancasPorChave.DasIdentidades(identidades, LugarDaBanca.Fase),
            ChavesDasBancasRetiradas = IdentidadeDaBanca.ChavesRetiradas(identidades, LugarDaBanca.Fase),
        };

    public LocalidadeRegente? Localidade { get; }

    public ReferenciaRegra? AlgoritmoContagemPrazo { get; }

    public IReadOnlyList<FaseCronograma> CronogramaFases { get; }

    /// <summary>Alguma fase homologa as inscrições: quem participa da classificação sai do resultado dela.</summary>
    public bool TemHomologacaoDasInscricoes() => CronogramaFases.Any(static fase => fase.RegraDeHomologacao is not null);

    public IReadOnlyList<ChaveLocal> ChavesDasBancasRetiradas { get; internal init; } = [];

    public ConferenciasDasBancasPorChave ConferenciasDasBancas { get; internal init; } = new([]);
}
