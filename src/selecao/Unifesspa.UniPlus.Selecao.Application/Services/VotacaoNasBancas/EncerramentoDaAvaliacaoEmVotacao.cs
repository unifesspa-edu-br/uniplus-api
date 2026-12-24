namespace Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Encerra a votação aberta: bloqueia, confere a situação e a contagem, e grava o resultado.</summary>
public sealed class EncerramentoDaAvaliacaoEmVotacao(LeituraDaAvaliacaoEmVotacao leitura, TravaDaAvaliacaoEmVotacao trava,
    SituacaoDoCadastroNaVotacao situacao, GravacaoDaVotacao gravacao)
{
    internal async Task<Result<EncerramentoDaVotacaoDto>> EncerrarAsync(
        EncerrarVotacaoCommand command, CancellationToken cancellationToken)
    {
        PedidoNaVotacao pedido = new(command.ProcessoSeletivoId, command.AtoAutorizado, command.AvaliacaoId);
        Result<AvaliacaoEmVotacao> lida = await leitura
            .LerAsync(pedido, PermissaoSelecao.AvaliacoesConduzir.Requisito, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure) return Result<EncerramentoDaVotacaoDto>.ValidationFailure(lida.Errors);

        Result<AvaliacaoTravada> travada = await trava
            .TomarAsync(pedido, lida.Value!, PermissaoSelecao.AvaliacoesConduzir.Requisito, cancellationToken).ConfigureAwait(false);
        return travada.IsFailure
            ? Result<EncerramentoDaVotacaoDto>.ValidationFailure(travada.Errors)
            : await ContarAsync(command, lida.Value!, travada.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<EncerramentoDaVotacaoDto>> ContarAsync(EncerrarVotacaoCommand command, AvaliacaoEmVotacao lida,
        AvaliacaoTravada travada, CancellationToken cancellationToken)
    {
        bool enviou = await situacao.EnviouNestaConvocacaoAsync(lida.Encaminhamento, cancellationToken).ConfigureAwait(false);
        Result<IReadOnlyList<FieldError>> daSituacao = await situacao.RecusasAsync(command.AtoAutorizado, lida.Encaminhamento,
            enviou, travada.Atuacao.Instante, cancellationToken).ConfigureAwait(false);
        if (daSituacao.IsFailure) return Result<EncerramentoDaVotacaoDto>.ValidationFailure(daSituacao.Errors);

        Result<VotacaoDaAvaliacao> encerrada = travada.Votacoes.Encerrar(
            travada.Atuacao, new(command.NumeroDaVotacao, daSituacao.Value!));
        if (encerrada.IsFailure) return Result<EncerramentoDaVotacaoDto>.ValidationFailure(encerrada.Errors);

        VotacaoDaAvaliacao votacao = encerrada.Value!;
        await gravacao.GravarAsync(votacao, cancellationToken).ConfigureAwait(false);
        return Result<EncerramentoDaVotacaoDto>.Success(
            new(votacao.Id, votacao.Numero, votacao.NumeroDaSeguinte));
    }
}
