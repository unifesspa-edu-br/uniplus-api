namespace Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Lê o que decide a chamada, grava-a inteira e traduz a disputa pelo mesmo número.</summary>
public sealed class PublicacaoDaChamada(
    IFaseNaVersaoVigente fases,
    IInscricoesAConvocar inscricoes,
    IChamadaRepository chamadas,
    IUnitOfWork unitOfWork,
    TimeProvider relogio)
{
    private const string IndiceDoNumero = "ux_chamadas_processo_fase_numero";

    public async Task<Result<ChamadaPublicadaDto>> PublicarAsync(PublicarChamadaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        DateTimeOffset agora = relogio.GetUtcNow();
        Result<FaseNaVersaoVigente> fase = await fases
            .LerAsync(command.ProcessoSeletivoId, command.FaseId, agora, cancellationToken)
            .ConfigureAwait(false);

        return fase.IsFailure
            ? Result<ChamadaPublicadaDto>.Failure(fase.Error!)
            : await PublicarNaFaseAsync(command, fase.Value!, agora, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ChamadaPublicadaDto>> PublicarNaFaseAsync(
        PublicarChamadaCommand command, FaseNaVersaoVigente fase, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        if (await chamadas.ExisteNumeroAsync(command.ProcessoSeletivoId, fase.Chave, command.Numero, cancellationToken)
            .ConfigureAwait(false))
        {
            return NumeroJaUsado();
        }

        Result<Chamada> chamada = await ConferirAsync(command, fase, agora, cancellationToken).ConfigureAwait(false);
        return chamada.IsFailure
            ? Result<ChamadaPublicadaDto>.ValidationFailure(chamada.Errors)
            : await GravarAsync(chamada.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<Chamada>> ConferirAsync(
        PublicarChamadaCommand command, FaseNaVersaoVigente fase, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Result<Chamada> proposta = Chamada.Criar(
            command.ProcessoSeletivoId, fase.Chave, fase.VersaoConfiguracaoId, command.Numero,
            command.InicioDoEnvio, command.FimDoEnvio, agora);
        IReadOnlyList<FormularioSemPrazoDeEnvio> semPrazo = await FormulariosSemPrazoAsync(command, fase, proposta, agora, cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyDictionary<string, InscricaoAConvocar> encontradas = await inscricoes
            .PorNumerosAsync(command.ProcessoSeletivoId, Numeros(command), cancellationToken)
            .ConfigureAwait(false);

        return ConferenciaDaChamada.Conferir(command, fase, proposta, semPrazo, encontradas);
    }

    // Sem fase em chamadas ou sem período válido não há prazo a calcular para os formulários.
    private async Task<IReadOnlyList<FormularioSemPrazoDeEnvio>> FormulariosSemPrazoAsync(
        PublicarChamadaCommand command, FaseNaVersaoVigente fase, Result<Chamada> proposta, DateTimeOffset agora,
        CancellationToken cancellationToken)
    {
        if (!fase.OrganizadaEmChamadas || proposta.Errors.Any(recusa => recusa.Error.Code == ChamadaErrorCodes.PeriodoInvalido))
        {
            return [];
        }

        Result<IReadOnlyList<FormularioSemPrazoDeEnvio>> lidos = await fases
            .FormulariosSemPrazoDeEnvioAsync(
                command.ProcessoSeletivoId, command.FaseId, agora, command.InicioDoEnvio, command.FimDoEnvio, cancellationToken)
            .ConfigureAwait(false);

        // A fase acabou de ser lida sob a trava: deixar de encontrá-la é erro de programa.
        return lidos.Value ?? throw new InvalidOperationException("A fase da chamada deixou de ser encontrada sob a trava.");
    }

    private static string[] Numeros(PublicarChamadaCommand command) =>
        [.. command.Convocados.Select(static convocado => convocado.NumeroInscricao).OfType<string>().Distinct(StringComparer.Ordinal)];

    private async Task<Result<ChamadaPublicadaDto>> GravarAsync(Chamada chamada, CancellationToken cancellationToken)
    {
        await chamadas.AdicionarAsync(chamada, cancellationToken).ConfigureAwait(false);
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception excecao) when (ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao) == IndiceDoNumero)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return NumeroJaUsado();
        }

        return Result<ChamadaPublicadaDto>.Success(ChamadaPublicadaDto.De(chamada));
    }

    private static Result<ChamadaPublicadaDto> NumeroJaUsado() => Result<ChamadaPublicadaDto>.Failure(
        new DomainError(ChamadaErrorCodes.NumeroJaUsado, "Confira o número da próxima chamada desta fase."));
}
