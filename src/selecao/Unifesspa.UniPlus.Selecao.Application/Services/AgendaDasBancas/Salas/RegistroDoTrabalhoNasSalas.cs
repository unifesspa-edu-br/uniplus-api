namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record ResultadosDasSalas(ResultadoDaSala? Entrevista, ResultadoDaSala? Discussao,
    LinkDaSalaCifrado? LinkDaEntrevista, LinkDaSalaCifrado? LinkDaDiscussao);

internal sealed class RegistroDoTrabalhoNasSalas(IGravacaoEmTransacaoCurta gravacao, IAgendaDasBancasRepository agenda, TimeProvider relogio)
{
    internal async Task<DateTimeOffset?> RegistrarAsync(AtualizarSalasDaSessao pedido, PosseDasSalas posse, ResultadosDasSalas resultados, CancellationToken ct)
    {
        DateTimeOffset? proxima = null;
        await gravacao.ExecutarAsync(async token => proxima = await RegistrarNaTransacaoAsync(pedido, posse, resultados, token).ConfigureAwait(false), ct).ConfigureAwait(false);
        return proxima;
    }

    private async Task<DateTimeOffset?> RegistrarNaTransacaoAsync(AtualizarSalasDaSessao pedido, PosseDasSalas posse, ResultadosDasSalas resultados, CancellationToken ct)
    {
        await agenda.TravarSessoesAsync([pedido.SessaoId], pedido.BancaId, ct).ConfigureAwait(false);
        SessaoAgendada? sessao = await agenda.ObterNaBancaAsync(pedido.SessaoId, pedido.BancaId, ct).ConfigureAwait(false);
        if (sessao?.Salas is not { } salas || sessao.ProcessoSeletivoId != pedido.ProcessoSeletivoId) return null;
        DateTimeOffset agora = relogio.GetUtcNow();
        if (!salas.PosseVale(posse.Id, agora) || salas.Revisao != posse.Revisao)
            return RegistrarProgresso(salas, posse, resultados, agora);
        if (IntegracaoDesligada(resultados)) { salas.LiberarPosse(posse.Id); return null; }
        return RegistrarResultado(sessao, salas, posse, resultados, agora);
    }

    private static DateTimeOffset? RegistrarResultado(SessaoAgendada sessao, SalasDaSessao salas, PosseDasSalas posse,
        ResultadosDasSalas resultados, DateTimeOffset agora)
    {
        Aplicar(salas.Entrevista, posse.Entrevista, resultados.Entrevista, agora);
        Aplicar(salas.Discussao, posse.Discussao, resultados.Discussao, agora);
        sessao.RegistrarLinksDasSalas(resultados.LinkDaEntrevista, resultados.LinkDaDiscussao);
        salas.LiberarPosse(posse.Id);
        return ProximaEntrega(salas, agora);
    }

    private static DateTimeOffset RegistrarProgresso(SalasDaSessao salas, PosseDasSalas posse, ResultadosDasSalas resultados, DateTimeOffset agora)
    {
        Progresso(salas.Entrevista, posse.Entrevista, resultados.Entrevista);
        Progresso(salas.Discussao, posse.Discussao, resultados.Discussao);
        salas.LiberarPosse(posse.Id);
        return agora;
    }

    private static void Progresso(SalaDaSessao sala, TrabalhoDaSala? trabalho, ResultadoDaSala? resultado)
    {
        if (trabalho is not null && resultado is not null)
            AplicacaoDoResultado.AplicarProgresso(sala, trabalho.Situacao, trabalho.EventoId, resultado);
    }

    private static void Aplicar(SalaDaSessao sala, TrabalhoDaSala? trabalho, ResultadoDaSala? resultado, DateTimeOffset agora)
    {
        if (trabalho is not null && resultado is not null) AplicacaoDoResultado.Aplicar(sala, trabalho.Situacao, resultado, agora);
    }

    private static bool IntegracaoDesligada(ResultadosDasSalas resultados) =>
        (resultados.Entrevista is null || resultados.Entrevista.Desfecho == DesfechoDoTrabalho.IntegracaoDesligada)
        && (resultados.Discussao is null || resultados.Discussao.Desfecho == DesfechoDoTrabalho.IntegracaoDesligada);

    private static DateTimeOffset? ProximaEntrega(SalasDaSessao salas, DateTimeOffset agora)
    {
        SalaDaSessao[] pendentes = [.. new[] { salas.Entrevista, salas.Discussao }.Where(sala => sala.TemTrabalhoPendente)];
        return pendentes.Length == 0 ? null : pendentes.Min(sala => sala.ProximaTentativaEm ?? agora);
    }
}
