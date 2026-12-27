namespace Unifesspa.UniPlus.Selecao.Application.Events.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Events;

public static class DecisaoDeRecursoSobreNotaHandler
{
    public static async Task Handle(DecisaoDeRecursoSobreNotaEvent recebido, AplicacaoDaDecisaoSobreNota aplicacao,
        IUnitOfWork unidade, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recebido);
        ArgumentNullException.ThrowIfNull(aplicacao);
        ArgumentNullException.ThrowIfNull(unidade);
        ResultadoDaAplicacaoDaNota resultado = await aplicacao.AplicarAsync(recebido.ProcessoSeletivoId, recebido.JulgamentoId,
            recebido.DecisaoId, cancellationToken).ConfigureAwait(false);
        if (resultado.Situacao == SituacaoDaAplicacaoDaNota.Impedida) throw new InvalidOperationException(resultado.Impedimento!.Message);
        if (resultado.Situacao == SituacaoDaAplicacaoDaNota.Aplicada) await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
    }
}
