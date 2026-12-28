namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Termo de confidencialidade assinado, em PDF, recebido no cadastro da pessoa na portaria. Cada envio é um termo com id próprio; o
/// termo é da conta a que foi ligado, no processo, e serve às portarias que o aproveitam.
/// </summary>
public sealed class TermoAssinadoDaBanca : EntityBase, IArquivoEnviado
{
    public const long TamanhoMaximoBytes = 20 * 1024 * 1024;

    public Guid ProcessoSeletivoId { get; private set; }

    /// <summary>A portaria pela qual o arquivo foi enviado.</summary>
    public Guid PortariaId { get; private set; }

    public string EnviadoPorEmissor { get; private set; } = null!;
    public string EnviadoPorContaId { get; private set; } = null!;
    public string? Emissor { get; private set; }
    public string? ContaId { get; private set; }
    public SituacaoDoArquivoDoCandidato Situacao { get; private set; }
    public long TamanhoDeclaradoBytes { get; private set; }
    public long? TamanhoBytes { get; private set; }
    public string ObjectKey { get; private set; } = string.Empty;
    public string? ObjectKeyConfirmado { get; private set; }
    public string? ETag { get; private set; }
    public string? HashSha256 { get; private set; }
    public DateTimeOffset ExpiraEm { get; private set; }
    public DateTimeOffset? EnviadoEm { get; private set; }
    public DateTimeOffset? VerificadoEm { get; private set; }
    public DateTimeOffset? RecusadoEm { get; private set; }
    public MotivoDeRecusaDoArquivo? MotivoDaRecusa { get; private set; }

    public string ChaveDefinitivaPrevista => $"selecao/termos-da-banca/{ProcessoSeletivoId:D}/{Id:D}/confirmado.pdf";

    /// <summary>
    /// A chave a apagar quando o termo deixa de existir. A do arquivo enviado e ainda não verificado entra porque o verificador
    /// pode gravar a cópia definitiva depois.
    /// </summary>
    public string? ChaveDefinitivaARemover => ObjectKeyConfirmado ?? (ETag is null ? null : ChaveDefinitivaPrevista);

    public string TipoDeMidia => FormatosDeArquivo.TipoDeMidia(FormatoDeArquivo.Pdf);

    FormatoDeArquivo IArquivoEnviado.FormatoDoConteudo => FormatoDeArquivo.Pdf;
    long IArquivoEnviado.TamanhoMaximoBytes => TamanhoMaximoBytes;

    private TermoAssinadoDaBanca() { }

    public static Result<TermoAssinadoDaBanca> IniciarPendente(PedidoDeEnvioDoTermo pedido)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        if (pedido.ProcessoSeletivoId == Guid.Empty || pedido.PortariaId == Guid.Empty)
        {
            throw new ArgumentException("O processo e a portaria são obrigatórios.", nameof(pedido));
        }

        return pedido.TamanhoBytes is <= 0 or > TamanhoMaximoBytes
            ? Result<TermoAssinadoDaBanca>.Failure(PortariaErrors.TermoInvalido())
            : Result<TermoAssinadoDaBanca>.Success(Pendente(pedido));
    }

    private static TermoAssinadoDaBanca Pendente(PedidoDeEnvioDoTermo pedido)
    {
        TermoAssinadoDaBanca termo = new()
        {
            ProcessoSeletivoId = pedido.ProcessoSeletivoId,
            PortariaId = pedido.PortariaId,
            EnviadoPorEmissor = pedido.Autora.Emissor,
            EnviadoPorContaId = pedido.Autora.ContaId,
            TamanhoDeclaradoBytes = pedido.TamanhoBytes,
            ExpiraEm = pedido.ExpiraEm.ToUniversalTime(),
            Situacao = SituacaoDoArquivoDoCandidato.Pendente,
        };
        termo.ObjectKey = $"selecao/termos-da-banca/{pedido.ProcessoSeletivoId:D}/{termo.Id:D}.pdf";
        return termo;
    }

    /// <summary>Liga o arquivo enviado à conta e o manda à verificação. Só o termo pendente, desta portaria e no prazo, é ligado.</summary>
    public Result EnviarParaVerificacao(Guid portariaId, PessoaDaBanca pessoa, string? etag, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        Result serve = ConferirEnvio(portariaId, etag, agora);
        if (serve.IsFailure)
        {
            return serve;
        }

        Emissor = pessoa.Emissor;
        ContaId = pessoa.ContaId;
        ETag = ETagDoArmazenamento.Normalizar(etag);
        EnviadoEm = agora.ToUniversalTime();
        Situacao = SituacaoDoArquivoDoCandidato.EmVerificacao;
        return Result.Success();
    }

    /// <summary>
    /// Se o arquivo enviado pode ser ligado a uma pessoa desta portaria, sem ligar: o termo é desta portaria, ainda está
    /// pendente, não venceu e veio com o <c>ETag</c> do envio.
    /// </summary>
    public Result ConferirEnvio(Guid portariaId, string? etag, DateTimeOffset agora) =>
        ETagDoArmazenamento.Normalizar(etag) is null || portariaId != PortariaId
            || Situacao != SituacaoDoArquivoDoCandidato.Pendente || agora >= ExpiraEm
            ? Result.Failure(PortariaErrors.TermoInvalido())
            : Result.Success();

    public bool RegistrarVerificado(long tamanhoBytes, string hashSha256, DateTimeOffset verificadoEm, string chaveDefinitiva)
    {
        if (Situacao != SituacaoDoArquivoDoCandidato.EmVerificacao) return false;
        DadosDoArquivoVerificado.Conferir(tamanhoBytes, TamanhoMaximoBytes, hashSha256, chaveDefinitiva, ChaveDefinitivaPrevista);
        TamanhoBytes = tamanhoBytes;
        HashSha256 = hashSha256;
        VerificadoEm = verificadoEm.ToUniversalTime();
        ObjectKeyConfirmado = chaveDefinitiva;
        Situacao = SituacaoDoArquivoDoCandidato.Verificado;
        return true;
    }

    public bool RegistrarRecusa(MotivoDeRecusaDoArquivo motivo, DateTimeOffset recusadoEm)
    {
        if (Situacao != SituacaoDoArquivoDoCandidato.EmVerificacao || !Enum.IsDefined(motivo)) return false;
        MotivoDaRecusa = motivo;
        RecusadoEm = recusadoEm.ToUniversalTime();
        Situacao = SituacaoDoArquivoDoCandidato.Recusado;
        return true;
    }

    public bool RegistrarReenvioNecessario()
    {
        if (Situacao != SituacaoDoArquivoDoCandidato.EmVerificacao) return false;
        Situacao = SituacaoDoArquivoDoCandidato.ReenvioNecessario;
        return true;
    }

    /// <summary>Se outra portaria do mesmo processo pode usar este termo para a mesma conta.</summary>
    public bool PodeSerAproveitado(Guid processoSeletivoId, PessoaDaBanca pessoa)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        return Situacao == SituacaoDoArquivoDoCandidato.Verificado && ProcessoSeletivoId == processoSeletivoId
            && pessoa.EhAConta(Emissor, ContaId);
    }

    /// <summary>Se o termo atual pode dar lugar a outro arquivo: o verificado e o que está em verificação não mudam.</summary>
    public bool PodeSerSubstituido =>
        Situacao is not (SituacaoDoArquivoDoCandidato.Verificado or SituacaoDoArquivoDoCandidato.EmVerificacao);
}
