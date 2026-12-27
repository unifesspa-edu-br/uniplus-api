namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>
/// Aplica às notas uma decisão de recurso já registrada, uma única vez. A decisão desfavorável só é marcada como processada.
/// </summary>
/// <remarks>Trava o processo antes de conferir se a decisão já foi processada. Não autoriza e não salva: quem chama salva.</remarks>
public sealed class AplicacaoDaDecisaoSobreNota(
    IProcessoSeletivoRepository processos, INotasDaDecisaoDeRecurso repositorio, LeituraDoContextoDasNotas leitura)
{
    internal async Task<ResultadoDaAplicacaoDaNota> AplicarAsync(Guid processoId, Guid julgamentoId, Guid decisaoId, CancellationToken cancellationToken)
    {
        await processos.TravarSemImpedirLinhasFilhasAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (await repositorio.JaProcessadaAsync(decisaoId, cancellationToken).ConfigureAwait(false)) return ResultadoDaAplicacaoDaNota.JaProcessada();
        JulgamentoDeRecurso julgamento = await repositorio.ObterJulgamentoAsync(processoId, julgamentoId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Julgamento de recurso não encontrado.");
        DecisaoDeRecurso decisao = julgamento.Decisao is { } d && d.Id == decisaoId ? d
            : throw new InvalidOperationException("Decisão de recurso não encontrada no julgamento.");
        return await AplicarAsync(julgamento, decisao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ResultadoDaAplicacaoDaNota> AplicarAsync(JulgamentoDeRecurso julgamento, DecisaoDeRecurso decisao, CancellationToken ct)
    {
        PropostaDoJulgamento proposta = julgamento.Propostas.Single(p => p.Id == decisao.PropostaId);
        NotasDaDecisaoDeRecurso notas = new([], []);
        if (decisao.Sentido == SentidoDoMotivo.Favoravel)
        {
            Result<ContextoDasNotasDaProposta> contexto = await LerContextoAsync(julgamento, decisao, ct).ConfigureAwait(false);
            if (contexto.IsFailure) return ResultadoDaAplicacaoDaNota.Impedida(contexto.Error!);
            if (contexto.Value!.Impedimento is { } impedimento) return ResultadoDaAplicacaoDaNota.Impedida(impedimento);
            notas = Apurar(julgamento, proposta, contexto.Value);
        }
        repositorio.Adicionar(notas, DecisaoComNotaProcessada.Registrar(decisao.Id));
        return ResultadoDaAplicacaoDaNota.Aplicada();
    }

    private async Task<Result<ContextoDasNotasDaProposta>> LerContextoAsync(JulgamentoDeRecurso julgamento, DecisaoDeRecurso decisao, CancellationToken ct)
    {
        try { return await leitura.LerAsync(julgamento.ProcessoSeletivoId, julgamento.InscricaoId, decisao.DecididaEm, ct).ConfigureAwait(false); }
        catch (KeyNotFoundException excecao) { throw new FalhaTecnicaNaAplicacaoDaNotaException(excecao); }
    }

    private static NotasDaDecisaoDeRecurso Apurar(JulgamentoDeRecurso julgamento, PropostaDoJulgamento proposta, ContextoDasNotasDaProposta contexto)
    {
        try { return NotasDaDecisaoDeRecurso.Apurar(julgamento, proposta, contexto); }
        catch (KeyNotFoundException excecao) { throw new FalhaTecnicaNaAplicacaoDaNotaException(excecao); }
        catch (ArgumentException excecao) { throw new FalhaTecnicaNaAplicacaoDaNotaException(excecao); }
        catch (InvalidOperationException excecao) { throw new FalhaTecnicaNaAplicacaoDaNotaException(excecao); }
    }
}
