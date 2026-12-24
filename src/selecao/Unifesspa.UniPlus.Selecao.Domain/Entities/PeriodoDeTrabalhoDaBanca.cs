namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>Um período em que a banca trabalha, informado pela unidade. Para mudá-lo, troca-se por outro.</summary>
public sealed class PeriodoDeTrabalhoDaBanca : IFilhoDeAgregado
{
    private PeriodoDeTrabalhoDaBanca() { }

    public Guid Id { get; private init; }

    public Guid BancaId { get; private init; }

    /// <summary>A chamada em que a banca trabalha no período; nulo em fase sem chamadas.</summary>
    public int? NumeroDaChamada { get; private init; }

    public DateTimeOffset IniciaEm { get; private init; }

    /// <summary>O término, que não entra no período.</summary>
    public DateTimeOffset TerminaEm { get; private init; }

    // Mudar um período é mudar o cadastro da banca, e a versão dele avança junto.
    Type IFilhoDeAgregado.TipoDoDono => typeof(CadastroDaBanca);

    Guid IFilhoDeAgregado.DonoId => BancaId;

    internal static PeriodoDeTrabalhoDaBanca Criar(Guid bancaId, PeriodoConferido periodo) => new()
    {
        Id = Guid.CreateVersion7(),
        BancaId = bancaId,
        NumeroDaChamada = periodo.NumeroDaChamada,
        IniciaEm = periodo.IniciaEm,
        TerminaEm = periodo.TerminaEm,
    };

    internal PeriodoConferido ComoConferido() => new(NumeroDaChamada, IniciaEm, TerminaEm);
}
