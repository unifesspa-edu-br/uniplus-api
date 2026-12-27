namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record DecisaoPublicadaDoRecurso
{
    public Guid JulgamentoId { get; init; }
    public Guid DecisaoRecorridaId { get; init; }
    public DecisaoContestada DecisaoRecorrida { get; init; } = null!;
    public SentidoDoMotivo Sentido { get; init; }
    public Guid MotivoId { get; init; }
    public IReadOnlyList<string> ItensDoEdital { get; init; } = [];
    public TextoSensivelCifrado Justificativa { get; init; } = null!;
    public Guid VersaoRegenteId { get; init; }
    public Guid BancaId { get; init; }
    public DateTimeOffset PublicadaEm { get; init; }
}
