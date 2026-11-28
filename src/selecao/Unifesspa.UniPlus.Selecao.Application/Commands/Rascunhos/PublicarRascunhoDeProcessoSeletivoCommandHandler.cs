namespace Unifesspa.UniPlus.Selecao.Application.Commands.Rascunhos;

using Kernel.Results;

using ProcessosSeletivos;

using Services;
using Services.Rascunhos;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

/// <summary>
/// Handler do <see cref="PublicarRascunhoDeProcessoSeletivoCommand"/>. A ordem é a do contrato: a trava da linha, a permissão de
/// publicar na unidade atual e a revisão, o instante lido uma só vez, a leitura do documento e o nascimento do processo em memória, o
/// congelamento da versão 1 com a conferência única e, só depois de tudo conferido, a transição, o registro do processo e a
/// remoção do rascunho numa gravação única. A permissão antes do corpo e o <c>If-Match</c> ausente são recusas do contrato HTTP, que
/// vêm antes do comando. A recusa depois da gravação descarta o rastreamento e deixa o rascunho intacto (ADR-0119); o handler
/// devolve os eventos do processo e a cópia dos documentos do ato ao acervo.
/// </summary>
public static class PublicarRascunhoDeProcessoSeletivoCommandHandler
{
    public static async Task<(Result Resposta, IEnumerable<object> Eventos)> Handle(
        PublicarRascunhoDeProcessoSeletivoCommand command,
        BloqueioDoRascunhoDeProcessoSeletivo bloqueio,
        LeituraDoInstanteDoComando instantes,
        ConfiguracaoDoRascunhoAPublicar configuracao,
        CongelamentoDaVersao congelamento,
        NascimentoDoProcessoPublicado nascimento,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(bloqueio);
        ArgumentNullException.ThrowIfNull(instantes);
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(congelamento);
        ArgumentNullException.ThrowIfNull(nascimento);

        Result<RascunhoDeProcessoSeletivo> rascunho = await bloqueio
            .BloquearEConferirAsync(command.Id, command.Precondicao, PermissaoSelecao.ProcessosPublicar, cancellationToken).ConfigureAwait(false);
        Result<InstanteDoComando> instante = rascunho.IsFailure ? Result<InstanteDoComando>.ValidationFailure(rascunho.Errors) : instantes.Ler();

        return instante.IsFailure
            ? (Result.ValidationFailure(instante.Errors), [])
            : await PublicarAsync(command, rascunho.Value!, instante.Value, (configuracao, congelamento, nascimento), cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result Resposta, IEnumerable<object> Eventos)> PublicarAsync(
        PublicarRascunhoDeProcessoSeletivoCommand command,
        RascunhoDeProcessoSeletivo rascunho,
        InstanteDoComando instante,
        (ConfiguracaoDoRascunhoAPublicar Configuracao, CongelamentoDaVersao Congelamento, NascimentoDoProcessoPublicado Nascimento) servicos,
        CancellationToken cancellationToken)
    {
        Result<ConfiguracaoDoRascunho> montada = await servicos.Configuracao.MontarAsync(rascunho, instante, cancellationToken).ConfigureAwait(false);

        return montada.IsFailure
            ? (Result.ValidationFailure(montada.Errors), [])
            : await CongelarAsync(command, rascunho, montada.Value!, servicos, cancellationToken).ConfigureAwait(false);
    }

    private static Task<(Result Resposta, IEnumerable<object> Eventos)> CongelarAsync(
        PublicarRascunhoDeProcessoSeletivoCommand command,
        RascunhoDeProcessoSeletivo rascunho,
        ConfiguracaoDoRascunho nascido,
        (ConfiguracaoDoRascunhoAPublicar Configuracao, CongelamentoDaVersao Congelamento, NascimentoDoProcessoPublicado Nascimento) servicos,
        CancellationToken cancellationToken) =>
        servicos.Congelamento.CongelarAsync(
            nascido.Processo,
            command.Edital,
            command.Ato,
            nascido.Origem,
            pedido => TransitarAsync(nascido, rascunho, pedido, servicos.Nascimento, cancellationToken),
            cancellationToken);

    // A transição vem depois de tudo conferido: só então o processo, os motivos e a remoção do rascunho entram no contexto, sem salvar.
    private static async Task<Result<VersaoConfiguracao>> TransitarAsync(
        ConfiguracaoDoRascunho nascido,
        RascunhoDeProcessoSeletivo rascunho,
        PedidoDeCongelamento pedido,
        NascimentoDoProcessoPublicado nascimento,
        CancellationToken cancellationToken)
    {
        Result<VersaoConfiguracao> versao = nascido.Processo.Publicar(pedido);
        if (versao.IsSuccess)
        {
            await nascimento.RegistrarAsync(nascido, rascunho, cancellationToken).ConfigureAwait(false);
        }

        return versao;
    }
}
