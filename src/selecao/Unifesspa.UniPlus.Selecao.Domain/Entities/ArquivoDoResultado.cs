namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um dos arquivos de um documento do resultado. Nunca é alterado.</summary>
public sealed class ArquivoDoResultado : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid DocumentoDoResultadoId { get; private init; }
    public AnexoDoResultado Anexo { get; private init; }

    public FormatoDeDocumento Formato { get; private init; }

    /// <summary>A posição do arquivo entre os do mesmo anexo e formato, a partir de 1.</summary>
    public int Parte { get; private init; }

    public int TotalDePartes { get; private init; }

    /// <summary>O registro do arquivo no armazenamento, com o nome, o tamanho e o SHA-256.</summary>
    public Guid DocumentoAPublicarId { get; private init; }

    /// <summary>As inscrições que aparecem no arquivo, para registrar de quem são os dados lidos quando alguém o abre.</summary>
    public IReadOnlyList<Guid> InscricaoIds { get; private init; } = [];

    // Construtor de materialização do EF Core.
    private ArquivoDoResultado()
    {
    }

    /// <remarks>Quem registra é <see cref="DocumentoDoResultado.Concluir"/>, que confere as partes de cada anexo.</remarks>
    /// <exception cref="ArgumentException">O arquivo não é um anexo do resultado já gravado, ou é de outro processo.</exception>
    public static ArquivoDoResultado Registrar(DocumentoDoResultado documento, ArquivoGerado arquivo)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(arquivo);
        if (arquivo.Documento is not { Finalidade: FinalidadeDoDocumento.AnexoDoResultado, Situacao: StatusArquivoEnviado.Confirmado })
            throw new ArgumentException("O arquivo precisa ser um anexo do resultado já gravado.", nameof(arquivo));
        if (arquivo.Documento.ProcessoSeletivoId != documento.ProcessoSeletivoId)
            throw new ArgumentException("O arquivo é de outro processo seletivo.", nameof(arquivo));
        return new(documento, arquivo);
    }

    private ArquivoDoResultado(DocumentoDoResultado documento, ArquivoGerado arquivo)
    {
        DocumentoDoResultadoId = documento.Id;
        (Anexo, Parte, TotalDePartes) = (arquivo.Anexo, arquivo.Parte, arquivo.Total);
        Formato = arquivo.Documento.Formato;
        DocumentoAPublicarId = arquivo.Documento.Id;
        InscricaoIds = [.. arquivo.Inscricoes];
    }
}
