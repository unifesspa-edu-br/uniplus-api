namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>
/// Documento de recurso não faz parte da inscrição, nem o preenchimento que reúne os dele. O arquivo ligado a um documento não repete o recurso: quem diz que
/// ele é de recurso é o documento. O arquivo solto guarda a própria cópia.
/// </summary>
internal static class DocumentosForaDeRecurso
{
    public static IQueryable<PreenchimentoDoFormularioRecord> ForaDeRecurso(this IQueryable<PreenchimentoDoFormularioRecord> preenchimentos) =>
        preenchimentos.Where(static p => p.RecursoId == null);

    public static IQueryable<ApresentacaoDeDocumento> ForaDeRecurso(this IQueryable<ApresentacaoDeDocumento> documentos) =>
        documentos.Where(static d => d.RecursoId == null);

    public static IQueryable<ArquivoDaApresentacao> ForaDeRecurso(
        this IQueryable<ArquivoDaApresentacao> arquivos, IQueryable<ApresentacaoDeDocumento> documentos) =>
        arquivos.Where(a => a.RecursoId == null && !documentos.Any(d => d.Id == a.ApresentacaoId && d.RecursoId != null));
}
