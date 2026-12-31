namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

/// <summary>Telefone e e-mail de contato de uma pessoa no processo, como são gravados: cifrados.</summary>
public sealed class ContatoParaPortariaRecord
{
    public Guid Id { get; set; }

    public Guid ProcessoSeletivoId { get; set; }

    public string Emissor { get; set; } = null!;

    public string ContaId { get; set; } = null!;

    public byte[] TelefoneCifrado { get; set; } = null!;

    public byte[] EmailCifrado { get; set; } = null!;

    public byte[]? EmailInstitucionalCifrado { get; set; }

    public DateTimeOffset CriadoEm { get; set; }

    public DateTimeOffset? AtualizadoEm { get; set; }
}
