namespace Unifesspa.UniPlus.Selecao.Application.Events.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// O recurso recebido abre o julgamento das decisões que contesta e o encaminha à banca, quando o edital indica uma só. A mesma
/// mensagem pode chegar mais de uma vez: em sequência, a segunda não acha decisão pendente; ao mesmo tempo, uma grava e a outra
/// viola a chave única do banco, falha inteira e é repetida. O mesmo vale para dois recursos que chegam juntos ao mesmo julgamento
/// ainda sem banca, porque o número do encaminhamento não se repete nele.
/// </summary>
public static class RecursoApresentadoHandler
{
    public static async Task Handle(
        RecursoApresentadoEvent recebido,
        IProcessoSeletivoRepository processos,
        AberturaDoJulgamento abertura,
        EncaminhamentoDosRecursos encaminhamento,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recebido);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(abertura);
        ArgumentNullException.ThrowIfNull(encaminhamento);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        // Compartilhada, para que o envio de outro recurso do processo não espere: a exclusiva poria na fila quem recorre no fim do prazo.
        await processos.TravarParaLeituraAsync(recebido.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<JulgamentoDeRecurso> emCurso = await abertura
            .AbrirAsync(recebido.ProcessoSeletivoId, recebido.RecursoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<RecursoEmEspera> esperas = await encaminhamento.EncaminharAsync(recebido.ProcessoSeletivoId, emCurso, cancellationToken).ConfigureAwait(false);
        encaminhamento.RegistrarEsperas(esperas);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
    }
}
