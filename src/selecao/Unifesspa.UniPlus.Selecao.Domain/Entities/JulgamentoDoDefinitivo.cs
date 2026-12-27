namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;

public sealed class JulgamentoDoDefinitivo : IForensicEntity
{
    public Guid Id { get; private init; }
    public Guid AtoId { get; private init; }
    public Guid ProcessoSeletivoId { get; private init; }
    public Guid? ChamadaId { get; private init; }
    public Guid InscricaoId { get; private init; }
    public Guid JulgamentoId { get; private init; }

    private JulgamentoDoDefinitivo() { }

    public static JulgamentoDoDefinitivo Criar(Guid atoId, Guid processoSeletivoId, Guid? chamadaId, Guid inscricaoId, Guid julgamentoId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(atoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(chamadaId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(inscricaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(julgamentoId, Guid.Empty);
        return new()
        {
            Id = Guid.CreateVersion7(),
            AtoId = atoId,
            ProcessoSeletivoId = processoSeletivoId,
            ChamadaId = chamadaId,
            InscricaoId = inscricaoId,
            JulgamentoId = julgamentoId
        };
    }
}
