namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;

internal static class ItemComOpcoesBuilder
{
    internal static FatoColetadoInput Criar(string codigo, params string[] valores)
    {
        FatoColetadoInput item = ConjuntoBasicoDaInscricao.Itens.Single(i => i.FatoCodigo == codigo);
        return item with { Regras = item.Regras! with { Restricoes = [new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new OpcoesCondicionadasInput(valores)])] } };
    }
}
