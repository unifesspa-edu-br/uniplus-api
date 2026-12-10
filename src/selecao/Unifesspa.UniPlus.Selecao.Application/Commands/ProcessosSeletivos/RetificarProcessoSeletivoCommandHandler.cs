namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.LeituraDoDocumento;
using Domain.ProcessosSeletivos.Retificacao;

using Kernel.Results;

using Services;
using Services.DocumentoDaConfiguracao;
using Services.Retificacao;

/// <summary>
/// Handler convention-based do <see cref="RetificarProcessoSeletivoCommand"/> (UNI-REQ-0019, ADR-0101, ADR-0005, ADR-0174). A ordem
/// das recusas é a do contrato: o documento ausente e a forma dele e a dos ciclos novos, acumuladas, antes do bloqueio; o bloqueio da linha do processo; o estado e o
/// <c>If-Match</c>, lidos depois da espera; e então o congelamento, que aplica os períodos do documento ao processo, confere e grava
/// a versão nova. Devolve o ETag da versão que nasceu. Cascading messages: o <see cref="Domain.Events.ProcessoPublicadoEvent"/> só
/// é drenado depois do <c>SaveChanges</c> bem-sucedido.
/// </summary>
public static class RetificarProcessoSeletivoCommandHandler
{
    private const string CampoDaConfiguracao = "configuracao";

    public static async Task<(Result<string> Resposta, IEnumerable<object> Eventos)> Handle(
        RetificarProcessoSeletivoCommand command,
        IProcessoSeletivoRepository processoSeletivoRepository,
        CongelamentoDaVersao congelamento,
        LeituraDaBaseDaRetificacao leituraDaBase,
        LeituraDoPedidoDaRetificacao leituraDoPedido,
        ComparacaoComAVersaoBase comparacao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processoSeletivoRepository);
        ArgumentNullException.ThrowIfNull(congelamento);
        ArgumentNullException.ThrowIfNull(leituraDaBase);
        ArgumentNullException.ThrowIfNull(leituraDoPedido);
        ArgumentNullException.ThrowIfNull(comparacao);

        return await RetificarAsync(
            command, new(processoSeletivoRepository, congelamento, leituraDaBase, leituraDoPedido, comparacao), cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<string> Resposta, IEnumerable<object> Eventos)> RetificarAsync(
        RetificarProcessoSeletivoCommand command, ServicosDaRetificacao servicos, CancellationToken cancellationToken)
    {
        Result<DocumentoLido> documento = LerODocumento(command, servicos.LeituraDoPedido);
        Result<CiclosNovosDeclarados> ciclosNovos = CiclosNovosDoPedido.Ler(command.CiclosNovos);
        if (documento.IsFailure || ciclosNovos.IsFailure)
        {
            return (await FormaRecusadaAsync(command, documento, ciclosNovos, servicos.LeituraDoPedido, cancellationToken).ConfigureAwait(false), []);
        }

        ProcessoSeletivo? processo = await servicos.Processos.ObterParaMutacaoAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);

