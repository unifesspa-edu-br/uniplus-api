namespace Unifesspa.UniPlus.Selecao.Application.Events.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

public static class DecisaoDeRecursoSobreNotaHandler
{
    public static async Task Handle(DecisaoDeRecursoSobreNotaEvent recebido, IProcessoSeletivoRepository processos,
        INotasDaDecisaoDeRecurso repositorio, LeituraDoContextoDasNotas leitura, IUnitOfWork unidade, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(recebido);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(repositorio);
        ArgumentNullException.ThrowIfNull(leitura);
        ArgumentNullException.ThrowIfNull(unidade);
        await processos.TravarSemImpedirLinhasFilhasAsync(recebido.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (await repositorio.JaProcessadaAsync(recebido.DecisaoId, cancellationToken).ConfigureAwait(false)) return;
        await ProcessarAsync(recebido, repositorio, leitura, unidade, cancellationToken).ConfigureAwait(false);
    }

    private static async Task ProcessarAsync(DecisaoDeRecursoSobreNotaEvent recebido, INotasDaDecisaoDeRecurso repositorio,
        LeituraDoContextoDasNotas leitura, IUnitOfWork unidade, CancellationToken cancellationToken)
    {
        JulgamentoDeRecurso julgamento = await repositorio.ObterJulgamentoAsync(recebido.ProcessoSeletivoId, recebido.JulgamentoId, cancellationToken)
            .ConfigureAwait(false) ?? throw new InvalidOperationException("Julgamento de recurso não encontrado.");
        DecisaoDeRecurso decisao = julgamento.Decisao is { } d && d.Id == recebido.DecisaoId ? d
            : throw new InvalidOperationException("Decisão de recurso não encontrada no julgamento.");
        PropostaDoJulgamento proposta = julgamento.Propostas.Single(p => p.Id == decisao.PropostaId);
        NotasDaDecisaoDeRecurso notas = decisao.Sentido == SentidoDoMotivo.Favoravel
            ? await ApurarAsync(recebido, julgamento, proposta, leitura, cancellationToken).ConfigureAwait(false) : new([], []);
        repositorio.Adicionar(notas, DecisaoComNotaProcessada.Registrar(decisao.Id));
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<NotasDaDecisaoDeRecurso> ApurarAsync(DecisaoDeRecursoSobreNotaEvent recebido,
        JulgamentoDeRecurso julgamento, PropostaDoJulgamento proposta, LeituraDoContextoDasNotas leitura, CancellationToken cancellationToken)
    {
        Result<ContextoDasNotasDaProposta> contexto = await leitura.LerAsync(recebido.ProcessoSeletivoId, julgamento.InscricaoId,
            recebido.DecididaEm, cancellationToken).ConfigureAwait(false);
        if (contexto.IsFailure) throw new InvalidOperationException(contexto.Error!.Message);
        if (contexto.Value!.Impedimento is { } impedimento) throw new InvalidOperationException(impedimento.Message);
        return NotasDaDecisaoDeRecurso.Apurar(julgamento, proposta, contexto.Value!);
    }
}
