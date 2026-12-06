namespace Unifesspa.UniPlus.Configuracao.Application.ModelosDeDocumento;

using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;

public interface IAcervoDosModelos
{
    Task CopiarAsync(ArquivoDoModeloDeDocumento arquivo, CancellationToken cancellationToken);
    Uri EnderecoDe(string chave);
}
