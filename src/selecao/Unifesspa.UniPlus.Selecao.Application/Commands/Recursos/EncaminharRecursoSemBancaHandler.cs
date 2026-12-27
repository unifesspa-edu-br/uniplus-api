namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static class EncaminharRecursoSemBancaHandler
{
    public static async Task Handle(EncaminharRecursoSemBanca mensagem, IProcessoSeletivoRepository processos,
        IJulgamentosDeRecurso julgamentos, EncaminhamentoDosRecursos encaminhamento, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mensagem);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(julgamentos);
        ArgumentNullException.ThrowIfNull(encaminhamento);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        await processos.TravarParaLeituraAsync(mensagem.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        JulgamentoDeRecurso? julgamento = await julgamentos.ObterParaEncaminharAsync(mensagem.ProcessoSeletivoId, mensagem.JulgamentoId, cancellationToken).ConfigureAwait(false);
        if (julgamento is null || julgamento.EncaminhamentoAtual is not null || julgamento.Decisao is not null) { return; }
        // A rotina se repete a cada intervalo, e o aviso já saiu quando o recurso chegou.
        await encaminhamento.EncaminharAsync(mensagem.ProcessoSeletivoId, [julgamento], cancellationToken).ConfigureAwait(false);
        // Se outra pessoa encaminhar durante a espera pela trava, a chave do número recusa a gravação; a mensagem se repete e termina.
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
    }
}
