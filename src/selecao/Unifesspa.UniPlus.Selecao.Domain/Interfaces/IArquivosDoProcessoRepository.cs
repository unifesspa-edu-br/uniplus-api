namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.ArquivosEnviados;

public interface IArquivosDoProcessoRepository : IArquivoEnviadoRepository
{
    Task<IReadOnlyList<string>> RemoverDoProcessoAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);
}
