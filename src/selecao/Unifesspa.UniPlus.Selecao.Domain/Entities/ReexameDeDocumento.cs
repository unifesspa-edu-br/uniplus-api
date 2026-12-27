namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A conclusão da banca de análise documental sobre um documento reenviado numa versão do recurso. Não decide o recurso, não muda o
/// resultado da pessoa e não se altera nem se exclui.
/// </summary>
public sealed class ReexameDeDocumento : IForensicEntity
{
    public Guid Id { get; private init; }

    public Guid VersaoDoRecursoId { get; private init; }

    public Guid ExigenciaId { get; private init; }

    /// <summary>A pessoa da família; nula no documento da própria pessoa candidata sem grupo.</summary>
    public string? OcorrenciaId { get; private init; }

    public Guid BancaId { get; private init; }

    /// <summary>A designação pela qual quem concluiu está na banca.</summary>
    public Guid DesignacaoId { get; private init; }

    public string ConcluidoPorEmissor { get; private init; } = null!;

    public string ConcluidoPorContaId { get; private init; } = null!;

    public DateTimeOffset ConcluidoEm { get; private init; }

    /// <summary>O <see cref="ConteudoDoItemDoParecer"/> cifrado, com o identificador deste registro.</summary>
    public ConteudoCifradoDoParecer Conteudo { get; private init; } = null!;

    private ReexameDeDocumento() { }

    /// <param name="documento">O documento reenviado, que diz a versão, a exigência, a pessoa e a banca.</param>
    /// <param name="designacaoId">A designação de quem conclui.</param>
    /// <param name="quemConclui">A pessoa que conclui.</param>
    /// <param name="id">O identificador que o conteúdo cifrado carrega.</param>
    /// <param name="conteudo">A conclusão cifrada.</param>
    /// <param name="instante">O instante da conclusão.</param>
    public static ReexameDeDocumento Concluir(
        DocumentoReenviadoNoRecurso documento, Guid designacaoId, PessoaDaBanca quemConclui, Guid id, ConteudoCifradoDoParecer conteudo,
        DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(quemConclui);
        ArgumentNullException.ThrowIfNull(conteudo);
        ArgumentOutOfRangeException.ThrowIfEqual(designacaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(id, Guid.Empty);

        return Registrar(documento, designacaoId, quemConclui, instante, id, conteudo);
    }

    private static ReexameDeDocumento Registrar(DocumentoReenviadoNoRecurso documento, Guid designacaoId, PessoaDaBanca quemConclui,
        DateTimeOffset instante, Guid id, ConteudoCifradoDoParecer conteudo) => new()
        {
            Id = id,
            VersaoDoRecursoId = documento.VersaoDoRecursoId,
            ExigenciaId = documento.ExigenciaId,
            OcorrenciaId = documento.OcorrenciaId,
            BancaId = documento.BancaId,
            DesignacaoId = designacaoId,
            ConcluidoPorEmissor = quemConclui.Emissor,
            ConcluidoPorContaId = quemConclui.ContaId,
            ConcluidoEm = instante,
            Conteudo = conteudo,
        };
}
