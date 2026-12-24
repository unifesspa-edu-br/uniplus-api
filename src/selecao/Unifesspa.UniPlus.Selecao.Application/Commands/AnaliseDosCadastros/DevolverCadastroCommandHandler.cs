namespace Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;

using DTOs.AnaliseDosCadastros;

using Kernel.Results;

using Services.AnaliseDosCadastros;

/// <summary>
/// Lê o cadastro e cifra a justificativa antes de travar qualquer linha, porque as duas coisas chamam outros serviços; a devolução
/// trava, confere o estado e grava.
/// </summary>
public static class DevolverCadastroCommandHandler
{
    public static async Task<Result<CadastroDevolvidoDto>> Handle(DevolverCadastroCommand command,
        LeituraDoCadastroParaADevolucao leitura, PreparoDaDevolucao preparo, DevolucaoDoCadastro devolucao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(leitura);
        ArgumentNullException.ThrowIfNull(preparo);
        ArgumentNullException.ThrowIfNull(devolucao);
        Result<CadastroLidoParaADevolucao> lido = await leitura.LerAsync(command, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure)
        {
            return Result<CadastroDevolvidoDto>.ValidationFailure(lido.Errors);
        }

        Result<DevolucaoPreparada> preparada = await preparo.PrepararAsync(command.Justificativa, cancellationToken).ConfigureAwait(false);
        return await devolucao.DevolverAsync(command, lido.Value!, preparada, cancellationToken).ConfigureAwait(false);
    }
}
