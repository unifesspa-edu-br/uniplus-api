namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Collections.ObjectModel;

internal sealed class ListaDeItensDeConferenciaDaBanca : Collection<ItemDeConferencia>
{
    internal void Reconciliar(IReadOnlyList<ItemDeConferencia> declarados)
    {
        ArgumentNullException.ThrowIfNull(declarados);
        List<ItemDeConferencia> mantidos = [.. declarados.Select(Reaproveitar)];
        Clear();
        foreach (ItemDeConferencia item in mantidos)
        {
            Add(item);
        }
    }

    private ItemDeConferencia Reaproveitar(ItemDeConferencia declarado)
    {
        ItemDeConferencia? vivo = this.FirstOrDefault(candidato => candidato.Chave.Equals(declarado.Chave));
        if (vivo is null)
        {
            return declarado;
        }

        vivo.Assumir(declarado);
        return vivo;
    }
}
