namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using System.Collections.ObjectModel;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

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
