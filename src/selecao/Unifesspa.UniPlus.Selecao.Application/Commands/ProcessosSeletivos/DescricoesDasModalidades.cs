namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Unifesspa.UniPlus.Configuracao.Contracts;

internal static class DescricoesDasModalidades
{
    public static async Task<IReadOnlyDictionary<string, string>> LerAsync(IModalidadeReader leitor, CancellationToken cancellationToken)
    {
        IReadOnlyList<ModalidadeView> modalidades = await leitor.ListarVivosAsync(cancellationToken).ConfigureAwait(false);
        return modalidades.ToDictionary(static modalidade => modalidade.Codigo, static modalidade => $"{modalidade.Codigo} — {modalidade.Nome}", StringComparer.Ordinal);
    }
}
