namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Commands;

/// <summary>Reconhece, na gravação, que outra pessoa mudou antes a atribuição do mesmo cadastro.</summary>
internal static class DisputaPeloCadastro
{
    private const string PrimeiraAtribuicao = "ux_atribuicoes_da_avaliacao_primeira";
    private const string AtribuicaoJaSucedida = "ux_atribuicoes_da_avaliacao_anterior";

    // A avaliação só muda quando passa a alguém: a versão da linha alterada, a segunda primeira atribuição e a segunda sucessora da mesma
    // atribuição são a mesma disputa perdida.
    internal static bool Perdida(Exception excecao) => OptimisticConcurrencyViolation.Is(excecao) ||
        ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao) is PrimeiraAtribuicao or AtribuicaoJaSucedida;
}
