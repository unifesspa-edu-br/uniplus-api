namespace Unifesspa.UniPlus.Autorizacao.Domain.Entities;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Documento em PDF que institui uma versão do perfil: sobe por URL assinada, o verificador o confere e o promove, e só
/// o documento verificado é lido. Nunca guarda o conteúdo, só o resumo (SHA-256).
/// </summary>
public sealed class DocumentoDaVersao : EntityBase
{
    private const string PrefixoDasChaves = "autorizacao/perfil";

    public Guid VersaoId { get; private set; }

    /// <summary>Perfil dono da versão; compõe a chave do objeto no armazenamento.</summary>
    public Guid PerfilId { get; private set; }

    public SituacaoDoAnexo Situacao { get; private set; }

    /// <summary>Tamanho declarado do PDF, em bytes; é o limite do pedido ao verificador.</summary>
    public long TamanhoDeclarado { get; private set; }

    /// <summary>ETag que o PUT devolveu; fixa a versão do PDF que o verificador confere.</summary>
    public string? ETag { get; private set; }

    public string? Sha256 { get; private set; }

    public DateTimeOffset? EnviadoEm { get; private set; }

    public DateTimeOffset? VerificadoEm { get; private set; }

    /// <summary>Instante em que o verificador recusou o documento, ou pediu o reenvio.</summary>
    public DateTimeOffset? RecusadoEm { get; private set; }

    /// <summary>Chave do PDF no bucket de envio, onde o cliente o sobe pela URL assinada.</summary>
    public string ChaveDeEnvio => $"{PrefixoDasChaves}/{PerfilId:D}/versao/{VersaoId:D}/documento/{Id:D}/envio";

    /// <summary>Chave em que o verificador promove o PDF limpo.</summary>
    public string ChaveDefinitiva => $"{PrefixoDasChaves}/{PerfilId:D}/versao/{VersaoId:D}/documento/{Id:D}/definitivo";

    // Construtor de materialização do EF Core.
    private DocumentoDaVersao()
    {
    }

    /// <summary>
    /// As violações do tamanho declarado do PDF; vazio quando de 1 byte a 10 MB. O tamanho ausente é recusado como
    /// obrigatório, e o informado fora da faixa, pela faixa.
    /// </summary>
    public static IEnumerable<FieldError> ValidarTamanho(long? tamanhoDeclarado)
    {
        if (tamanhoDeclarado is null)
        {
            yield return new FieldError("tamanhoDoDocumento", new DomainError(
                CodigosDeValidacao.Obrigatorio, "Informe o tamanho do documento da versão."));
        }
        else if (!PdfDeclarado.TamanhoAdmitido(tamanhoDeclarado.Value))
        {
            yield return new FieldError("tamanhoDoDocumento", new DomainError(
                PerfilErrorCodes.DocumentoInvalido,
                $"O documento da versão deve ter de 1 byte a {PdfDeclarado.TamanhoMaximoEmMegabytes} MB."));
        }
    }

    internal static Result<DocumentoDaVersao> Criar(Guid perfilId, Guid versaoId, long? tamanhoDeclarado)
    {
        FieldError[] erros = [.. ValidarTamanho(tamanhoDeclarado)];
        if (erros.Length > 0)
        {
            return Result<DocumentoDaVersao>.ValidationFailure(erros);
        }

        return Result<DocumentoDaVersao>.Success(new DocumentoDaVersao
        {
            PerfilId = perfilId,
            VersaoId = versaoId,
            Situacao = SituacaoDoAnexo.AguardandoEnvio,
            TamanhoDeclarado = tamanhoDeclarado!.Value,
        });
    }

    /// <summary>Põe o PDF em verificação, com o ETag que o PUT devolveu.</summary>
    internal Result ConfirmarEnvio(string? etag, DateTimeOffset instante)
    {
        if (Situacao != SituacaoDoAnexo.AguardandoEnvio)
        {
            return Result.Failure(PerfilErros.DocumentoNaoAguardaEnvio());
        }

        if (ETagDoArmazenamento.Normalizar(etag) is not { } normalizado)
        {
            return ETagAusente();
        }

        EntrarEmVerificacao(normalizado, instante);

        return Result.Success();
    }

    /// <summary>
    /// Registra o veredicto "verificado". Só vale com o documento em verificação; o resultado que chega repetido ou
    /// fora de hora não muda nada e devolve falso.
    /// </summary>
    public bool RegistrarVerificado(string sha256, DateTimeOffset instante)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sha256);

        if (Situacao != SituacaoDoAnexo.EmVerificacao)
        {
            return false;
        }

        Sha256 = sha256;
        VerificadoEm = instante;
        Situacao = SituacaoDoAnexo.Verificado;
        return true;
    }

    /// <summary>Registra a recusa, ou o pedido de reenvio, do verificador; só vale com o documento em verificação.</summary>
    public bool RegistrarRecusado(DateTimeOffset instante)
    {
        if (Situacao != SituacaoDoAnexo.EmVerificacao)
        {
            return false;
        }

        RecusadoEm = instante;
        Situacao = SituacaoDoAnexo.Recusado;
        return true;
    }

    private static Result ETagAusente() =>
        Result.ValidationFailure([new FieldError("etag", new DomainError(
            PerfilErrorCodes.DocumentoInvalido,
            "O ETag que o armazenamento devolveu ao enviar o PDF é obrigatório."))]);

    private void EntrarEmVerificacao(string etag, DateTimeOffset instante)
    {
        ETag = etag;
        EnviadoEm = instante;
        Situacao = SituacaoDoAnexo.EmVerificacao;
    }
}
