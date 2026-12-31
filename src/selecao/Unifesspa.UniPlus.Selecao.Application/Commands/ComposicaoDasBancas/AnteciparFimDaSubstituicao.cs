namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

public sealed record AnteciparFimDaSubstituicaoCommand(Guid ProcessoId, Guid FaseId, Guid? EtapaId,
    Guid BancaId, Guid SubstituicaoId) : ICommand<Result>;

public sealed class AntecipacaoDoFimDaSubstituicaoHandler(ComposicaoDaBancaSobTrava sobTrava, TimeProvider relogio, IUnitOfWork unidade)
{
    public async Task<(Result Resposta, IEnumerable<object> Mensagens)> Handle(AnteciparFimDaSubstituicaoCommand comando, CancellationToken cancellationToken)
    {
        Result resultado = await AnteciparAsync(comando, cancellationToken).ConfigureAwait(false);
        return (resultado, resultado.IsFailure ? [] : [new RefazerConvitesDasBancas(comando.ProcessoId, [comando.BancaId])]);
    }

    private async Task<Result> AnteciparAsync(AnteciparFimDaSubstituicaoCommand comando, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(comando);
        Result<ComposicaoDaBanca> aberta = await sobTrava.AbrirDesignacoesAsync(
            new(comando.ProcessoId, comando.FaseId, comando.EtapaId, comando.BancaId),
            ComposicaoDaBancaErrors.SubstituicaoNaoEncontrada(comando.SubstituicaoId), cancellationToken).ConfigureAwait(false);
        if (aberta.IsFailure) { return Result.Failure(aberta.Error!); }
        Result resultado = aberta.Value!.AnteciparFimDaSubstituicao(comando.SubstituicaoId, relogio.GetUtcNow());
        if (resultado.IsFailure) { return resultado; }
        return await GravacaoDaComposicao.GravarAsync(unidade, cancellationToken).ConfigureAwait(false);
    }
}
