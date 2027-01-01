namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Grava a sessão e reconhece, na gravação, que outra pessoa mudou antes a sessão, a participação ou a presença.</summary>
public sealed class GravacaoDaAgenda(IUnitOfWork unidade)
{
    private const string PrimeiraParticipacao = "ux_participantes_da_sessao_primeira";
    private const string ParticipacaoJaSucedida = "ux_participantes_da_sessao_anterior";
    private const string PresencaJaRegistrada = "ux_presencas_na_sessao_numero";

    /// <param name="sessao">A sessão já alterada na memória.</param>
    /// <param name="seUmaSessaoMudou">A recusa de quem perdeu a disputa por uma das sessões gravadas.</param>
    /// <param name="cancellationToken">Interrompe a gravação.</param>
    internal async Task<Result<SessaoDaBancaGravadaDto>> GravarAsync(
        SessaoAgendada sessao, DomainError seUmaSessaoMudou, CancellationToken cancellationToken)
    {
        Result resultado = await SalvarAsync(seUmaSessaoMudou, cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess ? Result<SessaoDaBancaGravadaDto>.Success(new(sessao.Id, sessao.VersaoDaSessao))
            : Result<SessaoDaBancaGravadaDto>.Failure(resultado.Error!);
    }

    internal async Task<Result<IReadOnlyList<SessaoDaBancaGravadaDto>>> GravarVariasAsync(
        IReadOnlyList<SessaoAgendada> sessoes, CancellationToken cancellationToken)
    {
        Result resultado = await SalvarAsync(SessaoDaBancaErrors.AlteradaPorOutraPessoa(), cancellationToken).ConfigureAwait(false);
        return resultado.IsSuccess
            ? Result<IReadOnlyList<SessaoDaBancaGravadaDto>>.Success([.. sessoes.Select(static s => new SessaoDaBancaGravadaDto(s.Id, s.VersaoDaSessao))])
            : Result<IReadOnlyList<SessaoDaBancaGravadaDto>>.Failure(resultado.Error!.Code == SessaoDaBancaErrorCodes.PrecondicaoFalhou
                ? SessaoDaBancaErrors.AlteradaPorOutraPessoa() : resultado.Error!);
    }

    private async Task<Result> SalvarAsync(DomainError seUmaSessaoMudou, CancellationToken cancellationToken)
    {
        try
        {
            await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception excecao) when (DisputaPerdida(excecao, seUmaSessaoMudou) is { } recusa)
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result.Failure(recusa);
        }
    }

    /// <summary>Grava como <see cref="GravarAsync"/> e entrega os avisos às pessoas da sessão só quando gravou.</summary>
    internal async Task<(Result<SessaoDaBancaGravadaDto> Resposta, IEnumerable<object> Mensagens)> GravarComAvisosAsync(
        SessaoAgendada sessao, DomainError seUmaSessaoMudou, CancellationToken cancellationToken, IReadOnlyList<object>? pedidos = null)
    {
        Result<SessaoDaBancaGravadaDto> resultado = await GravarAsync(sessao, seUmaSessaoMudou, cancellationToken).ConfigureAwait(false);
        return (resultado, resultado.IsSuccess ? [.. sessao.DequeueDomainEvents(), .. pedidos ?? []] : []);
    }

    private static DomainError? DisputaPerdida(Exception excecao, DomainError seUmaSessaoMudou) =>
        OptimisticConcurrencyViolation.Is(excecao)
            ? seUmaSessaoMudou
            : ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao) switch
            {
                PrimeiraParticipacao => SessaoDaBancaErrors.JaTemSessao(),
                ParticipacaoJaSucedida => SessaoDaBancaErrors.ParticipacaoCitadaNaoVigente(),
                PresencaJaRegistrada => SessaoDaBancaErrors.PrecondicaoFalhou(),
                _ => null,
            };
}
