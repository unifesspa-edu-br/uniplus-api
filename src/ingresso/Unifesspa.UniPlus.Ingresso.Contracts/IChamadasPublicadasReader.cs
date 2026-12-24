namespace Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>Leitura das chamadas publicadas pelos outros módulos.</summary>
public interface IChamadasPublicadasReader
{
    /// <summary>
    /// As chamadas que o processo publicou, inclusive as canceladas e as excluídas: a fase delas começou. A excluída vem
    /// marcada em <see cref="ChamadaPublicadaView.Excluida"/> e não tem convocados em
    /// <see cref="IConvocacaoReader.DaChamadaAsync"/>.
    /// </summary>
    Task<IReadOnlyList<ChamadaPublicadaView>> DoProcessoAsync(Guid processoSeletivoId, CancellationToken cancellationToken);
}
