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
        Dictionary<int, HashSet<Guid>> pendentes = [];
        foreach (int edicao in edicoes)
            pendentes[edicao] = await LerPendentesAsync(configuracao, processoId, etapaId, edicao, cancellationToken).ConfigureAwait(false);
        return [.. evidencias.Select(item => new EvidenciasDaInscricaoDoInep(item.InscricaoId,
            [.. item.Evidencias.Select(e => Confirmar(e, item.InscricaoId, pendentes))]))];
    }

    private async Task<HashSet<Guid>> LerPendentesAsync(ConfiguracaoPublicada configuracao, Guid processoId,
        Guid etapaId, int edicao, CancellationToken cancellationToken)
    {
        string codigo = edicao.ToString(CultureInfo.InvariantCulture);
        IReadOnlyList<ConflitoDoRetornoDoInep> conflitos = await leitor.ListarAsync(processoId, etapaId, codigo, cancellationToken).ConfigureAwait(false);
        LinhasQueConcorremNoCurso apuracao = LinhasQueConcorremNoCurso.De(configuracao, etapaId, EdicaoDoEnemDaNota.De(codigo).Ano);
        return conflitos.Where(c => c.Vigente && apuracao.ConflitoPendente(apuracao.Completar(c))).Select(static c => c.Inscricao.Id).ToHashSet();
    }

    private static EvidenciaDoRetornoDoInep Confirmar(EvidenciaDoRetornoDoInep evidencia, Guid inscricaoId,
        Dictionary<int, HashSet<Guid>> pendentes) =>
        evidencia.Forma == FormaDaEvidenciaDoInep.ConflitoPendente && !pendentes[evidencia.EdicaoDoExame].Contains(inscricaoId)
            ? EvidenciaDoRetornoDoInep.ComResultado(evidencia.EdicaoDoExame) : evidencia;
}
