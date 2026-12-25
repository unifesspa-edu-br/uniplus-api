namespace Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

/// <summary>Quem ocupou lugar na banca do primeiro voto ao encerramento de uma votação, tenha ou não votado.</summary>
internal static class IntegrantesDoEncerramento
{
    /// <param name="lugares">Os lugares da banca no instante do encerramento.</param>
    /// <param name="registros">Os registros de voto da votação encerrada.</param>
    /// <param name="encerradaEm">O instante do encerramento.</param>
    /// <exception cref="InvalidOperationException">Há voto de quem não integrou a banca na votação.</exception>
    internal static IReadOnlyList<(LugarOcupado Lugar, bool Votou)> De(
        LugaresDaBanca lugares, IReadOnlyList<VotoDaAvaliacao> registros, DateTimeOffset encerradaEm)
    {
        IReadOnlyList<LugarOcupado> ocupantes = lugares.OcupantesEntre(registros.Min(static voto => voto.RegistradoEm), encerradaEm);

        // A ocupação em que a pessoa votou leva o lugar do voto, que difere do dela quando o vice vota pelo lugar da presidência.
        Dictionary<LugarOcupado, Guid> lugarDoVoto = VotosDaVotacao.QueContam(registros)
            .ToDictionary(voto => OcupacaoEmQueVotou(ocupantes, voto), static voto => voto.LugarId);
        return
        [
            .. ocupantes.Select(ocupacao => lugarDoVoto.TryGetValue(ocupacao, out Guid lugarId)
                ? (ocupacao with { LugarId = lugarId }, true)
                : (ocupacao with { LugarId = LugarDeQuemNaoVotou(lugares, registros, ocupacao) }, false)),
        ];
    }

    // Quem substitui o vice que exerce a presidência completa a banca pelo lugar dela, salvo quando os dois trocam de lugar:
    // o vice vota pela presidência, ou outra pessoa já votou pelo lugar dele.
    private static Guid LugarDeQuemNaoVotou(LugaresDaBanca lugares, IReadOnlyList<VotoDaAvaliacao> registros, LugarOcupado ocupacao) =>
        lugares.PresidenciaDoViceSubstituidoEm(ocupacao) is { } presidencia
        && !VotosDaVotacao.QueContam(registros).Any(voto => voto.LugarId
            == (voto.DesignacaoDeQuemVotouId == presidencia.DesignacaoId ? presidencia.LugarId : ocupacao.LugarId))
            ? presidencia.LugarId
            : ocupacao.LugarId;

    private static LugarOcupado OcupacaoEmQueVotou(IReadOnlyList<LugarOcupado> ocupantes, VotoDaAvaliacao voto) =>
        ocupantes.Where(o => o.DesignacaoId == voto.DesignacaoDeQuemVotouId && o.IntegrouDe <= voto.RegistradoEm)
            .MaxBy(static o => o.IntegrouDe)
        ?? throw new InvalidOperationException("Há voto de quem não integrou a banca na votação.");
}
