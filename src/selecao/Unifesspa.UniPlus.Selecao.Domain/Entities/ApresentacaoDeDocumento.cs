namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// A apresentação de um documento exigido pela inscrição: a unidade lógica que a exigência conta,
/// com um ou mais arquivos — a frente e o verso, por exemplo. Liga-se à inscrição, à identidade da
/// exigência na configuração congelada da versão da inscrição e, quando a exigência se repete por
/// ocorrência de um grupo, à ocorrência. A exigência é guardada só pelo id: não há chave estrangeira
/// para a configuração viva (ADR-0070).
/// </summary>
public sealed class ApresentacaoDeDocumento : EntityBase, IDocumentoDaInscricao
{
    public Guid PreenchimentoId { get; private set; }

    public Guid? RecursoId { get; private set; }

    public Guid InscricaoId { get; private set; }

    /// <summary>O <c>DocumentoExigido.Id</c> da configuração congelada da versão da inscrição.</summary>
    public Guid ExigenciaId { get; private set; }

    /// <summary>O id da ocorrência do grupo repetível; nulo quando a exigência não se repete.</summary>
    public string? GrupoCodigo { get; private set; }

    public string? MembroId { get; private set; }

    /// <summary>O nome do documento como a exigência o chamava no envio: dá nome ao arquivo baixado sem reler a configuração.</summary>
    public string NomeDoDocumento { get; private set; } = string.Empty;

    public string TipoDocumentoCodigo { get; private set; } = string.Empty;

    private ApresentacaoDeDocumento() { }

    private ApresentacaoDeDocumento(Guid inscricaoId, Guid preenchimentoId, DocumentoExigido exigencia, string? grupoCodigo, string? membroId)
    {
        InscricaoId = inscricaoId;
        PreenchimentoId = preenchimentoId;
        ExigenciaId = exigencia.Id;
        GrupoCodigo = grupoCodigo;
        MembroId = membroId;
        NomeDoDocumento = exigencia.TipoDocumentoNome;
        TipoDocumentoCodigo = exigencia.TipoDocumentoCodigo;
    }

    public static Result<ApresentacaoDeDocumento> Criar(
        Guid inscricaoId, Guid preenchimentoId, DocumentoExigido exigencia, string? grupoCodigo, string? membroId)
    {
        ArgumentNullException.ThrowIfNull(exigencia);
        if ((grupoCodigo is null) != (membroId is null))
        {
            return Result<ApresentacaoDeDocumento>.Failure(new DomainError(
                DocumentoDaInscricaoErrorCodes.OcorrenciaInvalida, "Informe o grupo e a pessoa juntos."));
        }
        return Result<ApresentacaoDeDocumento>.Success(new ApresentacaoDeDocumento(inscricaoId, preenchimentoId, exigencia, grupoCodigo, membroId));
    }

    /// <summary>
    /// Passa o documento, com os arquivos que já tem, a outro preenchimento da mesma inscrição: há um só documento por
    /// exigência e pessoa.
    /// </summary>
    public void PassarAoPreenchimento(Guid preenchimentoId) => PreenchimentoId = preenchimentoId;

    /// <summary>O documento enviado no recurso: do formulário do recurso ou um que o parecer publicado não aceitou.</summary>
    /// <param name="recursoId">O identificador do recurso, que pode ainda não ter sido apresentado.</param>
    /// <param name="inscricaoId">A inscrição de quem recorre.</param>
    /// <param name="preenchimentoId">O preenchimento que reúne os documentos do recurso.</param>
    /// <param name="exigencia">A exigência do documento, na versão do edital de onde ela vem.</param>
    /// <param name="pessoa">O grupo e a pessoa da família, juntos; nula quando o documento é da própria pessoa candidata.</param>
    public static ApresentacaoDeDocumento DoRecurso(
        Guid recursoId, Guid inscricaoId, Guid preenchimentoId, DocumentoExigido exigencia, (string GrupoCodigo, string MembroId)? pessoa)
    {
        ArgumentNullException.ThrowIfNull(exigencia);

        return new ApresentacaoDeDocumento(inscricaoId, preenchimentoId, exigencia, pessoa?.GrupoCodigo, pessoa?.MembroId) { RecursoId = recursoId };
    }
}
