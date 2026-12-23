namespace Unifesspa.UniPlus.Selecao.Application.Commands.ManifestacoesDeInteresse;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>
/// Confere e grava o prazo da manifestação de interesse de uma chamada contra a configuração publicada vigente. Quem chama
/// já bloqueou o processo e conferiu a permissão.
/// </summary>
public sealed class DefinicaoDoPrazoDaManifestacao(
    ConfiguracaoVigenteDoProcesso configuracoes,
    IPrazosDaManifestacaoDeInteresseRepository prazos,
    IUnitOfWork unitOfWork,
    IResolvedorFusoInstitucional fusos,
    IUserContext usuario,
    TimeProvider relogio)
{
    internal async Task<Result> DefinirAsync(DefinirPrazoDaManifestacaoCommand command, CancellationToken cancellationToken)
    {
        DateTimeOffset agora = relogio.GetUtcNow().TruncadoEmMicrossegundos();
        Result<ConfiguracaoVigente> vigente = await configuracoes
            .LerAsync(command.ProcessoSeletivoId, agora, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure)
        {
            return Result.Failure(vigente.Error!);
        }

        FaseCronograma? fase = vigente.Value!.Configuracao.Cronograma.CronogramaFases.FirstOrDefault(f => f.Id == command.FaseId);
        return fase is null
            ? Result.Failure(AcessoAoProcesso.NaoEncontrado())
            : await ConferirEGravarAsync(command, vigente.Value, fase.OrganizadaEmChamadas, agora, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result> ConferirEGravarAsync(DefinirPrazoDaManifestacaoCommand command, ConfiguracaoVigente vigente,
        bool faseOrganizadaEmChamadas, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        PrazoDaManifestacaoDeInteresse? atual = await ObterAtualAsync(command, cancellationToken).ConfigureAwait(false);
        Result<PrazoDaManifestacaoDeInteresse?> novo = atual is null
            ? Primeiro(command, vigente, faseOrganizadaEmChamadas, agora)
            : Alteracao(command, atual, faseOrganizadaEmChamadas, agora);
        if (novo.IsFailure)
        {
            return Result.ValidationFailure(novo.Errors);
        }

        return novo.Value is null ? Result.Success() : await GravarAsync(novo.Value, cancellationToken).ConfigureAwait(false);
    }

    // O número inválido não tem prazo a procurar; quem o recusa é a conferência do primeiro prazo.
    private async Task<PrazoDaManifestacaoDeInteresse?> ObterAtualAsync(
        DefinirPrazoDaManifestacaoCommand command, CancellationToken cancellationToken) =>
        NumeroDaChamada.Criar(command.NumeroDaChamada).Value is { } numero
            ? await prazos.ObterVigenteAsync(command.ProcessoSeletivoId, numero, cancellationToken).ConfigureAwait(false)
            : null;

    private Result<PrazoDaManifestacaoDeInteresse?> Primeiro(DefinirPrazoDaManifestacaoCommand command, ConfiguracaoVigente vigente,
        bool faseOrganizadaEmChamadas, DateTimeOffset agora)
    {
        Result<PrazoDaManifestacaoConferido> conferido = ConferenciaDoPrazoDaManifestacao.ConferirPrimeiro(
            faseOrganizadaEmChamadas, vigente.Configuracao.ManifestacaoDeInteresse, command.NumeroDaChamada, command.Inicio, command.Fim);

        return conferido.IsFailure
            ? Result<PrazoDaManifestacaoDeInteresse?>.ValidationFailure(conferido.Errors)
            : Result<PrazoDaManifestacaoDeInteresse?>.Success(PrazoDaManifestacaoDeInteresse.Definir(
                command.ProcessoSeletivoId, vigente.VersaoConfiguracaoId, conferido.Value!, usuario.UserId!, agora));
    }

    private Result<PrazoDaManifestacaoDeInteresse?> Alteracao(DefinirPrazoDaManifestacaoCommand command,
        PrazoDaManifestacaoDeInteresse atual, bool faseOrganizadaEmChamadas, DateTimeOffset agora)
    {
        Result<TimeZoneInfo> fuso = fusos.Resolver();
        if (fuso.IsFailure)
        {
            return Result<PrazoDaManifestacaoDeInteresse?>.Failure(fuso.Error!);
        }

        Result<PeriodoDaManifestacao> periodo = ConferenciaDoPrazoDaManifestacao.ConferirAlteracao(
            faseOrganizadaEmChamadas, atual, command.Inicio, command.Fim, agora, fuso.Value!);

        return periodo.IsFailure
            ? Result<PrazoDaManifestacaoDeInteresse?>.ValidationFailure(periodo.Errors)
            : Result<PrazoDaManifestacaoDeInteresse?>.Success(atual.Alterar(periodo.Value!, usuario.UserId!, agora));
    }

    // O bloqueio do processo é compartilhado: dois pedidos simultâneos para a mesma chamada chegam aqui, e o índice único
    // recusa o segundo. As alterações são descartadas para a gravação automática que vem depois não repetir a falha (ADR-0119).
    private async Task<Result> GravarAsync(PrazoDaManifestacaoDeInteresse novo, CancellationToken cancellationToken)
    {
        prazos.Adicionar(novo);
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception excecao) when (
            OptimisticConcurrencyViolation.Is(excecao) || PrazoDaManifestacaoConstraintViolation.EhConflito(excecao))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.Failure(new DomainError("uniplus.concorrencia.conflito",
                "Outra pessoa definiu o prazo desta chamada ao mesmo tempo. Confira o prazo atual e, se ainda for preciso, envie o pedido de novo."));
        }
    }
}
