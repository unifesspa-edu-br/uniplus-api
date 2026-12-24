namespace Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Lê o que decide a chamada, grava-a inteira junto com o ato de convocação, traduz os conflitos da gravação e avisa
/// das análises sem banca.
/// </summary>
public sealed class PublicacaoDaChamada(
    IFaseNaVersaoVigente fases,
    MontagemDaProposta montagem,
    IChamadaRepository chamadas,
    ConvocacaoDaChamada convocacao,
    IUnitOfWork unitOfWork,
    IAnalisesSemBancaDosConvocados semBanca,
    TimeProvider relogio)
{
    private const string IndiceDoNumero = "ux_chamadas_processo_fase_numero";

    public async Task<(Result<ChamadaPublicadaDto> Resposta, IEnumerable<object> Eventos)> PublicarAsync(
        PublicarChamadaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        DateTimeOffset agora = relogio.GetUtcNow();
        Result<FaseNaVersaoVigente> fase = await fases
            .LerAsync(command.ProcessoSeletivoId, command.FaseId, agora, cancellationToken)
            .ConfigureAwait(false);

        return fase.IsFailure
            ? (Result<ChamadaPublicadaDto>.Failure(fase.Error!), [])
            : await PublicarNaFaseAsync(command, fase.Value!, agora, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(Result<ChamadaPublicadaDto> Resposta, IEnumerable<object> Eventos)> PublicarNaFaseAsync(
        PublicarChamadaCommand command, FaseNaVersaoVigente fase, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        if (await chamadas.ExisteNumeroAsync(command.ProcessoSeletivoId, fase.Chave, command.Numero, cancellationToken)
            .ConfigureAwait(false))
        {
            return (Result<ChamadaPublicadaDto>.Failure(ChamadaErrors.NumeroJaUsado()), []);
        }

        Result<Chamada> chamada = await ConferirAsync(command, fase, agora, cancellationToken).ConfigureAwait(false);
        return chamada.IsFailure
            ? (Result<ChamadaPublicadaDto>.ValidationFailure(chamada.Errors), [])
            : await GravarComOAtoAsync(command, chamada.Value!, cancellationToken).ConfigureAwait(false);
    }

    // Falha do servidor ao conferir o ato não é recusa do pedido: responde sozinha, sem as demais causas.
    private async Task<Result<Chamada>> ConferirAsync(
        PublicarChamadaCommand command, FaseNaVersaoVigente fase, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        Result<Chamada> chamada = Chamada.Criar(
            command.ProcessoSeletivoId, fase.Chave, fase.VersaoConfiguracaoId, command.Numero,
            command.InicioDoEnvio, command.FimDoEnvio, agora);
        IReadOnlyList<FormularioSemPrazoDeEnvio> semPrazo = await FormulariosSemPrazoAsync(command, fase, chamada, agora, cancellationToken)
            .ConfigureAwait(false);
        Result<PropostaDaChamada> proposta = await montagem
            .MontarAsync(Pedido(command), fase, agora, cancellationToken)
            .ConfigureAwait(false);

        Result<IReadOnlyList<FieldError>> doAto = await convocacao.ConferirAsync(command, cancellationToken).ConfigureAwait(false);

        return doAto.IsFailure
            ? Result<Chamada>.Failure(doAto.Error!)
            : ConferenciaDaChamada.Conferir(command.ResumoDaProposta, chamada, semPrazo, proposta, doAto.Value!);
    }

    private static PedidoDaProposta Pedido(PublicarChamadaCommand command) =>
        new(command.ProcessoSeletivoId, command.FaseId, command.Numero);

    // Sem fase em chamadas ou sem período válido não há prazo a calcular para os formulários.
    private async Task<IReadOnlyList<FormularioSemPrazoDeEnvio>> FormulariosSemPrazoAsync(
        PublicarChamadaCommand command, FaseNaVersaoVigente fase, Result<Chamada> chamada, DateTimeOffset agora,
        CancellationToken cancellationToken)
    {
        if (!fase.OrganizadaEmChamadas || chamada.Errors.Any(recusa => recusa.Error.Code == ChamadaErrorCodes.PeriodoInvalido))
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

    // O ato é registrado antes de a chamada entrar na gravação: a recusa dele não pode deixar uma chamada por gravar.
    private async Task<(Result<ChamadaPublicadaDto> Resposta, IEnumerable<object> Eventos)> GravarComOAtoAsync(
        PublicarChamadaCommand command, Chamada chamada, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<object>> ato = await convocacao.RegistrarAsync(command, chamada, cancellationToken).ConfigureAwait(false);
        if (ato.IsFailure)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return (Result<ChamadaPublicadaDto>.ValidationFailure(ato.Errors), []);
        }

        Result<ChamadaPublicadaDto> gravada = await GravarAsync(chamada, command.FaseId, cancellationToken).ConfigureAwait(false);
        return (gravada, gravada.IsSuccess ? ato.Value! : []);
    }

    private async Task<Result<ChamadaPublicadaDto>> GravarAsync(Chamada chamada, Guid faseId, CancellationToken cancellationToken)
    {
        await chamadas.AdicionarAsync(chamada, cancellationToken).ConfigureAwait(false);
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception excecao) when (ConflitoDaGravacao(excecao) is { } recusa)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result<ChamadaPublicadaDto>.Failure(recusa);
        }

        return Result<ChamadaPublicadaDto>.Success(ChamadaPublicadaDto.De(
            chamada, await SemBancaAsync(chamada, faseId, cancellationToken).ConfigureAwait(false)));
    }

    private DomainError? ConflitoDaGravacao(Exception excecao) =>
        ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao) == IndiceDoNumero
            ? ChamadaErrors.NumeroJaUsado()
            : convocacao.TraduzirConflitoDaGravacao(excecao);

    private Task<AnalisesSemBanca?> SemBancaAsync(Chamada chamada, Guid faseId, CancellationToken cancellationToken) =>
        semBanca.ApurarAsync(chamada.ProcessoSeletivoId, faseId, chamada.VersaoConfiguracaoId,
            [.. chamada.Convocacoes.Select(static convocacao => convocacao.GrupoDeVagasDeOrigem.Modalidade.Codigo).Distinct(StringComparer.Ordinal)],
            chamada.DataPublicacao, cancellationToken);
}
