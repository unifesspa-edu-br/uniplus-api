namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Enums;

using Errors;

using Interfaces;

using Services;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O modelo de documento que uma exigência oferece ao candidato — a autodeclaração ou a declaração
/// de pertencimento que ele baixa, preenche, assina e devolve (UNI-REQ-0016). Arquivo editável
/// (DOCX ou ODT) guardado no MinIO por envio direto do cliente (URL pré-assinada
/// de PUT); a API nunca recebe os bytes. Ligado à identidade do rascunho ou do processo por
/// <see cref="ProcessoSeletivoId"/>, mas não é filho do agregado: nasce
/// <see cref="StatusArquivoEnviado.Pendente"/> e só vira dado de negócio ao ser
/// <see cref="StatusArquivoEnviado.Confirmado"/> — conteúdo lido, validado e hasheado no servidor.
/// O confirmado é imutável; um novo envio cria outro registro.
/// </summary>
public sealed class ModeloDeDocumento : EntityBase, IArquivoConferidoPelaApi
{
    /// <summary>Tamanho máximo do arquivo do modelo.</summary>
    public const long TamanhoMaximoBytes = 10 * 1024 * 1024;

    /// <summary>Tamanho máximo do nome do arquivo, com a extensão.</summary>
    public const int NomeArquivoMaxLength = NomeDeArquivoEnviado.TamanhoMaximo;

    /// <summary>
    /// A identidade do processo que oferece o modelo. Antes da primeira publicação é a identidade do rascunho,
    /// que a publicação mantém como a do processo; não há chave estrangeira, e a aplicação confere o dono.
    /// </summary>
    public Guid ProcessoSeletivoId { get; private set; }
    public string NomeArquivo { get; private set; } = string.Empty;
    public FormatoDeDocumento Formato { get; private set; }
    public string ObjectKey { get; private set; } = string.Empty;
    public StatusArquivoEnviado Situacao { get; private set; }
    public DateTimeOffset ExpiraEm { get; private set; }
    public long? TamanhoBytes { get; private set; }
    public string? HashSha256 { get; private set; }
    public DateTimeOffset? ConfirmadoEm { get; private set; }

    /// <summary>
    /// Chave da cópia gravada, registrada só na confirmação — nunca alvo de URL pré-assinada de PUT.
    /// A cópia do conteúdo validado para ela é o que torna o modelo confirmado imutável de dado: a
    /// chave de envio segue sobrescrevível até o TTL da URL expirar.
    /// </summary>
    public string? ObjectKeyConfirmado { get; private set; }

    /// <summary>
    /// Onde a cópia gravada na confirmação fica no armazenamento, calculada desde o modelo pendente: a
    /// confirmação a registra em <see cref="ObjectKeyConfirmado"/> e a remoção a usa também enquanto o
    /// modelo está pendente, porque a cópia pode já existir no armazenamento sem que a confirmação
    /// tenha chegado ao banco.
    /// </summary>
    public string ChaveDaCopiaGravada => $"selecao/modelos-de-documento/{ProcessoSeletivoId:D}/{Id:D}/confirmado.{Extensao}";

    /// <summary>A recusa do arquivo maior que <see cref="TamanhoMaximoBytes"/>.</summary>
    public static DomainError TamanhoExcedido { get; } = new(
        ModeloDeDocumentoErrorCodes.TamanhoExcedido,
        $"O modelo excede o tamanho máximo permitido de {TamanhoMaximoBytes / (1024 * 1024)} MB.");

    /// <summary>A extensão do arquivo no formato, sem o ponto.</summary>
    public string Extensao => FormatosDeArquivo.Extensao(FormatosDeDocumento.ParaFormatoDeArquivo(Formato));

    /// <summary>O content-type do arquivo no formato.</summary>
    public string ContentType => FormatosDeArquivo.TipoDeMidia(FormatosDeDocumento.ParaFormatoDeArquivo(Formato));

    string IArquivoEnviado.TipoDeMidia => ContentType;
    string? IArquivoEnviado.ETag => null;
    string IArquivoEnviado.ChaveDefinitivaPrevista => ChaveDaCopiaGravada;
    FormatoDeArquivo IArquivoEnviado.FormatoDoConteudo => FormatosDeDocumento.ParaFormatoDeArquivo(Formato);
    long IArquivoEnviado.TamanhoMaximoBytes => TamanhoMaximoBytes;

    private ModeloDeDocumento() { }

    /// <summary>
    /// Cria o registro pendente que acompanha a URL de envio. O formato vem do token do contrato
    /// (<c>DOCX</c> ou <c>ODT</c>); o nome é o que o candidato recebe no download, e a extensão é
    /// a do formato. As recusas do formato e do nome acumulam.
    /// </summary>
    public static Result<ModeloDeDocumento> IniciarPendente(
        Guid processoSeletivoId, string? nomeArquivo, string? formato, TimeProvider clock, TimeSpan ttl)
    {
        ArgumentNullException.ThrowIfNull(clock);

        FormatoDeDocumento? formatoDoModelo = FormatoDoToken(formato);
        string? nome = NomeDeArquivoEnviado.Normalizar(
            nomeArquivo, formatoDoModelo is { } f ? FormatosDeArquivo.Extensao(FormatosDeDocumento.ParaFormatoDeArquivo(f)) : string.Empty);
        List<FieldError> erros = [.. RecusasDoModelo(formatoDoModelo, nome)];

        return erros.Count > 0
            ? Result<ModeloDeDocumento>.ValidationFailure(erros)
            : Result<ModeloDeDocumento>.Success(
                Pendente(processoSeletivoId, nome!, formatoDoModelo!.Value, (clock.GetUtcNow() + ttl).TruncadoEmMicrossegundos()));
    }

