namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Termos assinados pelas pessoas das portarias.</summary>
public interface ITermoAssinadoDaBancaRepository : IArquivoEnviadoRepository
{
    Task<TermoAssinadoDaBanca?> ObterAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Trava o termo até o fim da transação e devolve-o rastreado.</summary>
    Task<TermoAssinadoDaBanca?> ObterParaMutacaoAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<TermoAssinadoDaBanca>> ListarAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task AdicionarAsync(TermoAssinadoDaBanca termo, CancellationToken cancellationToken);

    void Remover(TermoAssinadoDaBanca termo);
}
