namespace Unifesspa.UniPlus.Selecao.Application.Services.ConvocadosDaBiopsicossocial;

using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

/// <summary>
/// Uma chamada publicada que tem ao menos um convocado para a avaliação biopsicossocial, com as análises biopsicossociais que a versão do
/// edital seguida por ela declara.
/// </summary>
public sealed class ChamadaDaBiopsicossocial
{
    internal ChamadaDaBiopsicossocial(Guid processoSeletivoId, IReadOnlyList<AnaliseNaChamada> analises)
    {
        ProcessoSeletivoId = processoSeletivoId;
        Analises = analises;
    }

    public Guid ProcessoSeletivoId { get; }

    public Guid Id => Analises[0].Chamada.ChamadaId;

    public int Numero => Analises[0].Chamada.Numero;

    /// <summary>Ao menos uma.</summary>
    internal IReadOnlyList<AnaliseNaChamada> Analises { get; }
}
