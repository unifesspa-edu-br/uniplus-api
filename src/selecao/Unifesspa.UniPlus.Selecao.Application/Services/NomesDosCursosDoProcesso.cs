namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O nome com que cada curso do processo aparece para quem consulta.</summary>
internal static class NomesDosCursosDoProcesso
{
    /// <summary>O nome de cada curso do processo; quando dois têm o mesmo, o nome completo, com unidade, cidade e turno.</summary>
    internal static IReadOnlyDictionary<Guid, string> De(VagasDeclaradas vagas)
    {
        HashSet<string?> repetidos = [.. vagas.DistribuicaoVagas.GroupBy(static oferta => oferta.OfertaCurso?.CursoNome, StringComparer.Ordinal)
            .Where(static grupo => grupo.Count() > 1).Select(static grupo => grupo.Key)];
        return vagas.DistribuicaoVagas.ToDictionary(static oferta => oferta.OfertaCursoOrigemId, oferta => oferta.OfertaCurso switch
        {
            null => "Curso sem nome no edital",
            { } copia when repetidos.Contains(copia.CursoNome) => OfertaDeCursoCertameDto.DaCopia(oferta.OfertaCursoOrigemId, copia).Nome,
            { } copia => copia.CursoNome,
        });
    }
}
