namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class AlteracaoEmAndamentoRecord
{
    public Guid Id { get; set; }
    public Guid InscricaoId { get; set; }
    public Guid PreenchimentoId { get; set; }
    public byte[] ConteudoCifrado { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
}
