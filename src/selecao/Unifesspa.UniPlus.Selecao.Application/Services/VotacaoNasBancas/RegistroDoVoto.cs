namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>
/// Registra o voto: lê o cadastro e prepara o conteúdo, bloqueia, confere a situação, a votação e a versão lida, e grava. Todas as
/// recusas possíveis saem juntas.
/// </summary>
public sealed class RegistroDoVoto(LeituraDaAvaliacaoEmVotacao leitura, LeituraDosDocumentosEmVotacao documentos, PreparoDoVoto preparo,
    TravaDaAvaliacaoEmVotacao trava, SituacaoDoCadastroNaVotacao situacao, GravacaoDaVotacao gravacao)
{
    internal async Task<Result<VotoDaVotacaoRegistradoDto>> RegistrarAsync(
        VotarNaAvaliacaoCommand command, CancellationToken cancellationToken)
    {
        PedidoNaVotacao pedido = new(command.ProcessoSeletivoId, command.AtoAutorizado, command.AvaliacaoId);
        Result<AvaliacaoEmVotacao> lida = await leitura
            .LerAsync(pedido, PermissaoSelecao.AvaliacoesAvaliar.Requisito, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure) return Result<VotoDaVotacaoRegistradoDto>.ValidationFailure(lida.Errors);

        Result<DocumentosDaVotacao> lidos = await documentos.LerAsync(lida.Value!, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) return Result<VotoDaVotacaoRegistradoDto>.ValidationFailure(lidos.Errors);

        VotoLido voto = await preparo.PrepararAsync(command.Voto, lidos.Value!, cancellationToken).ConfigureAwait(false);
        Result<AvaliacaoTravada> travada = await trava
            .TomarAsync(pedido, lida.Value!, PermissaoSelecao.AvaliacoesAvaliar.Requisito, cancellationToken).ConfigureAwait(false);
        return travada.IsFailure
            ? Result<VotoDaVotacaoRegistradoDto>.ValidationFailure(travada.Errors)
            : await VotarAsync(command, lida.Value!, voto, travada.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<VotoDaVotacaoRegistradoDto>> VotarAsync(VotarNaAvaliacaoCommand command, AvaliacaoEmVotacao lida,
        VotoLido voto, AvaliacaoTravada travada, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<FieldError>> daSituacao = await situacao.RecusasParaVotarAsync(command.AtoAutorizado, lida.Encaminhamento,
            travada.Avaliacao.Id, voto.Documentos.EnviouNestaConvocacao, travada.Atuacao.Instante, cancellationToken).ConfigureAwait(false);
        if (daSituacao.IsFailure) return Result<VotoDaVotacaoRegistradoDto>.ValidationFailure(daSituacao.Errors);

        Result<VotoRegistrado> registrado = travada.Votacoes.Votar(
            travada.Atuacao, new(command.NumeroDaVotacao, voto.Recusas, daSituacao.Value!, voto.Voto));
        IReadOnlyList<FieldError> recusas = RecusasDoAto.Juntar(registrado.Errors, await documentos
            .RecusaDaVersaoAsync(voto.Documentos, travada.Avaliacao, command.Precondicao, cancellationToken).ConfigureAwait(false));
        if (recusas.Count > 0) return Result<VotoDaVotacaoRegistradoDto>.ValidationFailure(recusas);

        await gravacao.GravarAsync(registrado.Value!, cancellationToken).ConfigureAwait(false);
        return Result<VotoDaVotacaoRegistradoDto>.Success(Registrado(registrado.Value!));
    }

    private static VotoDaVotacaoRegistradoDto Registrado(VotoRegistrado registrado) => new(
        registrado.Voto.Id,
        registrado.Voto.NumeroDaVotacao,
        registrado.Encerrada is not null,
        registrado.Encerrada?.NumeroDaSeguinte);
}
