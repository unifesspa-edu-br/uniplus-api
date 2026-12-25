namespace Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.Permissoes;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

public static class PublicarChamadaCommandHandler
{
    public static async Task<(Result<ChamadaPublicadaDto> Resposta, IEnumerable<object> Eventos)> Handle(
        PublicarChamadaCommand command,
        IFaseNaVersaoVigente fases,
        IAcessoNaFaseDoProcesso acessos,
        PublicacaoDaChamada publicacao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(fases);
        ArgumentNullException.ThrowIfNull(acessos);
        ArgumentNullException.ThrowIfNull(publicacao);

        AcessoNaFase acesso = await TravarEExigirAsync(command, fases, acessos, cancellationToken).ConfigureAwait(false);

        return acesso.Resultado == ResultadoDoAcesso.Permitido
            ? await publicacao.PublicarAsync(command, cancellationToken).ConfigureAwait(false)
            : (Result<ChamadaPublicadaDto>.Failure(acesso.Recusa!), []);
    }

    // Uma retificação confirmada entre o filtro e a trava pode ter passado a fase a outra unidade. A trava é exclusiva
    // porque o ato entra na divulgação do processo, que cada publicação lê e altera.
    private static async Task<AcessoNaFase> TravarEExigirAsync(
        PublicarChamadaCommand command, IFaseNaVersaoVigente fases, IAcessoNaFaseDoProcesso acessos,
        CancellationToken cancellationToken)
    {
        await fases.TravarProcessoComExclusividadeAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);

        return await AcessoParaPublicarChamada
            .ExigirAsync(acessos, command.ProcessoSeletivoId, command.FaseId, cancellationToken)
            .ConfigureAwait(false);
    }
}
