namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Análise a que a portaria se aplica. A análise é identificada pela banca do edital que a representa na versão publicada do processo.
/// </summary>
public sealed class AnaliseDaPortaria
{
    public Guid PortariaId { get; private set; }
    public Guid ProcessoSeletivoId { get; private set; }
    public Guid AnaliseId { get; private set; }

    private AnaliseDaPortaria() { }

    internal static AnaliseDaPortaria Criar(Guid portariaId, Guid processoSeletivoId, Guid analiseId) =>
        new() { PortariaId = portariaId, ProcessoSeletivoId = processoSeletivoId, AnaliseId = analiseId };
}
