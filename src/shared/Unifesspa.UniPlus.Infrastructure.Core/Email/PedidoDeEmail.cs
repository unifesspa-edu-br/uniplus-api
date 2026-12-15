namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

using System.Text.Json;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;

public enum SituacaoDoPedidoDeEmail
{
    Pendente,
    Aceito,
    Falho,
    AceiteIncerto,
}

public sealed class PedidoDeEmail
{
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

    public static async Task<PedidoDeEmail> CriarAsync(EnviarEmail email, IUniPlusEncryptionService cifra, DateTimeOffset instante, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(email);
        ArgumentNullException.ThrowIfNull(cifra);
        if (!FinalidadesDeEmail.Reconhece(email.Finalidade))
        {
            throw new ArgumentException("A finalidade do pedido de e-mail não consta do catálogo.", nameof(email));
        }

        byte[] json = JsonSerializer.SerializeToUtf8Bytes(email);
        byte[] conteudo = await cifra.EncryptAsync(NomeDaChaveDeCifra, json, ct).ConfigureAwait(false);
        return new PedidoDeEmail { Id = email.MensagemId, Finalidade = email.Finalidade, CriadoEm = instante, AtualizadoEm = instante, ConteudoCifrado = conteudo };
    }

    public async Task<EnviarEmail> LerConteudoAsync(IUniPlusEncryptionService cifra, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(cifra);
        byte[] conteudo = ConteudoCifrado ?? throw new InvalidOperationException("O conteúdo do pedido de e-mail não está disponível.");
        byte[] json = await cifra.DecryptAsync(NomeDaChaveDeCifra, conteudo, ct).ConfigureAwait(false);
        EnviarEmail? email = JsonSerializer.Deserialize<EnviarEmail>(json);
        if (email is null || email.MensagemId != Id || !string.Equals(email.Finalidade, Finalidade, StringComparison.Ordinal))
        {
            throw new VinculoDoPedidoDeEmailInvalidoException();
        }

        return email;
    }
}
