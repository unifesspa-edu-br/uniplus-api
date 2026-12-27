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

using ValueObjects;

/// <summary>
/// Documento que o administrador envia para o processo publicar — o PDF do edital, o anexo do
/// edital, o documento de um ato avulso ou de um resultado. Fica no armazenamento privado por envio
/// direto do cliente (URL pré-assinada de PUT); a API nunca recebe os bytes. A exceção é o anexo do resultado,
/// que o próprio sistema gera e grava (<see cref="IniciarGerado"/>). Ligado à identidade do
/// processo por <see cref="ProcessoSeletivoId"/>, mas não é filho do agregado: tem ciclo de vida e
/// repositório próprios. Nasce <see cref="StatusArquivoEnviado.Pendente"/> (URL gerada) e só vira
/// dado de negócio ao ser <see cref="StatusArquivoEnviado.Confirmado"/>. O confirmado é imutável: um novo envio cria outro registro, com outra
/// chave, e nunca sobrescreve.
/// </summary>
/// <remarks>
/// O documento não sabe a que ele serve. Quem o referencia — o edital, o anexo, o ato — decide o
/// que exige dele (o PDF do edital, por exemplo, tem de ser <see cref="FormatoDeDocumento.Pdf"/>).
/// </remarks>
public sealed class DocumentoAPublicar : EntityBase, IArquivoEnviado
{
    /// <summary>Tamanho máximo do arquivo. Valor fixo — sem critério de aceite pedindo configurabilidade.</summary>
    public const long TamanhoMaximoBytes = 20 * 1024 * 1024;

    /// <summary>Tamanho máximo do nome do arquivo, com a extensão.</summary>
    public const int NomeArquivoMaxLength = NomeDeArquivoEnviado.TamanhoMaximo;

    /// <summary>
    /// A identidade do processo a que o documento serve. Antes da primeira publicação o processo não tem linha e esta é a
    /// identidade do rascunho, que a publicação mantém como a do processo; por isso não há chave estrangeira, e a
    /// aplicação confere que o rascunho ou o processo existe.
    /// </summary>
    public Guid ProcessoSeletivoId { get; private set; }

    /// <summary>
    /// Para que o documento foi enviado. Declarada no início do envio e imutável: é o que separa o
    /// PDF do edital do anexo que também é PDF.
    /// </summary>
    public FinalidadeDoDocumento Finalidade { get; private set; }

    /// <summary>
    /// A fase para cujos atos o documento foi enviado, declarada no início do envio e imutável; nula quando quem o enviou foi
    /// a unidade dona do processo. Só o documento de ato tem fase. A retificação do edital pode retirar do cronograma a fase
    /// que ainda não começou, e o documento guarda o identificador dela mesmo assim.
    /// </summary>
    public Guid? FaseId { get; private set; }

    /// <summary>O PDF gerado que a lista assinada devolve; nulo nas outras finalidades.</summary>
    public Guid? ArquivoGeradoId { get; private set; }

    public string NomeArquivo { get; private set; } = string.Empty;
    public FormatoDeDocumento Formato { get; private set; }
    public string ObjectKey { get; private set; } = string.Empty;
    public StatusArquivoEnviado Situacao { get; private set; }
    public DateTimeOffset ExpiraEm { get; private set; }
    public long? TamanhoBytes { get; private set; }
    public string? HashSha256 { get; private set; }
    public DateTimeOffset? ConfirmadoEm { get; private set; }
    public string? ETag { get; private set; }
    public MotivoDeRecusaDoArquivo? MotivoDaRecusa { get; private set; }
    public string? Mensagem => Situacao switch
    {
        StatusArquivoEnviado.EmVerificacao => MensagensDaVerificacaoDoArquivo.EmVerificacao,
        StatusArquivoEnviado.Recusado => MensagensDaVerificacaoDoArquivo.DaRecusa(MotivoDaRecusa, Formato.Codigo(), TamanhoMaximoBytes),
        StatusArquivoEnviado.ReenvioNecessario => MensagensDaVerificacaoDoArquivo.ReenvioNecessario,
        _ => null,
    };

