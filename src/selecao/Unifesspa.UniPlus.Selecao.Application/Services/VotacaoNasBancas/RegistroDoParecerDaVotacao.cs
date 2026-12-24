namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

/// <summary>
/// Registra o parecer final: lê o cadastro e prepara o conteúdo, bloqueia, confere a situação, a votação e a versão lida, e conclui
/// o cadastro.
/// </summary>
public sealed class RegistroDoParecerDaVotacao(LeituraDaAvaliacaoEmVotacao leitura, LeituraDosDocumentosEmVotacao documentos,
    PreparoDoParecerDaVotacao preparo, TravaDaAvaliacaoEmVotacao trava, ConclusaoPelaVotacao conclusao)
{
    internal async Task<Result<ParecerDaVotacaoRegistradoDto>> RegistrarAsync(
        RegistrarParecerDaVotacaoCommand command, CancellationToken cancellationToken)
    {
        PedidoNaVotacao pedido = new(command.ProcessoSeletivoId, command.AtoAutorizado, command.AvaliacaoId);
        Result<AvaliacaoEmVotacao> lida = await leitura
            .LerAsync(pedido, PermissaoSelecao.AvaliacoesConduzir.Requisito, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure) return Result<ParecerDaVotacaoRegistradoDto>.ValidationFailure(lida.Errors);

        Result<DocumentosDaVotacao> lidos = await documentos.LerAsync(lida.Value!, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) return Result<ParecerDaVotacaoRegistradoDto>.ValidationFailure(lidos.Errors);

        return await ConcluirAsync(command, pedido, lida.Value!, lidos.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ParecerDaVotacaoRegistradoDto>> ConcluirAsync(RegistrarParecerDaVotacaoCommand command,
        PedidoNaVotacao pedido, AvaliacaoEmVotacao lida, DocumentosDaVotacao lidos, CancellationToken cancellationToken)
    {
        ParecerDaVotacaoLido parecer = await preparo
            .PrepararAsync(command.Parecer, lida.Avaliacao, lidos, cancellationToken).ConfigureAwait(false);
        Result<AvaliacaoTravada> travada = await trava
            .TomarAsync(pedido, lida, PermissaoSelecao.AvaliacoesConduzir.Requisito, cancellationToken).ConfigureAwait(false);
        return travada.IsFailure
            ? Result<ParecerDaVotacaoRegistradoDto>.ValidationFailure(travada.Errors)
            : await conclusao.ConcluirAsync(command, lida, parecer, travada.Value!, cancellationToken).ConfigureAwait(false);
    }
}
