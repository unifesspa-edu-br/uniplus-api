namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Enums;

using Errors;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;

using ValueObjects;

/// <summary>
/// O arquivo de uma apresentação de documento da inscrição. Vai ao armazenamento privado por envio
/// direto do cliente (URL pré-assinada de PUT); a API nunca recebe nem lê os bytes. Nasce
/// <see cref="SituacaoDoArquivoDoCandidato.Pendente"/>; a confirmação do envio o põe em verificação,
/// e o verificador, fora da API, o conclui como verificado, recusado ou a reenviar. O formato e o
/// tamanho máximo são os da exigência congelada, copiados no início do envio.
/// </summary>
/// <remarks>
/// O nome original do arquivo não é guardado: pode carregar dado pessoal ("laudo_maria_F84.pdf"). As
/// chaves do armazenamento levam só o id do arquivo (ADR-0019).
/// </remarks>
public sealed class ArquivoDaApresentacao : EntityBase
{
    /// <summary>O teto do sistema, vigente só quando a exigência não define limite.</summary>
    public const long TetoDoSistemaBytes = 10 * 1024 * 1024;
    public Guid? ApresentacaoId { get; private set; }
    public Guid? ApresentacaoDaCorrecaoPendenteId { get; private set; }
    public Guid? ExigenciaId { get; private set; }
    public Guid? RecursoId { get; private set; }
    public string? GrupoCodigo { get; private set; }
    public string? MembroId { get; private set; }
    public DateTimeOffset? ApresentadoEm { get; private set; }
    public bool JaFoiApresentado => ApresentadoEm is not null;

    /// <summary>A inscrição, repetida aqui para a autorização e a limpeza não dependerem de junção.</summary>
    public Guid InscricaoId { get; private set; }
    public FormatoPermitido Formato { get; private set; }

    /// <summary>O maior tamanho que a exigência admite para este formato; o teto do sistema quando ela não define limite.</summary>
    public long TamanhoMaximoBytes { get; private set; }
    public string ObjectKey { get; private set; } = string.Empty;
    public SituacaoDoArquivoDoCandidato Situacao { get; private set; }
    public DateTimeOffset ExpiraEm { get; private set; }
    public long? TamanhoBytes { get; private set; }
    public string? HashSha256 { get; private set; }
    public DateTimeOffset? ConfirmadoEm { get; private set; }

    /// <summary>O ETag que o PUT devolveu ao candidato: fixa a versão do objeto que o verificador confere.</summary>
    public string? ETag { get; private set; }

    /// <summary>Quantas vezes o pedido de verificação foi publicado, a confirmação incluída.</summary>
    public int Publicacoes { get; private set; }

    /// <summary>
    /// Quando a reconciliação pode republicar o pedido. Conta da última publicação, e não da confirmação, para não
    /// republicar a cada execução o pedido que ainda está nas novas tentativas, e cresce a cada publicação.
    /// </summary>
    public DateTimeOffset? ProximaPublicacaoEm { get; private set; }
    public string? ChaveDefinitiva { get; private set; }

    public MotivoDeRecusaDoArquivo? MotivoDaRecusa { get; private set; }

    /// <summary>
    /// O que a verificação de segurança concluiu. O retirado e o substituído perdem a situação que tinham, mas conservam a chave
    /// definitiva do verificado e o motivo do recusado.
    /// </summary>
    public SituacaoDoArquivoDoCandidato ResultadoDaVerificacao() => this switch
    {
        { Situacao: not (SituacaoDoArquivoDoCandidato.Retirado or SituacaoDoArquivoDoCandidato.Substituido) } => Situacao,
        { ChaveDefinitiva: not null } => SituacaoDoArquivoDoCandidato.Verificado,
        { MotivoDaRecusa: not null } => SituacaoDoArquivoDoCandidato.Recusado,
        _ => SituacaoDoArquivoDoCandidato.ReenvioNecessario,
    };

    public string ChaveDefinitivaPrevista => ChaveDefinitivaDe(Id);

    public static string ChaveDefinitivaDe(Guid id) => $"{PrefixoDasChaves}/{id:D}/definitivo";

    public string TipoDeMidia => TipoDeMidiaDe(Formato);

    private ArquivoDaApresentacao() { }

    /// <summary>
    /// Cria o registro pendente que acompanha a URL de envio. Recusa, acumulando, o tipo de mídia que
    /// a exigência não aceita e o tamanho declarado vazio ou acima do limite. Só PDF, JPEG e PNG
    /// valem, mesmo quando a exigência aceita qualquer formato.
    /// </summary>
    public static Result<ArquivoDaApresentacao> IniciarPendente(
        DocumentoDoArquivo documento,
        Guid inscricaoId,
        DocumentoExigido exigencia,
        string? tipoDeMidia,
        long tamanhoDeclaradoBytes,
        TimeProvider clock,
        TimeSpan ttl)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(exigencia);
        ArgumentNullException.ThrowIfNull(clock);

