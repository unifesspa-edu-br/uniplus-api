namespace Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

public static class AssumirRecursoDoJulgamentoCommandHandler
{
    public static async Task<Result<ReciboDaAssuncaoDoRecursoDto>> Handle(AssumirRecursoDoJulgamentoCommand command,
        JulgamentoSobTrava sobTrava, GravacaoDoJulgamento gravacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(sobTrava);
        ArgumentNullException.ThrowIfNull(gravacao);
        Result<AtoNoJulgamento> obtido = await sobTrava
            .ObterAsync(command.Alvo, PermissaoSelecao.RecursosJulgar, cancellationToken).ConfigureAwait(false);
        if (obtido.Value is not { } ato) { return Result<ReciboDaAssuncaoDoRecursoDto>.Failure(obtido.Error!); }

        // A designação é lida depois da permissão: se ela deixou de valer entre as duas, não há a quem entregar o recurso.
        return ato.Atuacao is { UmaSoPessoaDecide: true, DesignacaoDeQuemAtuaId: null }
            ? Result<ReciboDaAssuncaoDoRecursoDto>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou)
            : await AssumirAsync(ato, gravacao, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ReciboDaAssuncaoDoRecursoDto>> AssumirAsync(
        AtoNoJulgamento ato, GravacaoDoJulgamento gravacao, CancellationToken cancellationToken)
    {
        Result<AtribuicaoDoJulgamento> assumida = ato.Julgamento.Assumir(ato.Atuacao);
        if (assumida.IsFailure) { return Result<ReciboDaAssuncaoDoRecursoDto>.ValidationFailure(assumida.Errors); }

        Result gravado = await gravacao
            .GravarAtribuicaoAsync(ato.Julgamento, JulgamentoDeRecursoErrors.JaAtribuido(), cancellationToken).ConfigureAwait(false);
        return gravado.IsSuccess
            ? Result<ReciboDaAssuncaoDoRecursoDto>.Success(new(assumida.Value!.Id))
            : Result<ReciboDaAssuncaoDoRecursoDto>.Failure(gravado.Error!);
    }
}
