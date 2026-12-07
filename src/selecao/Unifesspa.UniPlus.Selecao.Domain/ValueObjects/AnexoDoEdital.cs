namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Entities;

using Enums;

using Errors;

using Services;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Um anexo do edital, copiado por valor do documento confirmado (ADR-0061): o nome com que a
/// pessoa o recebe no download, o formato, o tamanho e o hash do arquivo. O documento confirmado é
/// imutável, e é o hash que o edital atesta.
/// </summary>
/// <remarks>
/// O <see cref="Id"/> é a identidade do anexo no edital: o anexo que a retificação herda sem mudança
/// mantém o seu, e o trocado ou renomeado ganha outro. O endereço no acervo inclui também o ato, então
/// cada versão publica o anexo no próprio endereço, e a versão anterior conserva o que divulgou.
/// </remarks>
/// <param name="Id">Identidade do anexo no edital, parte da chave no acervo público.</param>
/// <param name="DocumentoId">O documento a publicar confirmado que o anexo congela.</param>
/// <param name="NomeArquivo">Nome do arquivo no download, com a extensão do formato.</param>
/// <param name="Formato">Formato do arquivo.</param>
/// <param name="TamanhoBytes">Tamanho do arquivo confirmado.</param>
/// <param name="HashSha256">Hash SHA-256 do arquivo confirmado, em hexadecimal minúsculo.</param>
public sealed record AnexoDoEdital(
    Guid Id,
    Guid DocumentoId,
    string NomeArquivo,
    FormatoDeDocumento Formato,
    long TamanhoBytes,
    string HashSha256)
{
    /// <summary>Quantos anexos um edital pode levar.</summary>
    public const int QuantidadeMaxima = 20;

    /// <summary>Tamanho máximo do nome do anexo, com a extensão.</summary>
    public const int NomeArquivoMaxLength = NomeDeArquivoEnviado.TamanhoMaximo;

    public static DomainError FinalidadeIncompativel { get; } = new(
        AnexoDoEditalErrorCodes.FinalidadeIncompativel,
        "Somente um documento enviado como anexo do edital pode ser anexado ao edital.");

    private static DomainError DocumentoNaoConfirmado { get; } = new(
        AnexoDoEditalErrorCodes.NaoConfirmado,
        MensagensDoDocumentoAPublicar.NaoConfirmado);

    private static DomainError NomeInvalido { get; } = new(
        AnexoDoEditalErrorCodes.NomeInvalido,
        $"O nome do anexo é obrigatório, tem até {NomeArquivoMaxLength} caracteres com a extensão e não tem separador de caminho, caractere de controle nem {NomeDeArquivoEnviado.CaracteresProibidos}.");

    /// <summary>O tipo de mídia do arquivo no formato.</summary>
    public string TipoDeMidia => FormatosDeArquivo.TipoDeMidia(FormatosDeDocumento.ParaFormatoDeArquivo(Formato));

    public DocumentoDivulgado DivulgadoEm(string urlDownload) => new(
        PapelDoDocumentoDivulgado.Anexo, NomeArquivo, TipoDeMidia, TamanhoBytes, HashSha256, urlDownload);

    /// <summary>
    /// A recusa do nome para o documento, ou nula quando o nome é aceito: independe da finalidade e da confirmação dele, que
    /// <see cref="Criar"/> recusa primeiro. Sem documento, confere o que não depende da extensão do arquivo.
    /// </summary>
    public static DomainError? RecusaDoNome(DocumentoAPublicar? documento, string? nome) =>
        NomeDeArquivoEnviado.Normalizar(nome, documento?.Extensao ?? string.Empty) is null ? NomeInvalido : null;

    /// <summary>A recusa da quantidade, ou nula quando ela cabe no limite do edital.</summary>
    public static DomainError? RecusaDaQuantidade(int quantidade) =>
        quantidade > QuantidadeMaxima
            ? new DomainError(AnexoDoEditalErrorCodes.QuantidadeExcedida, $"O edital aceita no máximo {QuantidadeMaxima} anexos.")
            : null;

    /// <summary>As posições que repetem um documento de anexo anterior.</summary>
    internal static IEnumerable<int> PosicoesRepetidas(IReadOnlyList<Guid?> documentos)
    {
        ArgumentNullException.ThrowIfNull(documentos);
        HashSet<Guid> anteriores = [];
        for (int posicao = 0; posicao < documentos.Count; posicao++)
        {
            if (documentos[posicao] is { } documento && !anteriores.Add(documento))
            {
                yield return posicao;
            }
        }
    }

    /// <summary>
    /// A invariante dos dados do edital e da leitura do edital congelado: recusa identificador ou documento repetido e o anexo
    /// igual ao documento principal.
    /// </summary>
    public static DomainError? RecusaDaRepeticao(IReadOnlyList<AnexoDoEdital> anexos, Guid documentoEditalId)
    {
        ArgumentNullException.ThrowIfNull(anexos);
        bool repetido = anexos.Select(static a => a.Id).Distinct().Count() != anexos.Count
            || anexos.Any(a => a.DocumentoId == documentoEditalId)
            || PosicoesRepetidas([.. anexos.Select(static a => (Guid?)a.DocumentoId)]).Any();
        return repetido ? DocumentoRepetido : null;
    }

    /// <summary>A recusa quando o documento não pertence aos anexos disponíveis do processo.</summary>
    public static DomainError DocumentoNaoEncontrado { get; } = new(
        AnexoDoEditalErrorCodes.NaoEncontrado,
        "Um dos documentos da lista não é um anexo disponível deste processo. Escolha só anexos enviados a este processo.");

    /// <summary>A recusa quando um documento aparece mais de uma vez.</summary>
    public static DomainError DocumentoRepetido { get; } = new(
        AnexoDoEditalErrorCodes.Repetido,
        "O mesmo documento não pode constar duas vezes no edital, nem como anexo e como documento principal.");

    /// <summary>
    /// A cópia do documento sob o nome pedido; recusa o que ainda não foi confirmado e o nome que o
    /// download não aceitaria.
    /// </summary>
    public static Result<AnexoDoEdital> Criar(Guid id, DocumentoAPublicar documento, string? nome)
    {
        ArgumentNullException.ThrowIfNull(documento);

        string? nomeArquivo = NomeDeArquivoEnviado.Normalizar(nome, documento.Extensao);
        return documento switch
        {
            { Finalidade: not FinalidadeDoDocumento.AnexoDoEdital } => Result<AnexoDoEdital>.Failure(FinalidadeIncompativel),
            not { Situacao: StatusArquivoEnviado.Confirmado, HashSha256: not null, TamanhoBytes: not null } => Result<AnexoDoEdital>.Failure(DocumentoNaoConfirmado),
            { HashSha256: { } hash, TamanhoBytes: { } tamanho } when nomeArquivo is not null => Result<AnexoDoEdital>.Success(new AnexoDoEdital(id, documento.Id, nomeArquivo, documento.Formato, tamanho, hash)),
            _ => Result<AnexoDoEdital>.Failure(NomeInvalido),
        };
    }
}
