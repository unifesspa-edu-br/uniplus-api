namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;

internal static class ItemComOpcoesBuilder
{
    internal static DadoColetadoInput Criar(string codigo, params string[] valores)
    {
        DadoColetadoInput item = ConjuntoBasicoDaInscricao.Itens.Single(i => i.DadoCodigo == codigo);
        return item with { Regras = item.Regras! with { Restricoes = [new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new OpcoesCondicionadasInput(valores)])] } };
    }
}
