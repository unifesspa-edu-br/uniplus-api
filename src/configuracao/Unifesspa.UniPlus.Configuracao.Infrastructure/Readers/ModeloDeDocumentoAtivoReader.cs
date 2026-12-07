namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;

internal sealed class ModeloDeDocumentoAtivoReader(IModeloDeDocumentoRepository modelos) : IModeloDeDocumentoAtivoReader
{
    public async Task<IReadOnlyList<ModeloDeDocumentoAtivoView>> ListarAtivosComArquivoNoAcervoAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ModeloDeDocumento> ativos = await modelos.ListarAtivosComArquivoCopiadoAsync(cancellationToken).ConfigureAwait(false);
        return [.. ativos.Select(ParaView)];
    }

    private static ModeloDeDocumentoAtivoView ParaView(ModeloDeDocumento modelo) =>
        new(modelo.Id, modelo.TipoDeDocumentoId, modelo.Nome, [.. modelo.Arquivos.OrderBy(a => a.Formato)
            .Select(a => new ArquivoDoModeloNoAcervoView(a.Formato, a.TamanhoBytes!.Value, a.HashSha256!, a.ChaveNoAcervoPublico))]);
}