    public ApresentacaoNoEdital? ApresentacaoNoEdital { get; private set; }

    public string NomeNoEdital => ApresentacaoNoEdital?.Nome ?? NomeArquivo;

    /// <summary>Guarda a posição e o nome conferido para o anexo do edital.</summary>
    public void DefinirApresentacaoNoEdital(int ordem, string? nome) =>
        ApresentacaoNoEdital = new ApresentacaoNoEdital(ordem, NomeDeArquivoEnviado.Normalizar(nome, Extensao)!);

    /// <summary>Chave definitiva gravada após a aprovação pelo verificador.</summary>
    public string? ObjectKeyConfirmado { get; private set; }

    /// <summary>Chave definitiva prevista para o arquivo. O arquivo gerado pelo sistema tem um caminho só dele, que nenhum envio alcança.</summary>
    public string ChaveDefinitivaPrevista => Finalidade == FinalidadeDoDocumento.AnexoDoResultado
        ? $"{CaminhoDosAnexosDoResultado.Prefixo}{ProcessoSeletivoId:D}/{Id:D}/confirmado.{Extensao}"
        : $"selecao/documentos-a-publicar/{ProcessoSeletivoId:D}/{Id:D}/confirmado.{Extensao}";

    public string? ChaveDefinitivaARemover => ObjectKeyConfirmado ?? (ETag is null ? null : ChaveDefinitivaPrevista);

    FormatoDeArquivo IArquivoEnviado.FormatoDoConteudo => FormatosDeDocumento.ParaFormatoDeArquivo(Formato);
    long IArquivoEnviado.TamanhoMaximoBytes => TamanhoMaximoBytes;

    /// <summary>A extensão do arquivo no formato, sem o ponto.</summary>
    public string Extensao => FormatosDeArquivo.Extensao(FormatosDeDocumento.ParaFormatoDeArquivo(Formato));

    /// <summary>O tipo de mídia do arquivo no formato.</summary>
    public string TipoDeMidia => FormatosDeArquivo.TipoDeMidia(FormatosDeDocumento.ParaFormatoDeArquivo(Formato));

    private DocumentoAPublicar() { }

    /// <summary>
    /// Cria o registro pendente que acompanha a URL de envio devolvida ao cliente (passo 1 do
    /// fluxo). A finalidade é obrigatória e define o formato aceito (<see cref="FinalidadesDeDocumento"/>).
    /// O formato vem do tipo de mídia declarado; o nome é o que a pessoa recebe no download,
    /// e a extensão é a do formato. As recusas do tipo de mídia e do nome acumulam. A
    /// <see cref="ObjectKey"/> é composta aqui a partir do <see cref="EntityBase.Id"/> gerado
    /// (Guid v7): a entidade é dona da convenção de caminho, e o chamador não decide o layout do
    /// armazenamento. <paramref name="ttl"/> é o mesmo prazo assinado na URL — serve só para
    /// registrar quando o pendente vencido passa a ser removido pela rotina periódica.
    /// </summary>
    public static Result<DocumentoAPublicar> IniciarPendente(
        Guid processoSeletivoId,
        FinalidadeDoDocumento? finalidade,
        string? nomeArquivo,
        string? tipoDeMidia,
        TimeProvider clock,
        TimeSpan ttl)
    {
        ArgumentNullException.ThrowIfNull(clock);
        FormatoDeDocumento? formato = FormatosDeDocumento.DoTipoDeMidia(tipoDeMidia);
        string? nome = NormalizarNome(nomeArquivo, formato);
        return CriarPendente(processoSeletivoId, finalidade, nome, formato, clock, ttl);
    }

