namespace Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Commands;

/// <summary>Reconhece, na gravação, que outra pessoa mudou antes a atribuição do mesmo cadastro ou do mesmo recurso.</summary>
internal static class DisputaPeloCadastro
{
    private const string PrimeiraAtribuicao = "ux_atribuicoes_da_avaliacao_primeira";
    private const string AtribuicaoJaSucedida = "ux_atribuicoes_da_avaliacao_anterior";

    private const string PrimeiraAtribuicaoDoRecurso = "ux_atribuicoes_do_julgamento_primeira";
    private const string AtribuicaoDoRecursoJaSucedida = "ux_atribuicoes_do_julgamento_anterior";

    // A avaliação só muda quando passa a alguém: a versão da linha alterada, a segunda primeira atribuição e a segunda sucessora da mesma
    // atribuição são a mesma disputa perdida. O julgamento não muda de versão; no recurso valem só as duas últimas.
    internal static bool Perdida(Exception excecao) => OptimisticConcurrencyViolation.Is(excecao) ||
        ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao) is PrimeiraAtribuicao or AtribuicaoJaSucedida
            or PrimeiraAtribuicaoDoRecurso or AtribuicaoDoRecursoJaSucedida;
}
