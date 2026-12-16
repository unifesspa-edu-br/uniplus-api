namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As conferências declaradas, identificadas pela chave local da banca.</summary>
public sealed record ConferenciasDasBancasPorChave
{
    private readonly Dictionary<ChaveLocal, ConferenciaDaBancaDeclarada> _conferencias = [];

    public ConferenciasDasBancasPorChave(IEnumerable<ConferenciaDaBancaDeclarada> conferencias)
    {
        ArgumentNullException.ThrowIfNull(conferencias);
        foreach (ConferenciaDaBancaDeclarada conferencia in conferencias)
        {
            _conferencias.TryAdd(conferencia.Chave, conferencia);
        }
    }

    internal static ConferenciasDasBancasPorChave DasIdentidades(IEnumerable<IdentidadeDaBanca> identidades, LugarDaBanca lugar) => new(
        identidades.Where(banca => banca.Lugar == lugar && banca.RetiradaNaVersao is null).Select(static banca => banca.ComoDeclarada()));

    internal ConferenciasDasBancasPorChave Com(ConferenciasDasBancasPorChave outras) => new([.. _conferencias.Values, .. outras._conferencias.Values]);

    public ConferenciaDaBancaDeclarada? Buscar(ChaveLocal chave) => _conferencias.GetValueOrDefault(chave);

    internal ConferenciaDaBancaDeclarada Da(ChaveLocal chave) => _conferencias[chave];
}
