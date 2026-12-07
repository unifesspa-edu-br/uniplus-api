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
/// Documento que o administrador envia para o processo publicar — o PDF do edital, o anexo do
/// edital, o documento de um ato avulso ou de um resultado. Fica no armazenamento privado por envio
/// direto do cliente (URL pré-assinada de PUT); a API nunca recebe os bytes. Ligado à identidade do
/// processo por <see cref="ProcessoSeletivoId"/>, mas não é filho do agregado: tem ciclo de vida e
/// repositório próprios. Nasce <see cref="StatusArquivoEnviado.Pendente"/> (URL gerada) e só vira
/// dado de negócio ao ser <see cref="StatusArquivoEnviado.Confirmado"/> (conteúdo lido, validado e
/// hasheado no servidor). O confirmado é imutável: um novo envio cria outro registro, com outra
/// chave, e nunca sobrescreve.
/// </summary>
/// <remarks>
/// O documento não sabe a que ele serve. Quem o referencia — o edital, o anexo, o ato — decide o
/// que exige dele (o PDF do edital, por exemplo, tem de ser <see cref="FormatoDeDocumento.Pdf"/>).
/// </remarks>
public sealed class DocumentoAPublicar : EntityBase, IArquivoConferidoPelaApi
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

    /// <summary>
    /// Chave da cópia gravada, só na confirmação — <see langword="null"/> enquanto pendente. Nunca é
    /// alvo de URL pré-assinada de PUT (essas só apontam para <see cref="ObjectKey"/>): a cópia do
    /// conteúdo já validado para esta chave, feita no mesmo passo de <see cref="Confirmar"/>, é o
    /// que torna o documento confirmado imutável de dado — sem ela, o titular da URL de envio
    /// poderia sobrescrever o conteúdo até o TTL expirar, mesmo com o registro já confirmado.
    /// </summary>
    public string? ObjectKeyConfirmado { get; private set; }

    /// <summary>A recusa do arquivo maior que <see cref="TamanhoMaximoBytes"/>.</summary>
    public static DomainError TamanhoExcedido { get; } = new(
        DocumentoAPublicarErrorCodes.TamanhoExcedido,
        $"O documento excede o tamanho máximo permitido de {TamanhoMaximoBytes / (1024 * 1024)} MB.");

    /// <summary>A recusa do arquivo sem nenhum byte.</summary>
    public static DomainError ArquivoVazio { get; } = new(
        DocumentoAPublicarErrorCodes.ArquivoVazio, "O arquivo enviado está vazio.");

    /// <summary>
    /// Onde a cópia do arquivo gravada na confirmação fica no armazenamento, calculada desde o documento pendente: a confirmação a grava em
    /// <see cref="ObjectKeyConfirmado"/> e a remoção a usa também enquanto o documento está pendente, porque a cópia pode já
    /// existir no armazenamento sem que a confirmação tenha chegado ao banco.
    /// </summary>
    public string ChaveDaCopiaGravada => $"selecao/documentos-a-publicar/{ProcessoSeletivoId:D}/{Id:D}/confirmado.{Extensao}";

    string IArquivoEnviado.ChaveDefinitivaPrevista => ChaveDaCopiaGravada;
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
        if (finalidade is not { } declarada || !FinalidadesDeDocumento.Conhecida(declarada))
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
    /// Finaliza o documento como confirmado e imutável (passo 3 do fluxo) e determina a
    /// <see cref="ObjectKeyConfirmado"/>, a chave da cópia gravada. Só a partir de <see cref="StatusArquivoEnviado.Pendente"/>;
    /// a validação do conteúdo (<see cref="ValidarConteudo"/>) já passou. Quem chama ainda copia o
    /// conteúdo validado para a chave da cópia gravada no armazenamento — este método só decide o estado e o
    /// nome da chave, sem I/O.
    /// </summary>
    public Result Confirmar(long tamanhoBytes, string hashSha256, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentException.ThrowIfNullOrWhiteSpace(hashSha256);

        if (Situacao != StatusArquivoEnviado.Pendente) return Result.Failure(StatusInvalidoParaConfirmacao);
        ConfirmarPendente(tamanhoBytes, hashSha256, clock.GetUtcNow());
        return Result.Success();
    }

    private void ConfirmarPendente(long tamanhoBytes, string hashSha256, DateTimeOffset confirmadoEm)
    {
        TamanhoBytes = tamanhoBytes;
        HashSha256 = hashSha256;
        Situacao = StatusArquivoEnviado.Confirmado;
        ConfirmadoEm = confirmadoEm;
        ObjectKeyConfirmado = ChaveDaCopiaGravada;
    }

    public Result EnviarParaVerificacao(string? etag)
    {
        string? normalizado = ETagDoArmazenamento.Normalizar(etag);
        List<FieldError> erros = [];
        if (normalizado is null) erros.Add(new("etag", new(CodigosDeValidacao.Formato, "Informe um ETag válido com até 200 caracteres.")));
        if (Situacao != StatusArquivoEnviado.Pendente) erros.Add(new(null, StatusInvalidoParaConfirmacao));
        if (erros.Count > 0) return Result.ValidationFailure(erros);
        ETag = normalizado;
        Situacao = StatusArquivoEnviado.EmVerificacao;
        return Result.Success();
    }

    public bool RegistrarVerificado(long tamanhoBytes, string hashSha256, DateTimeOffset confirmadoEm, string chaveDefinitiva)
    {
        if (Situacao != StatusArquivoEnviado.EmVerificacao) return false;
        DadosDoArquivoVerificado.Conferir(tamanhoBytes, TamanhoMaximoBytes, hashSha256, chaveDefinitiva, ChaveDaCopiaGravada);
        TamanhoBytes = tamanhoBytes;
        HashSha256 = hashSha256;
        ConfirmadoEm = confirmadoEm.TruncadoEmMicrossegundos();
        ObjectKeyConfirmado = chaveDefinitiva;
        Situacao = StatusArquivoEnviado.Confirmado;
        return true;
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

    /// <summary>
    /// Valida o conteúdo lido na confirmação contra o formato declarado no início: tamanho, tipo de
    /// mídia que o objeto declara e estrutura. O tipo de mídia que o objeto declara é só uma
    /// triagem — o cliente o escolhe no envio —; o que decide é o conteúdo: a assinatura
    /// a assinatura no PDF e a estrutura do pacote no DOCX e no ODT
    /// (a conferência compartilhada). O pacote com macro é recusado: o documento vai a
    /// público com a chancela da instituição. Regra pura, sem I/O.
    /// </summary>
    public Result ValidarConteudo(long tamanhoBytes, string contentType, byte[] conteudo)
    {
        ArgumentNullException.ThrowIfNull(conteudo);

        DomainError? recusa = RecusaDoEnvio(tamanhoBytes, contentType);
        return recusa is null ? ResultadoDoConteudo(conteudo) : Result.Failure(recusa);
    }

    private DomainError? RecusaDoEnvio(long tamanhoBytes, string contentType)
    {
        if (tamanhoBytes > TamanhoMaximoBytes) return TamanhoExcedido;
        if (tamanhoBytes == 0) return ArquivoVazio;
        return string.Equals(contentType, TipoDeMidia, StringComparison.OrdinalIgnoreCase) ? null : ConteudoDiverge();
    }

    private Result ResultadoDoConteudo(byte[] conteudo) => ConteudoDoArquivo.Conferir(FormatosDeDocumento.ParaFormatoDeArquivo(Formato), conteudo) switch
    {
        VeredictoDoConteudo.Valido => Result.Success(),
        VeredictoDoConteudo.ContemMacro => Result.Failure(ContemMacro),
        _ => Result.Failure(ConteudoDiverge()),
    };

    private static DomainError StatusInvalidoParaConfirmacao { get; } = new(
        DocumentoAPublicarErrorCodes.StatusInvalidoParaConfirmacao, "Somente um documento pendente pode ser confirmado.");

    private static DomainError ContemMacro { get; } = new(
        DocumentoAPublicarErrorCodes.ContemMacro, "O documento não pode conter macro: ele é publicado com a chancela da instituição.");

    private DomainError ConteudoDiverge() => new(
        DocumentoAPublicarErrorCodes.ConteudoDivergeDoFormato,
        $"O conteúdo do arquivo não corresponde a um documento {TipoDeMidia}.");
}
