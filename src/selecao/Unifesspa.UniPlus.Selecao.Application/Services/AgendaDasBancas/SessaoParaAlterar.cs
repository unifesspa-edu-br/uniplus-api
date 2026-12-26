namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Obtém a sessão que se vai alterar, com os bloqueios já tomados (<see cref="TravasDaAgenda"/>). O acesso, a existência da sessão na
/// banca e a versão que quem altera leu são conferidos nesta ordem, e cada recusa interrompe o pedido.
/// </summary>
public sealed class SessaoParaAlterar(AcessoAAgendaSobTrava acessos, IAgendaDasBancasRepository agenda)
{
    internal async Task<Result<SessaoAgendada>> ObterAsync(SessaoAAlterar alvo, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        if (await acessos.RecusaAsync(alvo.Acesso, alvo.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false) is { } recusa)
        {
            return Result<SessaoAgendada>.Failure(recusa);
        }

        SessaoAgendada? sessao = await agenda
            .ObterNaBancaAsync(alvo.SessaoId, alvo.Acesso.Ato.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
        return sessao is null ? Result<SessaoAgendada>.Failure(SessaoDaBancaErrors.NaoEncontrada()) : NaVersaoLida(sessao, alvo);
    }

    private static Result<SessaoAgendada> NaVersaoLida(SessaoAgendada sessao, SessaoAAlterar alvo)
    {
        Result precondicao = sessao.ConferirPrecondicao(alvo.Precondicao);
        return precondicao.IsSuccess ? Result<SessaoAgendada>.Success(sessao) : Result<SessaoAgendada>.Failure(precondicao.Error!);
    }
}
