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
            ChavesDasBancasRetiradas = [.. identidades.Where(banca => banca.Lugar == LugarDaBanca.Fase && banca.RetiradaNaVersao is not null).Select(static banca => banca.Chave)],
        };

    public LocalidadeRegente? Localidade { get; }

    public ReferenciaRegra? AlgoritmoContagemPrazo { get; }

    public IReadOnlyList<FaseCronograma> CronogramaFases { get; }

    public IReadOnlyList<ChaveLocal> ChavesDasBancasRetiradas { get; internal init; } = [];

    public ConferenciasDasBancasPorChave ConferenciasDasBancas { get; internal init; } = new([]);
}
