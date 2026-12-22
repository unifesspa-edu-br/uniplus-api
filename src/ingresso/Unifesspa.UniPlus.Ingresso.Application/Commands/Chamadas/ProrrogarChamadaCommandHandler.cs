namespace Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

public static class ProrrogarChamadaCommandHandler
{
    public static async Task<Result<ChamadaProrrogadaDto>> Handle(
        ProrrogarChamadaCommand command,
        IFaseNaVersaoVigente fases,
        IAcessoNaFaseDoProcesso acessos,
        AdiamentoDoEnvio adiamento,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(acessos);
        ArgumentNullException.ThrowIfNull(adiamento);

        AcessoNaFase acesso = await TravarEExigirAsync(command, fases, acessos, cancellationToken).ConfigureAwait(false);

        return acesso.Resultado == ResultadoDoAcesso.Permitido
            ? await adiamento.AdiarAsync(command, cancellationToken).ConfigureAwait(false)
            : Result<ChamadaProrrogadaDto>.Failure(acesso.Recusa!);
    }

    // O adiamento muda um prazo que outros leem sob a trava do processo. A permissão se confere de novo: uma retificação
    // confirmada entre o filtro e a trava pode ter passado a fase a outra unidade.
    private static async Task<AcessoNaFase> TravarEExigirAsync(
        ProrrogarChamadaCommand command, IFaseNaVersaoVigente fases, IAcessoNaFaseDoProcesso acessos,
        CancellationToken cancellationToken)
    {
        await fases.TravarProcessoComExclusividadeAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);

        return await acessos
            .ExigirAsync(PermissaoIngresso.ChamadasPublicar.Requisito, command.ProcessoSeletivoId, command.FaseId, cancellationToken)
            .ConfigureAwait(false);
    }
}
