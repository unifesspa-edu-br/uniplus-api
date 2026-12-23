namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

internal static class AceitesDoPreenchimento
{
    public static List<AceiteDeTermo> Ler(LinhasDaInscricao linhas)
    {
        Dictionary<Guid, string> formularios = linhas.Preenchimentos.ToDictionary(static p => p.Id, static p => p.FormularioCodigo!);
        return [.. linhas.Aceites.Select(a => (Aceite: a, Formulario: formularios[a.PreenchimentoId]))
            .OrderBy(static a => a.Formulario, StringComparer.Ordinal).ThenBy(static a => a.Aceite.Ordem)
            .Select(static a => new AceiteDeTermo(a.Formulario, a.Aceite.TermoCodigo, a.Aceite.VersaoId, a.Aceite.HashVersao))];
    }

    public static IEnumerable<AceiteDaInscricaoRecord> Gravar(ConteudoParaGravar conteudo, IReadOnlyList<PreenchimentoDoFormularioRecord> preenchimentos)
    {
        foreach (IGrouping<string, AceiteDeTermo> grupo in conteudo.Formulario.Preenchimento.Aceites.GroupBy(static a => a.FormularioCodigo, StringComparer.Ordinal))
        {
            foreach (AceiteDaInscricaoRecord registro in GravarDoFormulario(conteudo.InscricaoId, preenchimentos, grupo))
            {
                yield return registro;
            }
        }
    }

    private static IEnumerable<AceiteDaInscricaoRecord> GravarDoFormulario(
        Guid inscricaoId, IReadOnlyList<PreenchimentoDoFormularioRecord> preenchimentos, IGrouping<string, AceiteDeTermo> grupo)
    {
        PreenchimentoDoFormularioRecord preenchimento = preenchimentos.FirstOrDefault(p => p.FormularioCodigo == grupo.Key && p.InscricaoId == inscricaoId)
            ?? throw new InvalidOperationException("O formulário do aceite não tem preenchimento na inscrição.");
        foreach ((AceiteDeTermo aceite, int ordem) in grupo.Select(static (a, i) => (a, i)))
        {
            yield return CriarRegistro(inscricaoId, preenchimento.Id, aceite, ordem);
        }
    }

    private static AceiteDaInscricaoRecord CriarRegistro(Guid inscricaoId, Guid preenchimentoId, AceiteDeTermo aceite, int ordem) => new()
    {
        Id = Guid.CreateVersion7(),
        InscricaoId = inscricaoId,
        PreenchimentoId = preenchimentoId,
        Ordem = ordem,
        TermoCodigo = aceite.Codigo,
        VersaoId = aceite.VersaoId,
        HashVersao = aceite.HashVersao,
    };
}
