namespace Unifesspa.UniPlus.Configuracao.Contracts;

public interface IModeloDeDocumentoAtivoReader
{
    Task<IReadOnlyList<ModeloDeDocumentoAtivoView>> ListarAtivosComArquivoNoAcervoAsync(CancellationToken cancellationToken = default);
}
