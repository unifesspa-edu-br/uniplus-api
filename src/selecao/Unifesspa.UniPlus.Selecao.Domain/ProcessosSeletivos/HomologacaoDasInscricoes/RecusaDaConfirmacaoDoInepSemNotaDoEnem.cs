namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A recusa da condição de confirmação do INEP numa regra de processo sem etapa com a nota do ENEM.</summary>
public static class RecusaDaConfirmacaoDoInepSemNotaDoEnem
{
    /// <param name="posicaoDaFase">Posição da fase no cronograma, a partir de zero.</param>
    /// <param name="citacaoDaFase">Como a fase é citada ao autor do edital.</param>
    /// <param name="alternativa">Posição da alternativa na regra, a partir de zero.</param>
    /// <param name="condicao">Posição da condição na alternativa, a partir de zero.</param>
    public static FieldError Criar(int posicaoDaFase, CitacaoDaFase citacaoDaFase, int alternativa, int condicao)
    {
        ArgumentNullException.ThrowIfNull(citacaoDaFase);
        return CronogramaDoProcesso.NaFase(
            posicaoDaFase,
            $"regraDeHomologacao.alternativas[{alternativa}].condicoes[{condicao}].tipo",
            new DomainError(
                HomologacaoDasInscricoesErrorCodes.ConfirmacaoDoInepSemNotaDoEnem,
                $"A condição de confirmação do INEP (condição {condicao + 1} da alternativa {alternativa + 1} da fase {citacaoDaFase}) só vale com a nota do ENEM, mas o processo não tem etapa com essa nota. Retifique o edital: retire a condição ou inclua uma etapa com a nota do ENEM."));
    }
}
