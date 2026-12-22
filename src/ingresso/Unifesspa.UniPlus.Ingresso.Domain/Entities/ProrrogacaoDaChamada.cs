namespace Unifesspa.UniPlus.Ingresso.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// O adiamento do fim do envio de uma chamada: quem adiou, quando, por quê e as duas datas. Só se acrescenta: é a prova
/// de qual prazo valia em cada momento.
/// </summary>
public sealed class ProrrogacaoDaChamada : IForensicEntity
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid ChamadaId { get; private set; }
    public DateTimeOffset FimAnterior { get; private set; }
    public DateTimeOffset FimNovo { get; private set; }
    public string Motivo { get; private set; } = string.Empty;
    public string ProrrogadoPor { get; private set; } = string.Empty;
    public string? ProrrogadoPorNome { get; private set; }
    public DateTimeOffset ProrrogadoEm { get; private set; }

    private ProrrogacaoDaChamada() { }

    public static ProrrogacaoDaChamada Registrar(
        Guid chamadaId,
        DateTimeOffset fimAnterior,
        DateTimeOffset fimNovo,
        MotivoInformado motivo,
        string prorrogadoPor,
        string? prorrogadoPorNome,
        DateTimeOffset prorrogadoEm)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(chamadaId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(motivo);
        ArgumentException.ThrowIfNullOrWhiteSpace(prorrogadoPor);

        return new ProrrogacaoDaChamada
        {
            ChamadaId = chamadaId,
            FimAnterior = fimAnterior,
            FimNovo = fimNovo,
            Motivo = motivo.Valor,
            ProrrogadoPor = prorrogadoPor,
            ProrrogadoPorNome = string.IsNullOrWhiteSpace(prorrogadoPorNome) ? null : prorrogadoPorNome.Trim(),
            ProrrogadoEm = prorrogadoEm,
        };
    }
}
