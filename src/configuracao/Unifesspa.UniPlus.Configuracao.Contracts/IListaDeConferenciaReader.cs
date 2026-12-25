namespace Unifesspa.UniPlus.Configuracao.Contracts;

/// <summary>Lê as listas de conferência do cadastro para consumo por outro módulo (ADR-0056).</summary>
public interface IListaDeConferenciaReader
{
    /// <summary>A lista ativa do identificador; nulo quando ela não existe ou está desativada.</summary>
    Task<ListaDeConferenciaView?> ObterAtivaPorIdAsync(Guid id, CancellationToken cancellationToken = default);
}