    /// <summary>
    /// Cria o registro pendente do arquivo de um ato da fase, enviado pela unidade que a conduz. A finalidade é sempre a de
    /// documento de ato, e o tipo de mídia e o nome são conferidos como em <see cref="IniciarPendente"/>.
    /// </summary>
    public static Result<DocumentoAPublicar> IniciarPendenteDaFase(
        Guid processoSeletivoId,
        Guid faseId,
        string? nomeArquivo,
        string? tipoDeMidia,
        TimeProvider clock,
        TimeSpan ttl)
    {
        Result<DocumentoAPublicar> pendente = IniciarPendente(
            processoSeletivoId, FinalidadeDoDocumento.DocumentoDeAto, nomeArquivo, tipoDeMidia, clock, ttl);
        if (pendente.IsSuccess)
        {
            pendente.Value!.FaseId = faseId;
        }

        return pendente;
    }

    private static string? NormalizarNome(string? nome, FormatoDeDocumento? formato) =>
        NomeDeArquivoEnviado.Normalizar(nome, formato is { } f ? FormatosDeArquivo.Extensao(FormatosDeDocumento.ParaFormatoDeArquivo(f)) : string.Empty);

    private static Result<DocumentoAPublicar> CriarPendente(
        Guid processoId, FinalidadeDoDocumento? finalidade, string? nome, FormatoDeDocumento? formato, TimeProvider clock, TimeSpan ttl)
    {
        List<FieldError> erros = [.. new[] { RecusaDoFormato(formato), RecusaDaFinalidade(finalidade, formato), RecusaDoNome(nome) }.OfType<FieldError>()];
        return erros.Count > 0
            ? Result<DocumentoAPublicar>.ValidationFailure(erros)
            : Result<DocumentoAPublicar>.Success(Pendente(processoId, finalidade!.Value, nome!, formato!.Value, (clock.GetUtcNow() + ttl).TruncadoEmMicrossegundos()));
    }

    private static FieldError? RecusaDoFormato(FormatoDeDocumento? formato) => formato is not null
        ? null
        : new FieldError("tipoDeMidia", new DomainError(
            DocumentoAPublicarErrorCodes.TipoDeMidiaNaoAceito,
            $"O tipo de mídia deve ser {TiposDeMidiaDeArquivo.Pdf}, {TiposDeMidiaDeArquivo.Docx} ou {TiposDeMidiaDeArquivo.Odt}."));

    private static FieldError? RecusaDoNome(string? nome) => nome is not null
        ? null
        : new FieldError("nomeArquivo", new DomainError(
            DocumentoAPublicarErrorCodes.NomeArquivoInvalido,
            $"O nome do arquivo é obrigatório, tem até {NomeArquivoMaxLength} caracteres com a extensão e não tem separador de caminho, caractere de controle nem {NomeDeArquivoEnviado.CaracteresProibidos}."));

    private static FieldError? RecusaDaFinalidade(FinalidadeDoDocumento? finalidade, FormatoDeDocumento? formato)
    {
        if (finalidade is not { } declarada || !FinalidadesDeDocumento.AceitaNasRotasDeDocumentosAPublicar(declarada))
            return new FieldError("finalidade", new DomainError(DocumentoAPublicarErrorCodes.FinalidadeInvalida,
                "A finalidade do documento é obrigatória: edital, anexo do edital ou documento de ato."));
        return formato is { } formatoDeclarado && !FinalidadesDeDocumento.AceitaFormato(declarada, formatoDeclarado)
            ? new FieldError("tipoDeMidia", new DomainError(
                DocumentoAPublicarErrorCodes.FormatoNaoAceitoParaAFinalidade, MensagemDoFormatoRecusado(declarada)))
            : null;
    }

    private static string MensagemDoFormatoRecusado(FinalidadeDoDocumento finalidade) =>
        finalidade == FinalidadeDoDocumento.DocumentoDoEdital
            ? $"O documento do edital deve ser um PDF ({TiposDeMidiaDeArquivo.Pdf})."
            : "O formato do documento não é aceito para a finalidade declarada.";

