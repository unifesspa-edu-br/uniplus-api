namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record EscopoDaImportacaoDeNotas
{
    public EscopoDaImportacaoDeNotas(Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(etapaProcessoId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(edicaoCodigo);
        ProcessoSeletivoId = processoSeletivoId;
        EtapaProcessoId = etapaProcessoId;
        EdicaoCodigo = edicaoCodigo;
    }

    public Guid ProcessoSeletivoId { get; }
    public Guid EtapaProcessoId { get; }
    public string EdicaoCodigo { get; }
}
