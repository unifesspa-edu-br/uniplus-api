namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

public sealed class RevogacaoDaDesignacaoNaBancaHandler(
    ComposicaoDaBancaSobTrava sobTrava, IUserContext usuario, TimeProvider relogio, IUnitOfWork unidade)
{
    public async Task<(Result Resposta, IEnumerable<object> Mensagens)> Handle(RevogarDesignacaoNaBancaCommand command, CancellationToken cancellationToken)
    {
        Result resultado = await RevogarAsync(command, cancellationToken).ConfigureAwait(false);
        return (resultado, resultado.IsFailure ? [] : [new RefazerConvitesDasBancas(command.ProcessoId, [command.BancaId])]);
    }

    private async Task<Result> RevogarAsync(RevogarDesignacaoNaBancaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        Result<ComposicaoDaBanca> aberta = await sobTrava.AbrirDesignacoesAsync(
            new(command.ProcessoId, command.FaseId, command.EtapaId, command.BancaId),
            ComposicaoDaBancaErrors.DesignacaoNaoEncontrada(command.DesignacaoId), cancellationToken).ConfigureAwait(false);
        if (aberta.IsFailure) { return Result.Failure(aberta.Error!); }

        Result resultado = aberta.Value!.Revogar(command.DesignacaoId, GravacaoDaComposicao.Autor(usuario), relogio.GetUtcNow());
        return resultado.IsFailure ? resultado : await GravacaoDaComposicao.GravarAsync(unidade, cancellationToken).ConfigureAwait(false);
    }
}
