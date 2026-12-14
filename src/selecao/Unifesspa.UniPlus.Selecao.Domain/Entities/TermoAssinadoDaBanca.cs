namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class TermoAssinadoDaBanca : EntityBase
{
    public Guid DesignacaoId { get; private set; }
    public SituacaoDoArquivoDoCandidato Situacao { get; private set; }
    public long TamanhoDeclaradoBytes { get; private set; }
    public long? TamanhoBytes { get; private set; }
    public string? ETag { get; private set; }
    public string? HashSha256 { get; private set; }
    public DateTimeOffset? EnviadoEm { get; private set; }
    public DateTimeOffset? VerificadoEm { get; private set; }
    public DateTimeOffset? RecusadoEm { get; private set; }
    public MotivoDeRecusaDoArquivo? MotivoDaRecusa { get; private set; }
    public DateTimeOffset? ExpiraEm { get; private set; }
    public int Publicacoes { get; private set; }
    public DateTimeOffset? ProximaPublicacaoEm { get; private set; }

    private TermoAssinadoDaBanca() { }

    public static TermoAssinadoDaBanca Criar(Guid designacaoId, long tamanhoDeclaradoBytes, DateTimeOffset? expiraEm)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(designacaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tamanhoDeclaradoBytes);
        return new TermoAssinadoDaBanca
        {
            DesignacaoId = designacaoId,
            TamanhoDeclaradoBytes = tamanhoDeclaradoBytes,
            ExpiraEm = expiraEm,
            Situacao = SituacaoDoArquivoDoCandidato.Pendente
        };
    }

    public void RenovarEnvio(long tamanhoDeclaradoBytes, DateTimeOffset novaExpiracao, DateTimeOffset instanteDaOperacao)
    {
        if (Situacao != SituacaoDoArquivoDoCandidato.Pendente) { throw new InvalidOperationException("O termo deve estar pendente para renovar o envio."); }
        if (ExpiraEm is null || ExpiraEm > instanteDaOperacao) { throw new InvalidOperationException("O envio deve estar expirado para ser renovado."); }
        if (tamanhoDeclaradoBytes <= 0) { throw new ArgumentOutOfRangeException(nameof(tamanhoDeclaradoBytes), "O tamanho declarado deve ser positivo."); }
        if (novaExpiracao <= instanteDaOperacao) { throw new ArgumentException("A nova expiração deve ser posterior ao instante da operação.", nameof(novaExpiracao)); }
        TamanhoDeclaradoBytes = tamanhoDeclaradoBytes;
        ExpiraEm = novaExpiracao;
    }

    public bool MarcarEmVerificacao(string etag, TimeProvider relogio)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(etag);
        ArgumentNullException.ThrowIfNull(relogio);
        if (etag.Trim().Length > 256) { throw new ArgumentException("O identificador do objeto é inválido.", nameof(etag)); }
        if (Situacao != SituacaoDoArquivoDoCandidato.Pendente) { return false; }
        ETag = etag.Trim();
        EnviadoEm = relogio.GetUtcNow();
        Situacao = SituacaoDoArquivoDoCandidato.EmVerificacao;
        Publicacoes = 1;
        ProximaPublicacaoEm = EnviadoEm + PoliticaDeRepublicacao.Padrao.PrazoApos(Publicacoes);
        return true;
    }

    public void RegistrarPublicacao(TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(relogio);
        if (Situacao == SituacaoDoArquivoDoCandidato.EmVerificacao)
        {
            Publicacoes++;
            ProximaPublicacaoEm = relogio.GetUtcNow() + PoliticaDeRepublicacao.Padrao.PrazoApos(Publicacoes);
        }
    }

    public bool Verificar(long tamanhoBytes, string hashSha256, TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(relogio);
        ArgumentException.ThrowIfNullOrWhiteSpace(hashSha256);
        if (tamanhoBytes <= 0 || tamanhoBytes > TamanhoDeclaradoBytes || hashSha256.Length != 64 || !hashSha256.All(char.IsAsciiHexDigit))
        {
            throw new ArgumentException("O tamanho ou o resumo do arquivo é inválido.", nameof(hashSha256));
        }
        if (Situacao != SituacaoDoArquivoDoCandidato.EmVerificacao) { return false; }
        TamanhoBytes = tamanhoBytes;
        HashSha256 = hashSha256;
        VerificadoEm = relogio.GetUtcNow();
        Situacao = SituacaoDoArquivoDoCandidato.Verificado;
        return true;
    }

    public bool Recusar(MotivoDeRecusaDoArquivo motivo, TimeProvider relogio)
    {
        ArgumentNullException.ThrowIfNull(relogio);
        if (!Enum.IsDefined(motivo)) { throw new ArgumentOutOfRangeException(nameof(motivo)); }
        if (Situacao != SituacaoDoArquivoDoCandidato.EmVerificacao) { return false; }
        MotivoDaRecusa = motivo;
        RecusadoEm = relogio.GetUtcNow();
        Situacao = SituacaoDoArquivoDoCandidato.Recusado;
        return true;
    }
}
