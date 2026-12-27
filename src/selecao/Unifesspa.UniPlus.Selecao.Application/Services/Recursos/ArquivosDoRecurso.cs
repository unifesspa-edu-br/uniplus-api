namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os documentos de um recurso e os arquivos deles. O arquivo retirado não tem mais documento, mas guarda a exigência de que veio.</summary>
public sealed class ArquivosDoRecurso(IReadOnlyList<ApresentacaoDeDocumento> documentos, IReadOnlyList<ArquivoDaApresentacao> arquivos)
{
    public ArquivoDaApresentacao? Obter(Guid arquivoId) => arquivos.SingleOrDefault(arquivo => arquivo.Id == arquivoId);

    public ApresentacaoDeDocumento? DocumentoDaExigencia(Guid exigenciaId, string? membroId) =>
        documentos.SingleOrDefault(documento => documento.ExigenciaId == exigenciaId && string.Equals(documento.MembroId, membroId, StringComparison.Ordinal));

    /// <summary>O documento do arquivo; nulo quando o arquivo foi retirado.</summary>
    public ApresentacaoDeDocumento? DocumentoDe(ArquivoDaApresentacao arquivo)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        return documentos.SingleOrDefault(documento => documento.Id == arquivo.ApresentacaoId);
    }

    public Guid ExigenciaDe(ArquivoDaApresentacao arquivo)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        return DocumentoDe(arquivo)?.ExigenciaId
            ?? arquivo.ExigenciaId
            ?? throw new InvalidOperationException($"O arquivo {arquivo.Id} do recurso não tem documento nem exigência.");
    }

    /// <summary>A pessoa da família a que o arquivo responde; nula quando o documento é da própria pessoa candidata.</summary>
    public string? MembroDe(ArquivoDaApresentacao arquivo)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        ApresentacaoDeDocumento? documento = DocumentoDe(arquivo);

        return documento is null ? arquivo.MembroId : documento.MembroId;
    }

    public bool TemArquivo(ApresentacaoDeDocumento documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        return arquivos.Any(arquivo => arquivo.ApresentacaoId == documento.Id);
    }

    /// <summary>"Arquivo N": a posição entre os confirmados da mesma exigência, por ordem de confirmação.</summary>
    public string RotuloDe(ArquivoDaApresentacao arquivo)
    {
        ArgumentNullException.ThrowIfNull(arquivo);
        (Guid, string?) documento = (ExigenciaDe(arquivo), MembroDe(arquivo));

        return ArquivosDaInscricao.Numerar(Confirmados().Where(outro => (ExigenciaDe(outro), MembroDe(outro)) == documento))
            .Single(item => item.Arquivo.Id == arquivo.Id).Rotulo;
    }

    /// <summary>Os arquivos confirmados, inclusive os retirados que continuam guardados, por ordem de confirmação.</summary>
    public IEnumerable<ArquivoDaApresentacao> Confirmados() => arquivos
        .Where(static arquivo => arquivo.Situacao != SituacaoDoArquivoDoCandidato.Pendente)
        .OrderBy(static arquivo => arquivo.ConfirmadoEm).ThenBy(static arquivo => arquivo.Id);

    /// <summary>
    /// Os documentos que entram na versão enviada agora: todo arquivo confirmado e não retirado, qualquer que seja o resultado da
    /// verificação. Só se confirma arquivo dentro do prazo.
    /// </summary>
    public IReadOnlyList<DocumentoNoRecurso> ParaAVersao() =>
    [
        .. from arquivo in Confirmados()
           let documento = DocumentoDe(arquivo)
           where documento is not null
           select new DocumentoNoRecurso(arquivo.Id, documento.ExigenciaId, documento.MembroId, documento.NomeDoDocumento, arquivo.HashSha256),
    ];

    /// <summary>
    /// A exigência e a pessoa de cada arquivo confirmado que não foi recusado: é o que conta como documento anexado. A recusa que
    /// a verificação der depois do envio não derruba o recurso.
    /// </summary>
    internal IReadOnlySet<(Guid ExigenciaId, string? MembroId)> Anexados() => Confirmados()
        .Where(static arquivo => arquivo.Situacao is SituacaoDoArquivoDoCandidato.EmVerificacao or SituacaoDoArquivoDoCandidato.Verificado)
        .Select(arquivo => (ExigenciaDe(arquivo), MembroDe(arquivo)))
        .ToHashSet();

    /// <summary>Marca como apresentados os arquivos que a versão inclui.</summary>
    public void RegistrarApresentacao(VersaoDoRecurso versao)
    {
        ArgumentNullException.ThrowIfNull(versao);
        foreach (DocumentoNoRecurso documento in versao.Conteudo.Documentos)
        {
            ObterDaVersao(documento).ApresentarNoRecurso(versao.ApresentadaEm);
        }
    }

    /// <exception cref="InvalidOperationException">O arquivo da versão não está guardado, o que o banco impede.</exception>
    public ArquivoDaApresentacao ObterDaVersao(DocumentoNoRecurso documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        return Obter(documento.ArquivoId)
            ?? throw new InvalidOperationException($"O arquivo {documento.ArquivoId} consta de uma versão do recurso e não está guardado.");
    }
}
