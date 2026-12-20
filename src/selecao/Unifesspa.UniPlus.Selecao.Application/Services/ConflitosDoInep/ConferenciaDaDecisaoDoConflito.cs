namespace Unifesspa.UniPlus.Selecao.Application.Services.ConflitosDoInep;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

internal static class ConferenciaDaDecisaoDoConflito
{
    internal static IReadOnlyList<FieldError> Conferir(ConflitoDoRetornoDoInep? conflito, Guid curso, int numeroDaLinha, bool escolhaRepetida, IReadOnlySet<int> linhasEliminadas)
    {
        List<FieldError> recusas = [];
        if (conflito?.CursosAtuais.Contains(curso) != true || !conflito.Linhas.Any(linha => linha.Avaliacoes.Any(avaliacao => avaliacao.OfertaCursoId == curso)))
            return [Recusa(NotasDoEnemErrorCodes.ConflitoNaoEncontrado, "O conflito não foi encontrado.")];
        if (!conflito.Vigente)
            recusas.Add(Recusa(NotasDoEnemErrorCodes.ConflitoDeImportacaoQueNaoVale, "O conflito pertence a uma importação que já não vale para esta inscrição."));
        if (!conflito.Linhas.Any(linha => linha.NumeroDaLinha == numeroDaLinha && linha.Avaliacoes.Any(avaliacao => avaliacao.OfertaCursoId == curso)))
            recusas.Add(new("numeroDaLinha", new DomainError(NotasDoEnemErrorCodes.LinhaForaDoConflito, "A linha informada não foi avaliada neste curso para este conflito.")));
        else
            ConferirEscolha(recusas, numeroDaLinha, escolhaRepetida, linhasEliminadas);
        return recusas;
    }

    private static void ConferirEscolha(List<FieldError> recusas, int numeroDaLinha, bool escolhaRepetida, IReadOnlySet<int> linhasEliminadas)
    {
        if (linhasEliminadas.Contains(numeroDaLinha))
            recusas.Add(new("numeroDaLinha", new DomainError(NotasDoEnemErrorCodes.LinhaEliminadaNoCurso, "A linha informada foi eliminada neste curso pelas regras do processo; escolha outra linha que concorra nele.")));
        if (escolhaRepetida)
            recusas.Add(Recusa(NotasDoEnemErrorCodes.EscolhaRepetida, "Esta escolha já é a decisão vigente deste curso."));
    }

    private static FieldError Recusa(string codigo, string mensagem) => new(Field: null, new DomainError(codigo, mensagem));
}
