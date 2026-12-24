namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;

/// <summary>Uma convocação encaminhada à banca que ainda não tem sessão. O identificador é o da convocação.</summary>
public sealed class ConvocacaoSemSessao : IIdentificavel
{
    public Guid Id { get; init; }
    public Guid ChamadaId { get; init; }
    public Guid InscricaoId { get; init; }
    public string NumeroInscricao { get; init; } = null!;
}
