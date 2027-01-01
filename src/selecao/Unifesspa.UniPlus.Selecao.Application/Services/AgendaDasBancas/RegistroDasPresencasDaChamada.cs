namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere as sessões de uma chamada e grava todas as presenças juntas.</summary>
public sealed class RegistroDasPresencasDaChamada(AcessoAAgendaSobTrava acessos, IAgendaDasBancasRepository agenda,
    LeituraParaRegistrarPresencas leitura, RegistroDasPresencas registro, GravacaoDaAgenda gravacao)
{
    internal async Task<Result<IReadOnlyList<SessaoDaBancaGravadaDto>>> RegistrarAsync(RegistrarPresencasDaChamadaCommand command,
        IReadOnlyList<PresencasPedidas> pedidas, TextoSensivelCifrado? justificativa, PessoaDaBanca autora, DateTimeOffset instante,
        IReadOnlyList<FieldError> gerais, CancellationToken cancellationToken)
    {
        DomainError? recusa = await acessos.RecusaAsync(command.Acesso, command.ProcessoSeletivoId, instante, cancellationToken).ConfigureAwait(false);
        if (recusa is not null) return Result<IReadOnlyList<SessaoDaBancaGravadaDto>>.Failure(recusa);
        Result<IReadOnlyList<SessaoAgendada?>> obtidas = await ObterSessoesAsync(command, cancellationToken).ConfigureAwait(false);
        if (obtidas.IsFailure) return Result<IReadOnlyList<SessaoDaBancaGravadaDto>>.ValidationFailure(obtidas.Errors);
        Result<IReadOnlyList<PresencasDeUmaSessao>> lidas = await LerAsync(command, obtidas.Value!, pedidas, instante, cancellationToken).ConfigureAwait(false);
        if (lidas.IsFailure) return Result<IReadOnlyList<SessaoDaBancaGravadaDto>>.ValidationFailure(lidas.Errors);
        Result<IReadOnlyList<PresencasConferidas>> conferidas = ConferenciaDeVariasSessoes.Conferir(lidas.Value!,
            !string.IsNullOrWhiteSpace(command.JustificativaDaCorrecao), lidas.Value!.Count == pedidas.Count);
        FieldError[] recusas = [.. gerais, .. RecusasDasVersoes(command, obtidas.Value!), .. conferidas.Errors.Except(gerais)];
        if (recusas.Length > 0) return Result<IReadOnlyList<SessaoDaBancaGravadaDto>>.ValidationFailure(recusas);
        SessaoAgendada[] sessoes = [.. obtidas.Value!.OfType<SessaoAgendada>()];
        for (int i = 0; i < sessoes.Length; i++)
            await registro.AdicionarAsync(sessoes[i], conferidas.Value![i], justificativa, autora, cancellationToken).ConfigureAwait(false);
        return await gravacao.GravarVariasAsync(sessoes, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyList<SessaoAgendada?>>> ObterSessoesAsync(RegistrarPresencasDaChamadaCommand command, CancellationToken cancellationToken)
    {
        var sessoes = new List<SessaoAgendada?>();
        foreach (PresencasDaSessaoInformadas pedida in command.Sessoes ?? [])
        {
            if (pedida.SessaoId is not { } id || id == Guid.Empty)
            {
                sessoes.Add(null);
                continue;
            }
            SessaoAgendada? sessao = await agenda.ObterNaBancaAsync(id, command.Acesso.Ato.Vinculos.BancaId, cancellationToken).ConfigureAwait(false);
            if (sessao is null || sessao.ProcessoSeletivoId != command.ProcessoSeletivoId || sessao.ChamadaId != command.ChamadaId)
                return Result<IReadOnlyList<SessaoAgendada?>>.Failure(SessaoDaBancaErrors.NaoEncontrada());
            sessoes.Add(sessao);
        }
        return Result<IReadOnlyList<SessaoAgendada?>>.Success(sessoes);
    }

    private static IEnumerable<FieldError> RecusasDasVersoes(RegistrarPresencasDaChamadaCommand command, IReadOnlyList<SessaoAgendada?> sessoes) =>
        sessoes.SelectMany((sessao, i) => sessao is null || command.Sessoes![i].VersaoDaSessao is null || sessao.VersaoDaSessao == command.Sessoes[i].VersaoDaSessao
            ? Array.Empty<FieldError>() : [new FieldError($"sessoes[{i}].versaoDaSessao", SessaoDaBancaErrors.AlteradaPorOutraPessoa())]);

    private async Task<Result<IReadOnlyList<PresencasDeUmaSessao>>> LerAsync(RegistrarPresencasDaChamadaCommand command,
        IReadOnlyList<SessaoAgendada?> sessoes, IReadOnlyList<PresencasPedidas> pedidas, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        var lidas = new List<PresencasDeUmaSessao>();
        for (int i = 0; i < sessoes.Count; i++)
        {
            if (sessoes[i] is not { } sessao) continue;
            SessaoAAlterar alvo = new(command.ProcessoSeletivoId, command.Acesso, sessao.Id, PrecondicaoIfMatch.Curinga);
            PresencasPreparadas pedido = new(alvo, pedidas[i], null);
            Result<PresencasLidas> dados = await leitura.LerAsync(sessao, pedido, instante, cancellationToken).ConfigureAwait(false);
            if (dados.IsFailure) return Result<IReadOnlyList<PresencasDeUmaSessao>>.Failure(dados.Error!);
            lidas.Add(new(sessao, pedido.Pedidas, dados.Value!, instante) { PosicaoNoPedido = i });
        }
        return Result<IReadOnlyList<PresencasDeUmaSessao>>.Success(lidas);
    }
}
