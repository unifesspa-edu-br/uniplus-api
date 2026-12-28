namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Storage;

public static class RemoverArquivosDosTermosDaBancaHandler
{
    public static async Task Handle(
        RemoverArquivosDosTermosDaBanca mensagem, IArmazenamentoDosTermosDaBanca armazenamento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(armazenamento);
        foreach (string chave in mensagem.Chaves)
        {
            await armazenamento.RemoverAsync(chave, cancellationToken).ConfigureAwait(false);
        }
    }
}
