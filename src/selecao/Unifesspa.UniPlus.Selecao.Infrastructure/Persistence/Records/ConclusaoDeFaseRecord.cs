namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ConclusaoDeFaseRecord
{
    public Guid InscricaoId { get; set; }
    public ChaveLocal FaseChave { get; set; }
    public Guid VersaoConfiguracaoId { get; set; }
    public DateTimeOffset ConcluidaEm { get; set; }
    public OrigemDaConclusaoDeFase Origem { get; set; }
}
