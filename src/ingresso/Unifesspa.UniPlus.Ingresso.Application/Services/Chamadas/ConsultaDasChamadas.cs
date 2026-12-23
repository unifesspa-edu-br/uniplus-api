namespace Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;

using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// As chamadas publicadas de uma fase, sem as pessoas. O acesso à fase já foi decidido por quem chama. A consulta não
/// grava, não trava o processo e não abre transação.
/// </summary>
public sealed class ConsultaDasChamadas(IFaseNaVersaoVigente fases, IChamadasDaFaseReader chamadas, TimeProvider relogio)
{
    public async Task<Result<IReadOnlyList<ChamadaDto>>> ListarAsync(
        Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken)
    {
        Result<FaseNaVersaoVigente> fase = await LerFaseAsync(processoSeletivoId, faseId, cancellationToken).ConfigureAwait(false);
        if (fase.IsFailure)
        {
            return Result<IReadOnlyList<ChamadaDto>>.Failure(fase.Error!);
        }

        IReadOnlyList<ResumoDaChamada> lidas = await chamadas
            .ListarAsync(processoSeletivoId, fase.Value!.Chave, cancellationToken)
            .ConfigureAwait(false);

        return Result<IReadOnlyList<ChamadaDto>>.Success([.. lidas.Select(ChamadaDto.De)]);
    }

    public async Task<Result<ChamadaDetalhadaDto>> ObterAsync(
        Guid processoSeletivoId, Guid faseId, Guid chamadaId, CancellationToken cancellationToken)
    {
        Result<ResumoDaChamada> chamada = await LocalizarAsync(processoSeletivoId, faseId, chamadaId, cancellationToken)
            .ConfigureAwait(false);
        if (chamada.IsFailure)
        {
            return Result<ChamadaDetalhadaDto>.Failure(chamada.Error!);
        }

        return Result<ChamadaDetalhadaDto>.Success(ChamadaDetalhadaDto.De(
            chamada.Value!,
            await chamadas.ListarProrrogacoesAsync(chamadaId, cancellationToken).ConfigureAwait(false)));
    }

    /// <summary>A chamada que a fase tem; a de outra fase ou de outro processo não existe aqui.</summary>
    public async Task<Result<ResumoDaChamada>> LocalizarAsync(
        Guid processoSeletivoId, Guid faseId, Guid chamadaId, CancellationToken cancellationToken)
    {
        Result<FaseNaVersaoVigente> fase = await LerFaseAsync(processoSeletivoId, faseId, cancellationToken).ConfigureAwait(false);
        if (fase.IsFailure)
        {
            return Result<ResumoDaChamada>.Failure(fase.Error!);
        }

        ResumoDaChamada? chamada = await chamadas
            .ObterAsync(chamadaId, processoSeletivoId, fase.Value!.Chave, cancellationToken)
            .ConfigureAwait(false);

        return chamada is null
            ? Result<ResumoDaChamada>.Failure(ChamadaErrors.NaoEncontrada())
            : Result<ResumoDaChamada>.Success(chamada);
    }

    private Task<Result<FaseNaVersaoVigente>> LerFaseAsync(
        Guid processoSeletivoId, Guid faseId, CancellationToken cancellationToken) =>
        fases.LerAsync(processoSeletivoId, faseId, relogio.GetUtcNow(), cancellationToken);
}
