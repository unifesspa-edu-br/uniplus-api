namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Desempate;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public static class PendenciasDoDesempate
{
    /// <summary>
    /// As regras do desempate por área do ENEM que dependem do quadro de pesos e da citação repetida, para a
    /// publicação. A forma das áreas e o teto de critérios são regras de declaração: a gravação do desempate e a
    /// reidratação as recusam, e a publicação não as repete.
    /// </summary>
    internal static IReadOnlyList<FieldError> RecusasDosCriteriosDesempate(ConfiguracaoDeclarada configuracao) =>
        [.. RegrasDoDesempate.AnexarAreasAceitas(
            RegrasDoDesempate.ConverterViolacoesEmRecusas(RegrasDoDesempate.ConferirDesempatePorAreaParaPublicar(configuracao)), configuracao.Avaliacao.Classificacao)
            .Select(static recusa => recusa.NoCaminhoDoItem(DimensaoConformidade.Classificacao))];
}
