namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A banca que julga o recurso e a versão da configuração que rege o julgamento. Vale o de maior número.</summary>
public sealed class EncaminhamentoDoRecurso : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid JulgamentoId { get; private init; }
    public Guid ProcessoSeletivoId { get; private init; }
    public Guid BancaId { get; private init; }
    public Guid VersaoRegenteId { get; private init; }

    /// <summary>A posição entre os encaminhamentos do julgamento, a partir de 1.</summary>
    public int Numero { get; private init; }

    /// <summary>Quem encaminhou; nulo quando o encaminhamento é automático.</summary>
    public string? EncaminhadoPor { get; private init; }

    public string? EncaminhadoPorNome { get; private init; }
    public DateTimeOffset EncaminhadoEm { get; private init; }

    private EncaminhamentoDoRecurso() { }

    public static EncaminhamentoDoRecurso Criar(JulgamentoDeRecurso julgamento, Guid bancaId, Guid versaoRegenteId, int numero,
        AutoriaDoRegistro? autoria, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(julgamento);
        ArgumentOutOfRangeException.ThrowIfEqual(bancaId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(versaoRegenteId, Guid.Empty);
        return new()
        {
            JulgamentoId = julgamento.Id,
            ProcessoSeletivoId = julgamento.ProcessoSeletivoId,
            BancaId = bancaId,
            VersaoRegenteId = versaoRegenteId,
            Numero = numero,
            EncaminhadoPor = autoria?.RegistradoPor,
            EncaminhadoPorNome = autoria?.RegistradoPorNome,
            EncaminhadoEm = JanelaDeTempo.EmUtc(instante)!.Value,
        };
    }
}
