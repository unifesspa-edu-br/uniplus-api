namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using System.Collections.ObjectModel;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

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

    internal void RecopiarModalidades(IReadOnlyDictionary<string, ModalidadeDaConvocacaoCopiada> vivas)
    {
        foreach (ItemDeConferencia item in this)
        {
            item.RecopiarModalidades(vivas);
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
