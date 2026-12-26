namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Publicacao;
using Domain.ProcessosSeletivos.Retificacao;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>
/// Congela uma versão de configuração, na ordem de recusa que a publicação e a retificação de ato único compartilham: a conferência do estado e da precondição do <c>If-Match</c>, o instante único da operação, o ato e o documento, a conferência
/// da configuração (<see cref="ConferenciaDaConfiguracaoAoCongelar"/>), a montagem do pedido, a transição do agregado e a
/// gravação. O que difere entre as operações é a <see cref="OrigemDoCongelamento"/> e a transição que o handler passa. O
/// handler carrega o agregado com bloqueio e confere o que precede a base.
/// </summary>
public sealed class CongelamentoDaVersao(
    ConferenciaDoAtoEDoDocumento atoEDocumento,
    ConferenciaDaConfiguracaoAoCongelar conferencia,
    MontagemDoCongelamento montagem,
    GravacaoDaVersaoCongelada gravacao,
    AplicacaoDoDocumentoDaRetificacao aplicacao,
    IUnitOfWork unitOfWork,
    IMotivoDeDecisaoDoProcessoRepository motivos)
{
    /// <summary>
    /// A cópia refeita dos dados do item e a mudança que a operação aplica ao processo (os períodos, na retificação) alteram o agregado rastreado antes da
    /// conferência da configuração; a recusa não devolve exceção, então o que elas mudaram não pode ir para o banco: o rastreamento é descartado (ADR-0119).
    /// </summary>
    internal async Task<(Result Resposta, IEnumerable<object> Eventos)> CongelarAsync(
        ProcessoSeletivo processo,
        EditalDeclarado edital,
        DadosDoAto? atoInformado,
        OrigemDoCongelamento origem,
        Func<PedidoDeCongelamento, Task<Result<VersaoConfiguracao>>> transicao,
        CancellationToken cancellationToken)
    {
        (Result Resposta, IEnumerable<object> Eventos) resultado = await TentarCongelarAsync(
            processo, edital, atoInformado, origem, transicao, cancellationToken).ConfigureAwait(false);
        if (resultado.Resposta.IsFailure)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
        }

        return resultado;
    }

    // O estado recusado é conflito e impede todo o resto, e a precondição só se confere com o estado aceito; o documento e o tipo do ato, quando recusados, impedem a conferência da configuração.
    private async Task<(Result Resposta, IEnumerable<object> Eventos)> TentarCongelarAsync(
        ProcessoSeletivo processo,
        EditalDeclarado edital,
        DadosDoAto? atoInformado,
        OrigemDoCongelamento origem,
        Func<PedidoDeCongelamento, Task<Result<VersaoConfiguracao>>> transicao,
        CancellationToken cancellationToken)
    {
        Result precondicao = origem.ConferirEstadoEPrecondicao(processo);
        if (precondicao.IsFailure)
        {
            return (precondicao, []);
        }

        return await ConferirAtoAsync(processo, edital, atoInformado, origem, transicao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(Result Resposta, IEnumerable<object> Eventos)> ConferirAtoAsync(
        ProcessoSeletivo processo, EditalDeclarado edital, DadosDoAto? atoInformado, OrigemDoCongelamento origem,
        Func<PedidoDeCongelamento, Task<Result<VersaoConfiguracao>>> transicao, CancellationToken cancellationToken)
    {
        if (origem is PrimeiraPublicacao)
        {
            edital = await atoEDocumento.ComAnexosGuardadosAsync(processo.Id, edital, cancellationToken).ConfigureAwait(false);
        }

        Result<AtoEDocumentoConferidos> ato = await atoEDocumento
            .ConferirAsync(processo.Id, edital, atoInformado, origem, cancellationToken, processo)
            .ConfigureAwait(false);

        return ato.IsFailure
            ? (Result.ValidationFailure(ato.Errors), [])
            : await ConferirTransitarEGravarAsync(processo, edital, ato.Value, origem, transicao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(Result Resposta, IEnumerable<object> Eventos)> ConferirTransitarEGravarAsync(
        ProcessoSeletivo processo,
        EditalDeclarado edital,
        AtoEDocumentoConferidos ato,
        OrigemDoCongelamento origem,
        Func<PedidoDeCongelamento, Task<Result<VersaoConfiguracao>>> transicao,
        CancellationToken cancellationToken)
    {
        Result<OrigemDoCongelamento> aplicada = await origem.AplicarAoProcessoAsync(aplicacao, processo, ato.Publicacao, cancellationToken).ConfigureAwait(false);
        if (aplicada.IsFailure)
        {
            return (Result.ValidationFailure([.. ato.RecusasDaReferencia, .. aplicada.Errors]), []);
        }

        origem = aplicada.Value!;
        Result<ConfiguracaoConferida> conferida = await conferencia
            .ConferirAsync(processo, edital, ato, origem, cancellationToken).ConfigureAwait(false);

        return conferida.IsFailure || ato.RecusasDaReferencia.Count > 0
            ? (Result.ValidationFailure([.. ato.RecusasDaReferencia, .. conferida.Errors]), [])
            : await TransitarEGravarAsync(processo, ato, origem, conferida.Value!, transicao, cancellationToken).ConfigureAwait(false);
    }

    // A transição reaplica a conferência do estado como guarda, inalcançável depois dela: sua falha não é a recusa da configuração.
    private async Task<(Result Resposta, IEnumerable<object> Eventos)> TransitarEGravarAsync(
        ProcessoSeletivo processo,
        AtoEDocumentoConferidos ato,
        OrigemDoCongelamento origem,
        ConfiguracaoConferida conferida,
        Func<PedidoDeCongelamento, Task<Result<VersaoConfiguracao>>> transicao,
        CancellationToken cancellationToken)
    {
        Result<VersaoConfiguracao> versao = await transicao(montagem.Montar(conferida, ato.Publicacao.Instante)).ConfigureAwait(false);

        if (versao.IsFailure) return (Result.Failure(versao.Error!), []);
        await AdicionarMotivosAsync(origem, processo.Id, conferida.MotivosQueSaem ?? [], cancellationToken).ConfigureAwait(false);
        return await gravacao.GravarAsync(processo, versao.Value!, ato, conferida.Entrada.Dados, origem.Retificacao, cancellationToken).ConfigureAwait(false);
    }
    private async Task AdicionarMotivosAsync(OrigemDoCongelamento origem, Guid processoId, IReadOnlyList<MotivoComLugar> motivosQueSaem, CancellationToken cancellationToken)
    {
        if (motivosQueSaem.Count > 0)
        {
            IReadOnlyList<MotivoDeDecisaoDoProcesso> atuais = await motivos.ListarEscolhaAtualAsync(processoId, cancellationToken).ConfigureAwait(false);
            foreach (MotivoDeDecisaoDoProcesso atual in atuais.Where(m => motivosQueSaem.Any(s => s.Corresponde(m))))
                atual.SairNaVersao(origem.NumeroDaVersaoQueNasce);
        }
        foreach (MotivoEscolhidoComOrigem motivo in origem.MotivosAGravar)
            await motivos
                .AdicionarAsync(motivo.Escolhido.ParaOProcesso(processoId), cancellationToken).ConfigureAwait(false);
    }
}