        return processo is null
            ? (Result<string>.Failure(AcessoAoProcesso.NaoEncontrado()), [])
            : await RetificarOProcessoAsync(processo, command, new(documento.Value!, ciclosNovos.Value!), servicos, cancellationToken).ConfigureAwait(false);
    }

    // Quem recusa a forma recusa junto o que do edital não depende dela: as ausências e as recusas dos valores presentes. Os
    // anexos herdados vêm da versão corrente quando legíveis. Os prazos dependem do processo e da trava, que a forma recusada não espera.
    private static async Task<Result<string>> FormaRecusadaAsync(
        RetificarProcessoSeletivoCommand command,
        Result<DocumentoLido> documento,
        Result<CiclosNovosDeclarados> ciclosNovos,
        LeituraDoPedidoDaRetificacao leituraDoPedido,
        CancellationToken cancellationToken) =>
        Result<string>.ValidationFailure(
            [.. documento.Errors, .. ciclosNovos.Errors, .. await leituraDoPedido.RecusasDoEditalAsync(command, cancellationToken).ConfigureAwait(false)]);

    private static Result<DocumentoLido> LerODocumento(RetificarProcessoSeletivoCommand command, LeituraDoPedidoDaRetificacao leitura) =>
        command.Configuracao is null
            ? Result<DocumentoLido>.ValidationFailure([new FieldError(
                CampoDaConfiguracao, new DomainError(CodigosDeValidacao.Obrigatorio, "Informe o documento da configuração com as alterações da retificação."))])
            : leitura.LerODocumento(command.Configuracao);

    private static async Task<(Result<string> Resposta, IEnumerable<object> Eventos)> RetificarOProcessoAsync(
        ProcessoSeletivo processo,
        RetificarProcessoSeletivoCommand command,
        PedidoLido lido,
        ServicosDaRetificacao servicos,
        CancellationToken cancellationToken)
    {
        Result<BaseDaRetificacao> baseLida = await servicos.LeituraDaBase
            .DaVersaoPublicadaAsync(processo, command.Motivo, command.Precondicao, cancellationToken)
            .ConfigureAwait(false);
        if (baseLida.IsFailure)
        {
            return (Result<string>.ValidationFailure(baseLida.Errors), []);
        }

        (Result resposta, IEnumerable<object> eventos) = await CongelarAsync(processo, command, lido, baseLida.Value!, servicos, cancellationToken).ConfigureAwait(false);

        return resposta.IsSuccess
            ? (await ETagDaVersaoNovaAsync(processo, servicos, cancellationToken).ConfigureAwait(false), eventos)
            : (Result<string>.ValidationFailure(resposta.Errors), eventos);
    }

    private static async Task<(Result Resposta, IEnumerable<object> Eventos)> CongelarAsync(
        ProcessoSeletivo processo,
        RetificarProcessoSeletivoCommand command,
        PedidoLido lido,
        BaseDaRetificacao baseDaRetificacao,
        ServicosDaRetificacao servicos,
        CancellationToken cancellationToken)
    {
        AlteracoesDoDocumento alteracoes = servicos.Comparacao.Comparar(baseDaRetificacao.VersaoVigente, lido.Documento.Documento);
        DeclaracoesDoDocumento declaracoes = DeclaracoesDoDocumentoLidas.De(lido.Documento.Documento);
        DocumentoDaRetificacao doDocumento = DocumentoDaRetificacao.DoProcesso(
            alteracoes, PeriodosRetificados.Das(declaracoes), processo, declaracoes, lido.Documento.Documento);

        return await servicos.Congelamento.CongelarAsync(
            processo, command.Edital, command.Ato, new RetificacaoPeloDocumento(baseDaRetificacao, doDocumento, lido.CiclosNovos),
            pedido => Task.FromResult(processo.Retificar(pedido, baseDaRetificacao.VersaoVigente, baseDaRetificacao.Motivo)),
            cancellationToken).ConfigureAwait(false);
    }

    // A versão que a retificação gravou é a de maior número do processo, lida na mesma transação que a gravou.
    private static async Task<Result<string>> ETagDaVersaoNovaAsync(
        ProcessoSeletivo processo, ServicosDaRetificacao servicos, CancellationToken cancellationToken)
    {
        VersaoConfiguracao versao = await servicos.Processos.ObterVersaoAtualAsync(processo.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("A retificação gravou a versão nova, e o processo não a devolve.");

        return Result<string>.Success(versao.ETag);
    }

    // O que do pedido se confere antes do bloqueio: o documento e os ciclos novos, já com a forma conferida.
    private sealed record PedidoLido(DocumentoLido Documento, CiclosNovosDeclarados CiclosNovos);

    private sealed record ServicosDaRetificacao(
        IProcessoSeletivoRepository Processos,
        CongelamentoDaVersao Congelamento,
        LeituraDaBaseDaRetificacao LeituraDaBase,
        LeituraDoPedidoDaRetificacao LeituraDoPedido,
        ComparacaoComAVersaoBase Comparacao);
}
