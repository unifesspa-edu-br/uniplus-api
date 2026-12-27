namespace Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public static class VotarNoJulgamentoCommandHandler
{
    public static async Task<Result<ReciboDoVotoDto>> Handle(
        VotarNoJulgamentoCommand command, JulgamentoSobTrava sobTrava, GravacaoDoJulgamento gravacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(sobTrava);
        ArgumentNullException.ThrowIfNull(gravacao);
        Result<AtoNoJulgamento> obtido = await sobTrava.ObterAsync(command.Alvo, PermissaoSelecao.RecursosJulgar, cancellationToken).ConfigureAwait(false);
        if (obtido.Value is not { } ato) { return Result<ReciboDoVotoDto>.Failure(obtido.Error!); }

        Result<VotoDoJulgamento> voto = ato.Julgamento.Votar(ato.Atuacao, command.PropostaId, Sentido(command.Sentido));
        if (voto.IsFailure) { return Result<ReciboDoVotoDto>.ValidationFailure(voto.Errors); }

        Result gravado = await gravacao.GravarAsync(ato.Julgamento, cancellationToken).ConfigureAwait(false);
        return gravado.IsSuccess
            ? Result<ReciboDoVotoDto>.Success(new(voto.Value!.Id, VotacaoEncerrada: ato.Julgamento.PropostaAtual!.Votacao is not null))
            : Result<ReciboDoVotoDto>.Failure(gravado.Error!);
    }

    // O código desconhecido vai como nulo, e o julgamento o recusa junto com as outras recusas do voto.
    private static SentidoDoMotivo? Sentido(string? codigo) =>
        CatalogoDe<SentidoDoMotivo>.TentarObter(codigo, out SentidoDoMotivo sentido) ? sentido : null;
}
