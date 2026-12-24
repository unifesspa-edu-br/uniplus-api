namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Globalization;

using Domain.Interfaces;
using Domain.Services;
using Domain.ValueObjects;

public sealed class ConfirmacaoDoConflitoPendente(ILeitorDosConflitosDoRetornoDoInep leitor)
{
    public async Task<IReadOnlyList<EvidenciasDaInscricaoDoInep>> ConfirmarAsync(
        IReadOnlyList<EvidenciasDaInscricaoDoInep> evidencias, ConfiguracaoPublicada configuracao,
        Guid processoId, Guid etapaId, CancellationToken cancellationToken = default)
    {
        int[] edicoes = [.. evidencias.SelectMany(static item => item.Evidencias)
            .Where(static item => item.Forma == FormaDaEvidenciaDoInep.ConflitoPendente)
            .Select(static item => item.EdicaoDoExame).Distinct()];
        Dictionary<int, IReadOnlyList<ConflitoDoRetornoDoInep>> conflitos = [];
        foreach (int edicao in edicoes)
            conflitos[edicao] = await leitor.ListarAsync(processoId, etapaId, edicao.ToString(CultureInfo.InvariantCulture), cancellationToken).ConfigureAwait(false);
        return Confirmar(evidencias, configuracao, etapaId, conflitos);
    }

    /// <param name="conflitosPorAno">Os conflitos já lidos em cada edição; a que não aparece não tem conflito vigente.</param>
    internal static IReadOnlyList<EvidenciasDaInscricaoDoInep> Confirmar(IReadOnlyList<EvidenciasDaInscricaoDoInep> evidencias,
        ConfiguracaoPublicada configuracao, Guid etapaId, IReadOnlyDictionary<int, IReadOnlyList<ConflitoDoRetornoDoInep>> conflitosPorAno)
    {
        Dictionary<int, HashSet<Guid>> pendentes = conflitosPorAno.ToDictionary(static par => par.Key,
            par => Pendentes(par.Value, LinhasQueConcorremNoCurso.De(configuracao, etapaId, par.Key)));
        return [.. evidencias.Select(item => new EvidenciasDaInscricaoDoInep(item.InscricaoId,
            [.. item.Evidencias.Select(e => Confirmar(e, item.InscricaoId, pendentes))]))];
    }

    private static HashSet<Guid> Pendentes(IReadOnlyList<ConflitoDoRetornoDoInep> conflitos, LinhasQueConcorremNoCurso apuracao) =>
        conflitos.Where(c => c.Vigente && apuracao.ConflitoPendente(apuracao.Completar(c))).Select(static c => c.Inscricao.Id).ToHashSet();

    private static EvidenciaDoRetornoDoInep Confirmar(EvidenciaDoRetornoDoInep evidencia, Guid inscricaoId,
        Dictionary<int, HashSet<Guid>> pendentes) =>
        evidencia.Forma == FormaDaEvidenciaDoInep.ConflitoPendente && !(pendentes.TryGetValue(evidencia.EdicaoDoExame, out HashSet<Guid>? daEdicao) && daEdicao.Contains(inscricaoId))
            ? EvidenciaDoRetornoDoInep.ComResultado(evidencia.EdicaoDoExame) : evidencia;
}
