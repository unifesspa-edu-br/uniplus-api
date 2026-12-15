namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using System.Collections.ObjectModel;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class ListaDeModalidadesDaBanca : Collection<ModalidadeDaConvocacaoCopiada>
{
    internal void Reconciliar(IReadOnlyList<ModalidadeDaConvocacaoCopiada> declaradas)
    {
        ArgumentNullException.ThrowIfNull(declaradas);
        List<ModalidadeDaConvocacaoCopiada> mantidas = [.. declaradas.Select(Reaproveitar)];
        Clear();
        for (int indice = 0; indice < mantidas.Count; indice++)
        {
            ModalidadeDaConvocacaoCopiada modalidade = mantidas[indice];
            modalidade.Posicionar(indice + 1);
            Add(modalidade);
        }
    }

    internal void RecopiarOrigens(IReadOnlyDictionary<string, ModalidadeDaConvocacaoCopiada> cadastro)
    {
        ArgumentNullException.ThrowIfNull(cadastro);
        foreach (ModalidadeDaConvocacaoCopiada modalidade in this.Where(modalidade => cadastro.ContainsKey(modalidade.Codigo)))
        {
            modalidade.AssumirOrigem(cadastro[modalidade.Codigo]);
        }
    }

    private ModalidadeDaConvocacaoCopiada Reaproveitar(ModalidadeDaConvocacaoCopiada declarada)
    {
        ModalidadeDaConvocacaoCopiada? viva = this.FirstOrDefault(candidata => string.Equals(candidata.Codigo, declarada.Codigo, StringComparison.Ordinal));
        if (viva is null)
        {
            return ModalidadeDaConvocacaoCopiada.Criar(declarada.Codigo, declarada.OrigemId);
        }

        viva.AssumirOrigem(declarada);
        return viva;
    }
}