    private static IEnumerable<FieldError> RecusasDoModelo(FormatoDeDocumento? formato, string? nome)
    {
        if (formato is null)
        {
            yield return new FieldError("formato", new DomainError(
                ModeloDeDocumentoErrorCodes.FormatoNaoEditavel,
                "O modelo é um documento editável: DOCX ou ODT. PDF e imagem não são editáveis."));
        }

        if (nome is null)
        {
            yield return new FieldError("nomeArquivo", new DomainError(
                ModeloDeDocumentoErrorCodes.NomeArquivoInvalido,
                $"O nome do arquivo é obrigatório, tem até {NomeArquivoMaxLength} caracteres com a extensão e não tem separador de caminho, caractere de controle nem {NomeDeArquivoEnviado.CaracteresProibidos}."));
        }
    }

    private static ModeloDeDocumento Pendente(Guid processoSeletivoId, string nome, FormatoDeDocumento formato, DateTimeOffset expiraEm)
    {
        ModeloDeDocumento modelo = new()
        {
            ProcessoSeletivoId = processoSeletivoId,
            NomeArquivo = nome,
            Formato = formato,
            Situacao = StatusArquivoEnviado.Pendente,
            ExpiraEm = expiraEm,
        };
        modelo.ObjectKey = $"selecao/modelos-de-documento/{processoSeletivoId:D}/{modelo.Id:D}.{modelo.Extensao}";
        return modelo;
    }

    /// <summary>
    /// Finaliza o modelo como confirmado e imutável e registra a chave da cópia gravada. Só a partir do
    /// pendente; a validação do conteúdo (<see cref="ValidarConteudo"/>) já passou. Quem chama
    /// ainda copia o conteúdo para <see cref="ObjectKeyConfirmado"/> no storage.
    /// </summary>
    public Result Confirmar(long tamanhoBytes, string hashSha256, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentException.ThrowIfNullOrWhiteSpace(hashSha256);

        if (Situacao != StatusArquivoEnviado.Pendente)
        {
            return Result.Failure(StatusInvalidoParaConfirmacao);
        }

        TamanhoBytes = tamanhoBytes;
        HashSha256 = hashSha256;
        Situacao = StatusArquivoEnviado.Confirmado;
        ConfirmadoEm = clock.GetUtcNow();
        ObjectKeyConfirmado = ChaveDaCopiaGravada;
        return Result.Success();
    }

    /// <summary>
    /// Valida o conteúdo lido na confirmação contra o formato declarado no início. O content-type
    /// que o objeto declara é só uma triagem — o cliente o escolhe no envio —; o que decide é a
    /// estrutura do pacote (a conferência compartilhada). O pacote com macro é recusado:
    /// o modelo vai a público com a chancela da instituição. Regra pura, sem I/O.
    /// </summary>
    public Result ValidarConteudo(long tamanhoBytes, string contentType, byte[] conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);

        if (tamanhoBytes > TamanhoMaximoBytes)
        {
            return Result.Failure(TamanhoExcedido);
        }

        return string.Equals(contentType, ContentType, StringComparison.OrdinalIgnoreCase)
            ? ResultadoDoPacote(conteudo)
            : ConteudoDiverge();
    }

    private Result ResultadoDoPacote(byte[] conteudo) => ConteudoDoArquivo.Conferir(FormatosDeDocumento.ParaFormatoDeArquivo(Formato), conteudo) switch
    {
        VeredictoDoConteudo.Valido => Result.Success(),
        VeredictoDoConteudo.ContemMacro => ComMacro(),
        _ => ConteudoDiverge(),
    };

    /// <summary>O formato do token do contrato; nulo quando não é editável (DOCX ou ODT).</summary>
    public static FormatoDeDocumento? FormatoDoToken(string? token) =>
        CatalogoDe<FormatoDeDocumento>.TentarObter(token, out FormatoDeDocumento formato)
        && formato is FormatoDeDocumento.Docx or FormatoDeDocumento.Odt ? formato : null;

    /// <summary>O código do formato no contrato.</summary>
    public static string TokenDe(FormatoDeDocumento formato) => formato is FormatoDeDocumento.Docx or FormatoDeDocumento.Odt
        ? formato.Codigo()
        : throw new ArgumentOutOfRangeException(nameof(formato), formato, "Formato de modelo inválido.");

    private static DomainError StatusInvalidoParaConfirmacao { get; } = new(
        ModeloDeDocumentoErrorCodes.StatusInvalidoParaConfirmacao, "Somente um modelo pendente pode ser confirmado.");

    private Result ConteudoDiverge() => Result.Failure(new DomainError(
        ModeloDeDocumentoErrorCodes.ConteudoDivergeDoFormato,
        $"O conteúdo do arquivo não é um documento de texto {TokenDe(Formato)}."));

    private static Result ComMacro() => Result.Failure(new DomainError(
        ModeloDeDocumentoErrorCodes.ContemMacro, "O modelo não pode conter macro: ele é distribuído ao candidato."));
}
