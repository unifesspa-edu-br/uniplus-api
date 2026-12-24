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

    internal static ConferenciasDasBancasPorChave DasIdentidades(IEnumerable<IdentidadeDaBanca> identidades, LugarDaBanca? lugar = null) => new(
        identidades.Where(banca => (lugar is null || banca.Lugar == lugar) && !banca.EstaRetirada() && !banca.EhCadastradaPelaUnidade())
            .Select(static banca => banca.ComoDeclarada()));

    internal ConferenciasDasBancasPorChave Com(ConferenciasDasBancasPorChave outras) => new([.. _conferencias.Values, .. outras._conferencias.Values]);

    public ConferenciaDaBancaDeclarada? Buscar(ChaveLocal chave) => _conferencias.GetValueOrDefault(chave);

    /// <summary>As modalidades que a banca atende; ausentes quando a configuração não as declara para ela.</summary>
    internal FiltroDeModalidades FiltroDaBanca(ChaveLocal chave) => Buscar(chave)?.Filtro ?? FiltroDeModalidades.Ausente;

    internal ConferenciaDaBancaDeclarada Da(ChaveLocal chave) => _conferencias[chave];
}