    private static DocumentoAPublicar Pendente(
        Guid processoSeletivoId, FinalidadeDoDocumento finalidade, string nome, FormatoDeDocumento formato, DateTimeOffset expiraEm)
    {
        DocumentoAPublicar documento = new()
        {
            ProcessoSeletivoId = processoSeletivoId,
            Finalidade = finalidade,
            NomeArquivo = nome,
            Formato = formato,
            Situacao = StatusArquivoEnviado.Pendente,
            ExpiraEm = expiraEm,
        };
        documento.ObjectKey = $"selecao/documentos-a-publicar/{processoSeletivoId:D}/{documento.Id:D}.{documento.Extensao}";
        return documento;
    }

    /// <summary>
    /// Cria o registro de um arquivo do resultado que o próprio sistema gera, em PDF ou em planilha ODS. Como não há envio, a
    /// <see cref="ObjectKey"/> já é a chave definitiva, e o arquivo não passa pelo verificador.
    /// </summary>
    /// <param name="prazoAte">Até quando o arquivo pode ser gravado.</param>
    /// <exception cref="ArgumentException">Falta o processo, o formato não é gerado pelo sistema ou o nome não serve como nome de arquivo.</exception>
    public static DocumentoAPublicar IniciarGerado(Guid processoSeletivoId, string nomeArquivo, FormatoDeDocumento formato, DateTimeOffset prazoAte)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        if (formato is not (FormatoDeDocumento.Pdf or FormatoDeDocumento.Ods))
            throw new ArgumentOutOfRangeException(nameof(formato), formato, "O sistema só gera PDF e planilha ODS.");
        string nome = NormalizarNome(nomeArquivo, formato)
            ?? throw new ArgumentException("O nome não serve como nome de arquivo.", nameof(nomeArquivo));
        DocumentoAPublicar documento = Pendente(
            processoSeletivoId, FinalidadeDoDocumento.AnexoDoResultado, nome, formato, prazoAte.TruncadoEmMicrossegundos());
        documento.ObjectKey = documento.ChaveDefinitivaPrevista;
        return documento;
    }

    /// <summary>Confirma o arquivo do resultado depois de gravado no armazenamento, com o tamanho e o SHA-256 calculados pelo sistema.</summary>
    /// <exception cref="InvalidOperationException">O documento foi enviado por uma pessoa ou já está confirmado.</exception>
    public void RegistrarGerado(long tamanhoBytes, string hashSha256, DateTimeOffset geradoEm)
    {
        if (Finalidade != FinalidadeDoDocumento.AnexoDoResultado || Situacao != StatusArquivoEnviado.Pendente)
            throw new InvalidOperationException("Só o anexo do resultado ainda pendente é confirmado sem verificação.");
        DadosDoArquivoVerificado.ConferirTamanhoEHash(tamanhoBytes, TamanhoMaximoBytes, hashSha256);
        Confirmar(tamanhoBytes, hashSha256, geradoEm, ChaveDefinitivaPrevista);
    }

    /// <summary>
    /// Cria o registro pendente do PDF gerado que vai voltar assinado, com o nome do gerado. O envio segue o dos demais documentos,
    /// e o arquivo só vale depois de verificado.
    /// </summary>
    /// <exception cref="ArgumentException">O arquivo informado não é um PDF do resultado já gravado pelo sistema.</exception>
    public static DocumentoAPublicar IniciarAssinado(DocumentoAPublicar gerado, TimeProvider clock, TimeSpan ttl)
    {
        ArgumentNullException.ThrowIfNull(gerado);
        ArgumentNullException.ThrowIfNull(clock);
        if (gerado is not { Finalidade: FinalidadeDoDocumento.AnexoDoResultado, Formato: FormatoDeDocumento.Pdf, Situacao: StatusArquivoEnviado.Confirmado })
            throw new ArgumentException("Só o PDF do resultado já gravado pelo sistema recebe assinatura.", nameof(gerado));
        DocumentoAPublicar assinado = Pendente(
            gerado.ProcessoSeletivoId, FinalidadeDoDocumento.ListaAssinada, gerado.NomeArquivo, FormatoDeDocumento.Pdf,
            (clock.GetUtcNow() + ttl).TruncadoEmMicrossegundos());
        assinado.ArquivoGeradoId = gerado.Id;
        return assinado;
    }

    /// <summary>Se este registro é a devolução assinada daquele PDF gerado, no mesmo processo.</summary>
    public bool EhAssinadoDe(DocumentoAPublicar gerado)
    {
        ArgumentNullException.ThrowIfNull(gerado);
        return ArquivoGeradoId == gerado.Id && ProcessoSeletivoId == gerado.ProcessoSeletivoId;
    }

    public Result EnviarParaVerificacao(string? etag)
    {
        string? normalizado = ETagDoArmazenamento.Normalizar(etag);
        List<FieldError> erros = [];
        if (normalizado is null) erros.Add(ETagDoArmazenamento.Recusa(etag));
        if (Situacao != StatusArquivoEnviado.Pendente) erros.Add(new(null, StatusInvalidoParaConfirmacao));
        if (erros.Count > 0) return Result.ValidationFailure(erros);
        ETag = normalizado;
        Situacao = StatusArquivoEnviado.EmVerificacao;
        return Result.Success();
    }

    /// <summary>
    /// Confirma o arquivo aprovado pela verificação. A lista assinada só se confirma quando foi comparada com o PDF gerado; sem a
    /// comparação, o arquivo tem de ser enviado de novo.
    /// </summary>
    /// <returns>Falso, sem mudar nada, quando o documento já não está em verificação.</returns>
    public bool RegistrarVerificado(
        long tamanhoBytes, string hashSha256, DateTimeOffset confirmadoEm, string chaveDefinitiva, bool comparadoComOGerado = false)
    {
        if (Situacao != StatusArquivoEnviado.EmVerificacao) return false;
        if (Finalidade == FinalidadeDoDocumento.ListaAssinada && !comparadoComOGerado) return RegistrarReenvioNecessario();
        DadosDoArquivoVerificado.Conferir(tamanhoBytes, TamanhoMaximoBytes, hashSha256, chaveDefinitiva, ChaveDefinitivaPrevista);
        Confirmar(tamanhoBytes, hashSha256, confirmadoEm, chaveDefinitiva);
        return true;
    }

    private void Confirmar(long tamanhoBytes, string hashSha256, DateTimeOffset confirmadoEm, string chaveDefinitiva)
    {
        TamanhoBytes = tamanhoBytes;
        HashSha256 = hashSha256;
        ConfirmadoEm = confirmadoEm.TruncadoEmMicrossegundos();
        ObjectKeyConfirmado = chaveDefinitiva;
        Situacao = StatusArquivoEnviado.Confirmado;
    }

    public bool RegistrarRecusa(MotivoDeRecusaDoArquivo motivo)
    {
        if (Situacao != StatusArquivoEnviado.EmVerificacao || !Enum.IsDefined(motivo)) return false;
        MotivoDaRecusa = motivo;
        Situacao = StatusArquivoEnviado.Recusado;
        return true;
    }

    public bool RegistrarReenvioNecessario()
    {
        if (Situacao != StatusArquivoEnviado.EmVerificacao) return false;
        Situacao = StatusArquivoEnviado.ReenvioNecessario;
        return true;
    }

    private static DomainError StatusInvalidoParaConfirmacao { get; } = new(
        DocumentoAPublicarErrorCodes.StatusInvalidoParaConfirmacao, "Somente um documento pendente pode ser confirmado.");

}
