namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using System.Text.Json;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

public enum SituacaoDoPedidoDeEmail
{
    Pendente,
    Aceito,
    Falho,
    AceiteIncerto,
    Cancelado,
}

public sealed class PedidoDeEmail
{
    [ChaveDoVault(UsoDaChaveDoVault.CifrarEDecifrar)]
    public const string NomeDaChaveDeCifra = "uniplus-email-aesgcm";

    public Guid Id { get; set; }
    public string Finalidade { get; set; } = string.Empty;
    public SituacaoDoPedidoDeEmail Situacao { get; set; }
    public DateTimeOffset CriadoEm { get; set; }
    public DateTimeOffset AtualizadoEm { get; set; }
    public DateTimeOffset? AceitoEm { get; set; }
    public DateTimeOffset? FalhouEm { get; set; }
    public DateTimeOffset? IncertoEm { get; set; }
    public DateTimeOffset? ReservadoAte { get; set; }
    public DateTimeOffset? EnvioIniciadoEm { get; set; }
    public int Tentativas { get; set; }
    public byte[]? ConteudoCifrado { get; set; }

    internal void MarcarComoAceiteIncerto(DateTimeOffset instante)
    {
        Situacao = SituacaoDoPedidoDeEmail.AceiteIncerto;
        IncertoEm = instante;
        AtualizadoEm = instante;
    }

    public static Task<PedidoDeEmail> CriarAsync(EnviarEmail email, IUniPlusEncryptionService cifra, DateTimeOffset instante, CancellationToken ct) =>
        CriarAsync(email, cifra, instante, NullLogger.Instance, ct);

    public static async Task<PedidoDeEmail> CriarAsync(EnviarEmail email, IUniPlusEncryptionService cifra, DateTimeOffset instante, ILogger? logger, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(email);
        ArgumentNullException.ThrowIfNull(cifra);
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(email);
        byte[] conteudo = await CifraDoPedidoDeEmail.CifrarAsync(cifra, json, logger ?? NullLogger.Instance, ct).ConfigureAwait(false);
        return new PedidoDeEmail { Id = email.MensagemId, Finalidade = email.Finalidade, CriadoEm = instante, AtualizadoEm = instante, ConteudoCifrado = conteudo };
    }

    public Task<EnviarEmail> LerConteudoAsync(IUniPlusEncryptionService cifra, CancellationToken ct = default) =>
        LerConteudoAsync(cifra, NullLogger.Instance, ct);

    public async Task<EnviarEmail> LerConteudoAsync(IUniPlusEncryptionService cifra, ILogger? logger, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(cifra);
        byte[] conteudo = ConteudoCifrado ?? throw new InvalidOperationException("O conteúdo do pedido de e-mail não está disponível.");
        byte[] json = await CifraDoPedidoDeEmail.DecifrarAsync(cifra, conteudo, logger ?? NullLogger.Instance, ct).ConfigureAwait(false);
        EnviarEmail? email = JsonSerializer.Deserialize<EnviarEmail>(json);
        if (email is null || email.MensagemId != Id || !string.Equals(email.Finalidade, Finalidade, StringComparison.Ordinal))
        {
            throw new VinculoDoPedidoDeEmailInvalidoException();
        }

        return email;
    }
}
