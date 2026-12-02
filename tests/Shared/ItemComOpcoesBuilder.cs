namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Regras.Entradas;

internal static class ItemComOpcoesBuilder
{
    internal static DadoColetadoInput Criar(string codigo, params string[] valores)
    {
        return new DadoColetadoInput(codigo, 0, new ApresentacaoDoCampoInput(codigo, "ESCOLHA_UNICA"),
            new RegrasDoCampoInput(new ObrigatoriedadeInput("SEMPRE"), Restricoes:
                [new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new OpcoesCondicionadasInput(valores)])]));
    }
}
