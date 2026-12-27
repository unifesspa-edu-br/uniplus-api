namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

/// <summary>
/// Recusa transitória, na publicação e na retificação, do recurso contra o gabarito da prova, que pede voto por questão e o
/// julgamento ainda não faz. A recusa sai quando o julgamento passar a votar por questão. A banca que impede quem avaliou de julgar
/// o recurso também ainda não se aplica, mas é aceita aqui e só recusada no ato do julgamento.
/// </summary>
internal static class VotacaoDoRecursoAindaNaoAceita
{
    internal static IReadOnlyList<FieldError> Causas(CronogramaDoProcesso cronograma, EtapasDoProcesso etapas)
    {
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(etapas);

        return
        [
            .. QuemJulgaORecurso.Itens(cronograma, etapas)
                .Where(static item => item.Procedimento?.TipoDeDecisao == TipoMotivoDeDecisao.GabaritoDaProva)
                .SelectMany(static item => JulgadoPor(item).Select(julgadoPor => item.Recurso.NasBancas(Recusa(
                    $"O recurso contra o gabarito da prova, na {item.Recurso.Onde}{julgadoPor} ainda não é aceito. Retire o gabarito da prova dos tipos de decisão que o recurso contesta."))))
                .Distinct(),
        ];
    }

    // Uma recusa por banca que julga. Sem banca, ou sem saber quem julga, a recusa sai do mesmo jeito, sem citar banca.
    private static IEnumerable<string> JulgadoPor(QuemJulgaORecurso.ItemJulgado item) =>
        item.Indeterminado || item.Decisao.Julgadoras.Count == 0
            ? [string.Empty]
            : item.Decisao.Julgadoras.Select(static banca => $", julgado pela banca '{banca.Citacao}',");

    private static DomainError Recusa(string mensagem) => new(BancaErrorCodes.VotacaoDoRecursoAindaNaoAceita, mensagem);
}
