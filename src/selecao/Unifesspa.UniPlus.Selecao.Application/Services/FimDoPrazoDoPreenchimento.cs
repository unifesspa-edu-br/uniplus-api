namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Abstractions;

using Convocacoes;

using Domain.Interfaces;
using Domain.ProcessosSeletivos.Formularios;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Ingresso.Contracts;

/// <summary>
/// O fim do prazo que vale para um envio: na inscrição, o do formulário na versão atual do processo; na convocação, o da chamada dela,
/// na versão que a chamada fixou.
/// </summary>
public sealed class FimDoPrazoDoPreenchimento(PrazoDoFormularioResolver daInscricao, IConvocacaoReader convocacoes,
    IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs)
{
    /// <summary>
    /// Nulo quando o formulário não tem fim ou a convocação não existe mais. Na convocação, trava o processo antes de ler o período,
    /// para a prorrogação da chamada não mudar o fim entre a leitura e a gravação (ADR-0187).
    /// </summary>
    public Task<DateTimeOffset?> ObterAsync(ContextoDoEncerramento contexto, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        return contexto.ConvocacaoId is { } convocacao
            ? DaConvocacaoAsync(contexto, convocacao, cancellationToken)
            : DaInscricaoAsync(contexto, cancellationToken);
    }

    private async Task<DateTimeOffset?> DaInscricaoAsync(ContextoDoEncerramento contexto, CancellationToken cancellationToken)
    {
        Result<IReadOnlyDictionary<CodigoDoFormulario, JanelaDeTempo>> prazos =
            await daInscricao.PrazosAsync(contexto.ProcessoId, cancellationToken).ConfigureAwait(false);
        return prazos.IsFailure
            ? throw NaoResolvido(contexto, prazos.Error)
            : prazos.Value!.FirstOrDefault(p => p.Key.Valor == contexto.FormularioCodigo).Value?.Fim;
    }

    private async Task<DateTimeOffset?> DaConvocacaoAsync(ContextoDoEncerramento contexto, Guid convocacaoId, CancellationToken cancellationToken)
    {
        await processos.TravarParaLeituraAsync(contexto.ProcessoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ConvocacaoView> daPessoa = await convocacoes.DaInscricaoAsync(contexto.InscricaoId, cancellationToken).ConfigureAwait(false);
        if (daPessoa.SingleOrDefault(c => c.Id == convocacaoId) is not { } convocacao)
        {
            return null;
        }

        VersoesDoProcessoLidas versoes = await VersoesDoProcessoLidas
            .DoProcessoAsync(processos, codecs, contexto.ProcessoId, cancellationToken).ConfigureAwait(false);
        Result<ConvocacaoDaPessoa> lida = FormulariosDaConvocacao.De(convocacao, versoes);
        return lida.IsFailure
            ? throw NaoResolvido(contexto, lida.Error)
            : lida.Value!.Formularios.FirstOrDefault(f => f.Formulario.Codigo.Valor == contexto.FormularioCodigo)?.Prazo.Fim;
    }

    private static InvalidOperationException NaoResolvido(ContextoDoEncerramento contexto, DomainError? erro) =>
        new($"Não foi possível resolver os prazos do processo {contexto.ProcessoId}: {erro}");
}
