namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class ListaDasBancasQuePublicam<TLinha> : List<TLinha>
    where TLinha : class
{
    internal void Reconciliar(
        IReadOnlyList<ChaveLocal> chaves,
        Func<TLinha, ChaveLocal> chaveDa,
        Func<ChaveLocal, int, TLinha> criar,
        Action<TLinha, int> reposicionar)
    {
        RemoveAll(linha => !chaves.Contains(chaveDa(linha)));

        for (int indice = 0; indice < chaves.Count; indice++)
        {
            TLinha? existente = this.FirstOrDefault(linha => chaveDa(linha).Equals(chaves[indice]));
            if (existente is null)
            {
                Add(criar(chaves[indice], indice + 1));
            }
            else
            {
                reposicionar(existente, indice + 1);
            }
        }
    }
}