        FormatoPermitido? formato = FormatoDoTipoDeMidia(tipoDeMidia);
        FormatoPermitidoEntry? entrada = formato is { } declarado ? LimitesDoArquivoNaExigencia.EntradaDoFormato(exigencia, declarado) : null;
        long limite = LimitesDoArquivoNaExigencia.LimiteEfetivo(exigencia, entrada);
        List<FieldError> erros = [.. LimitesDoArquivoNaExigencia.RecusasDoFormato(exigencia, formato), .. LimitesDoArquivoNaExigencia.RecusasDoTamanhoDoPedido(exigencia, formato, entrada, tamanhoDeclaradoBytes)];

        return erros.Count > 0
            ? Result<ArquivoDaApresentacao>.ValidationFailure(erros)
            : Result<ArquivoDaApresentacao>.Success(Pendente(
                documento, inscricaoId, formato!.Value, limite, (clock.GetUtcNow() + ttl).TruncadoEmMicrossegundos()));
    }

    /// <summary>
    /// As recusas do tipo de mídia e do tamanho declarados diante da exigência, sem criar o arquivo: quem confere o pedido
    /// as soma às demais. Tamanho ausente não é recusado aqui (a ausência é do campo obrigatório).
    /// </summary>
    public static IReadOnlyList<FieldError> RecusasDoArquivo(DocumentoExigido exigencia, string? tipoDeMidia, long? tamanhoDeclaradoBytes)
    {
        ArgumentNullException.ThrowIfNull(exigencia);

        FormatoPermitido? formato = FormatoDoTipoDeMidia(tipoDeMidia);
        FormatoPermitidoEntry? entrada = formato is { } declarado ? LimitesDoArquivoNaExigencia.EntradaDoFormato(exigencia, declarado) : null;
        IEnumerable<FieldError> doTamanho = tamanhoDeclaradoBytes is { } tamanho ? LimitesDoArquivoNaExigencia.RecusasDoTamanhoDoPedido(exigencia, formato, entrada, tamanho) : [];

        return [.. LimitesDoArquivoNaExigencia.RecusasDoFormato(exigencia, formato), .. doTamanho];
    }

    public static IReadOnlyList<FieldError> RecusasDoTipoDeMidiaNuncaAceito(string? tipoDeMidia) =>
        LimitesDoArquivoNaExigencia.RecusasDoTipoDeMidiaNuncaAceito(tipoDeMidia);

    public static IReadOnlyList<FieldError> RecusasDoTamanhoSemExigencia(long? tamanhoDeclaradoBytes) =>
        LimitesDoArquivoNaExigencia.RecusasDoTamanhoSemExigencia(tamanhoDeclaradoBytes);

    public void ApresentarNoFimDoPrazo(DateTimeOffset fim)
    {
        if (Situacao == SituacaoDoArquivoDoCandidato.Verificado)
        {
            ApresentadoEm ??= fim;
        }
    }

    /// <summary>
    /// Passa a constar do recurso apresentado, em qualquer resultado da verificação. Vale o instante da primeira versão que inclui o
    /// arquivo.
    /// </summary>
    /// <exception cref="InvalidOperationException">A pessoa ainda não confirmou o envio do arquivo.</exception>
    public void ApresentarNoRecurso(DateTimeOffset instante)
    {
        if (Situacao == SituacaoDoArquivoDoCandidato.Pendente)
        {
            throw new InvalidOperationException($"O arquivo {Id} não foi confirmado e não pode constar do recurso.");
        }

        ApresentadoEm ??= instante;
    }

    private static ArquivoDaApresentacao Pendente(
        DocumentoDoArquivo documento, Guid inscricaoId, FormatoPermitido formato, long limite, DateTimeOffset expiraEm)
    {
        ArquivoDaApresentacao arquivo = new()
        {
            ApresentacaoId = documento.ApresentacaoId,
            ApresentacaoDaCorrecaoPendenteId = documento.ApresentacaoDaCorrecaoId,
            InscricaoId = inscricaoId,
            Formato = formato,
            TamanhoMaximoBytes = limite,
            Situacao = SituacaoDoArquivoDoCandidato.Pendente,
            ExpiraEm = expiraEm,
        };
        arquivo.ObjectKey = $"{PrefixoDasChaves}/{arquivo.Id:D}/envio";
        return arquivo;
    }

    /// <summary>Recusa o ETag ausente ou em branco: sem ele a confirmação não tem o que conferir no armazenamento.</summary>
    public static Result ValidarETag(string? etag) =>
        string.IsNullOrWhiteSpace(etag) ? Result.Failure(ETagObrigatorio) : Result.Success();

    /// <summary>Põe o arquivo pendente em verificação, com o ETag que o PUT devolveu.</summary>
    public Result Confirmar(string etag, TimeProvider clock, PoliticaDeRepublicacao? politica = null)
    {
        ArgumentNullException.ThrowIfNull(clock);

        Result etagValido = ValidarETag(etag);
        if (etagValido.IsFailure)
        {
            return etagValido;
        }

        return Situacao == SituacaoDoArquivoDoCandidato.Pendente
            ? EntrarEmVerificacao(etag, clock.GetUtcNow(), politica ?? PoliticaDeRepublicacao.Padrao)
            : Result.Failure(StatusInvalidoParaConfirmacao);
    }

    private Result EntrarEmVerificacao(string etag, DateTimeOffset agora, PoliticaDeRepublicacao politica)
    {
        ETag = etag.Trim();
        Situacao = SituacaoDoArquivoDoCandidato.EmVerificacao;
        ConfirmadoEm = agora;
        Publicacoes = 1;
        ProximaPublicacaoEm = agora + politica.PrazoApos(Publicacoes);
        return Result.Success();
    }

    public void RegistrarPublicacao(TimeProvider clock, PoliticaDeRepublicacao? politica = null)
    {
        ArgumentNullException.ThrowIfNull(clock);

        if (Situacao == SituacaoDoArquivoDoCandidato.EmVerificacao)
        {
            Publicacoes++;
            ProximaPublicacaoEm = clock.GetUtcNow() + (politica ?? PoliticaDeRepublicacao.Padrao).PrazoApos(Publicacoes);
        }
    }

    /// <summary>
    /// O que difere entre o resultado "verificado" e o declarado — formato, tamanho acima do máximo, SHA-256 que não é
    /// hexadecimal de 64 dígitos —, ou nulo quando confere.
    /// </summary>
    public string? DivergenciaDoVerificado(long tamanhoBytes, string hashSha256, FormatoPermitido formato)
    {
        ArgumentNullException.ThrowIfNull(hashSha256);

        if (formato != Formato)
        {
            return $"formato {formato} no lugar do declarado {Formato}";
        }

        if (tamanhoBytes <= 0 || tamanhoBytes > TamanhoMaximoBytes)
        {
            return $"{tamanhoBytes} bytes fora de 1 a {TamanhoMaximoBytes}";
        }

        return hashSha256.Length == 64 && hashSha256.All(char.IsAsciiHexDigit) ? null : "SHA-256 que não tem 64 dígitos hexadecimais";
    }

    /// <summary>
    /// Só o primeiro resultado vale — o verificado, o recusado e o reenvio devolvem <see langword="false"/> se o
    /// arquivo já saiu de "em verificação" —, porque a fila repete a entrega.
    /// </summary>
    public bool RegistrarVerificado(long tamanhoBytes, string hashSha256, FormatoPermitido formato)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hashSha256);

        if (Situacao != SituacaoDoArquivoDoCandidato.EmVerificacao)
        {
            return false;
        }

        TamanhoBytes = tamanhoBytes;
        HashSha256 = hashSha256;
        ChaveDefinitiva = ChaveDefinitivaPrevista;
        Situacao = SituacaoDoArquivoDoCandidato.Verificado;
        return true;
    }

    public void IntegrarAApresentacao(ApresentacaoDeDocumento apresentacao)
    {
        ArgumentNullException.ThrowIfNull(apresentacao);
        ApresentacaoId = apresentacao.Id;
        ApresentacaoDaCorrecaoPendenteId = null;
    }

    /// <summary>Tira o arquivo do documento vigente e o deixa na correção pendente, até um envio que o aceite.</summary>
    public void PassarACorrecao(ApresentacaoDaCorrecaoPendente documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ApresentacaoId = null;
        ApresentacaoDaCorrecaoPendenteId = documento.Id;
    }

    public void Retirar(ApresentacaoDeDocumento documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        Situacao = SituacaoDoArquivoDoCandidato.Retirado;
        ApresentacaoId = null;
        ExigenciaId = documento.ExigenciaId;
        RecursoId = documento.RecursoId;
        GrupoCodigo = documento.GrupoCodigo;
        MembroId = documento.MembroId;
    }

    /// <summary>
    /// Marca como substituído o arquivo retirado, quando outro entrou no lugar para a mesma exigência e a mesma pessoa.
    /// </summary>
    /// <exception cref="InvalidOperationException">O arquivo não está retirado.</exception>
    public void RegistrarSubstituicao()
    {
        if (Situacao != SituacaoDoArquivoDoCandidato.Retirado)
        {
            throw new InvalidOperationException($"O arquivo {Id} não está retirado e não pode passar a substituído.");
        }

        Situacao = SituacaoDoArquivoDoCandidato.Substituido;
    }

    public bool RegistrarRecusa(MotivoDeRecusaDoArquivo motivo)
    {
        if (Situacao != SituacaoDoArquivoDoCandidato.EmVerificacao)
        {
            return false;
        }

        MotivoDaRecusa = motivo;
        Situacao = SituacaoDoArquivoDoCandidato.Recusado;
        return true;
    }

    public bool PedirReenvio()
    {
        if (Situacao != SituacaoDoArquivoDoCandidato.EmVerificacao)
        {
            return false;
        }

        Situacao = SituacaoDoArquivoDoCandidato.ReenvioNecessario;
        return true;
    }

    /// <summary>A mensagem ao candidato (UNI-REQ-0027); a de recusa nunca nomeia a ameaça.</summary>
    public string? MensagemAoCandidato => Situacao switch
    {
        SituacaoDoArquivoDoCandidato.EmVerificacao => MensagensDaVerificacaoDoArquivo.EmVerificacao,
        SituacaoDoArquivoDoCandidato.ReenvioNecessario => MensagensDaVerificacaoDoArquivo.ReenvioNecessario,
        SituacaoDoArquivoDoCandidato.Recusado => MensagensDaVerificacaoDoArquivo.DaRecusa(MotivoDaRecusa, Formato.Codigo(), TamanhoMaximoBytes),
        _ => null,
    };


    /// <summary>O formato do tipo de mídia; nulo quando não é PDF, JPEG nem PNG.</summary>
    public static FormatoPermitido? FormatoDoTipoDeMidia(string? tipoDeMidia) => (tipoDeMidia ?? string.Empty).Trim().ToUpperInvariant() switch
    {
        "APPLICATION/PDF" => FormatoPermitido.Pdf,
        "IMAGE/JPEG" => FormatoPermitido.Jpeg,
        "IMAGE/PNG" => FormatoPermitido.Png,
        _ => null,
    };

    public static DomainError ArquivoVazio { get; } = new(
        DocumentoDaInscricaoErrorCodes.ArquivoVazio, "O arquivo enviado está vazio.");

    public static DomainError NaoVerificado { get; } = new(
        DocumentoDaInscricaoErrorCodes.ArquivoNaoVerificado,
        "O arquivo ainda não foi verificado. Aguarde a verificação para abri-lo.");

    public static DomainError ObjetoNaoEncontrado { get; } = new(
        DocumentoDaInscricaoErrorCodes.ObjetoNaoEncontrado,
        "O arquivo ainda não foi enviado ao armazenamento ou expirou antes da confirmação.");

    public static DomainError StatusInvalidoParaConfirmacao { get; } = new(
        DocumentoDaInscricaoErrorCodes.StatusInvalidoParaConfirmacao, "Somente um arquivo pendente pode ser confirmado.");

    public static DomainError ETagObrigatorio { get; } = new(
        DocumentoDaInscricaoErrorCodes.ETagObrigatorio, "Envie o arquivo de novo.");

    public static DomainError TamanhoExcedidoAte(long limiteBytes) => new(
        DocumentoDaInscricaoErrorCodes.TamanhoExcedido,
        $"O arquivo excede o tamanho máximo de {MensagensDaVerificacaoDoArquivo.TamanhoFormatado(limiteBytes)} que esta exigência admite.");

    private const string PrefixoDasChaves = "selecao/documentos-da-inscricao";

    public static IReadOnlyList<FormatoPermitido> FormatosAceitosPor(DocumentoExigido exigencia) =>
        LimitesDoArquivoNaExigencia.FormatosAceitosPor(exigencia);

    public static long LimiteAnunciadoDe(DocumentoExigido exigencia) =>
        LimitesDoArquivoNaExigencia.LimiteAnunciadoDe(exigencia);

    public static string TipoDeMidiaDe(FormatoPermitido formato) => formato switch
    {
        FormatoPermitido.Pdf => "application/pdf",
        FormatoPermitido.Jpeg => "image/jpeg",
        FormatoPermitido.Png => "image/png",
        _ => throw new ArgumentOutOfRangeException(nameof(formato), formato, "Formato sem tipo de mídia."),
    };
}
