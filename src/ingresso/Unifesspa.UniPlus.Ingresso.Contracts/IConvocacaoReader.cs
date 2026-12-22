namespace Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>Leitura das convocações pelos outros módulos.</summary>
public interface IConvocacaoReader
{
    /// <summary>As convocações de uma inscrição, da chamada publicada há mais tempo à mais recente; as excluídas não aparecem.</summary>
    Task<IReadOnlyList<ConvocacaoView>> DaInscricaoAsync(Guid inscricaoId, CancellationToken cancellationToken);
}
