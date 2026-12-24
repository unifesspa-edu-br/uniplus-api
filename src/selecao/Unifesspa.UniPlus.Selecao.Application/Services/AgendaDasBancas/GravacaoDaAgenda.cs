namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Grava a sessão e reconhece, na gravação, que outra pessoa mudou antes a sessão ou a participação.</summary>
public sealed class GravacaoDaAgenda(IUnitOfWork unidade)
{
    private const string PrimeiraParticipacao = "ux_participantes_da_sessao_primeira";
    private const string ParticipacaoJaSucedida = "ux_participantes_da_sessao_anterior";

    /// <param name="sessao">A sessão já alterada na memória.</param>
    /// <param name="seUmaSessaoMudou">A recusa de quem perdeu a disputa por uma das sessões gravadas.</param>
    /// <param name="cancellationToken">Interrompe a gravação.</param>
    internal async Task<Result<SessaoDaBancaGravadaDto>> GravarAsync(
        SessaoAgendada sessao, DomainError seUmaSessaoMudou, CancellationToken cancellationToken)
    {
        try
        {
            await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result<SessaoDaBancaGravadaDto>.Success(new(sessao.Id, sessao.VersaoDaSessao));
        }
        catch (Exception excecao) when (DisputaPerdida(excecao, seUmaSessaoMudou) is { } recusa)
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result<SessaoDaBancaGravadaDto>.Failure(recusa);
        }
    }

    private static DomainError? DisputaPerdida(Exception excecao, DomainError seUmaSessaoMudou) =>
        OptimisticConcurrencyViolation.Is(excecao)
            ? seUmaSessaoMudou
            : ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao) switch
            {
                PrimeiraParticipacao => SessaoDaBancaErrors.JaTemSessao(),
                ParticipacaoJaSucedida => SessaoDaBancaErrors.ParticipacaoCitadaNaoVigente(),
                _ => null,
            };
}
