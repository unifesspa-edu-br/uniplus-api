namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas.Salas;

using System.Security.Cryptography;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record PosseDasSalas(Guid Id, DateTimeOffset Ate, int Revisao, TrabalhoDaSala? Entrevista, TrabalhoDaSala? Discussao)
{
    public override string ToString() => nameof(PosseDasSalas);
}

internal sealed record TomadaDaPosse(PosseDasSalas? Posse, DateTimeOffset? TentarEm);

internal sealed class TomadaDaPosseDasSalas(
    IGravacaoEmTransacaoCurta gravacao, IAgendaDasBancasRepository agenda, IParametrosDaEntrevistaRepository parametros,
    ConfiguracaoVigenteDoProcesso configuracoes, TimeProvider relogio, ToleranciaDaPessoaNaSessao tolerancias)
{
    internal async Task<TomadaDaPosse> TomarAsync(AtualizarSalasDaSessao pedido, CancellationToken ct)
    {
        TomadaDaPosse resultado = new(null, null);
        await gravacao.ExecutarAsync(async token => resultado = await TomarNaTransacaoAsync(pedido, token).ConfigureAwait(false), ct).ConfigureAwait(false);
        return resultado;
    }

    private async Task<TomadaDaPosse> TomarNaTransacaoAsync(AtualizarSalasDaSessao pedido, CancellationToken ct)
    {
        await agenda.TravarSessoesAsync([pedido.SessaoId], pedido.BancaId, ct).ConfigureAwait(false);
        SessaoAgendada? sessao = await agenda.ObterNaBancaAsync(pedido.SessaoId, pedido.BancaId, ct).ConfigureAwait(false);
        if (sessao?.Salas is not { } salas || sessao.ProcessoSeletivoId != pedido.ProcessoSeletivoId) return new(null, null);
        DateTimeOffset agora = relogio.GetUtcNow();
        SalaDaSessao[] pendentes = [.. new[] { salas.Entrevista, salas.Discussao }.Where(sala => sala.TemTrabalhoPendente)];
        if (pendentes.Length == 0) return new(null, null);
        if (salas.PosseAte > agora) return new(null, salas.PosseAte);
        if (pendentes.All(sala => sala.ProximaTentativaEm > agora)) return new(null, pendentes.Min(sala => sala.ProximaTentativaEm));
        return await PrepararAsync(sessao, salas, agora, ct).ConfigureAwait(false);
    }

    private async Task<TomadaDaPosse> PrepararAsync(SessaoAgendada sessao, SalasDaSessao salas, DateTimeOffset agora, CancellationToken ct)
    {
        bool gravarDiscussao = VaiConfigurar(salas.Discussao) && await GravarDiscussaoAsync(sessao, agora, ct).ConfigureAwait(false);
        Guid id = Guid.NewGuid();
        salas.TomarPosse(id, agora);
        DateTimeOffset ate = salas.PosseAte!.Value;
        TrabalhoDaSala? entrevista = PrepararSala(sessao, salas.Entrevista, "entrevista", true, agora, ate);
        TrabalhoDaSala? discussao = PrepararSala(sessao, salas.Discussao, "discussao", gravarDiscussao, agora, ate);
        if (entrevista?.Situacao == SituacaoDaSala.PorCriar)
            entrevista = entrevista with { ToleranciaEmMinutos = await LerToleranciaAsync(sessao, ct).ConfigureAwait(false) };
        return new(new(id, ate, salas.Revisao, entrevista, discussao), null);
    }

    private async Task<int?> LerToleranciaAsync(SessaoAgendada sessao, CancellationToken ct)
    {
        SessaoMarcada marcada = new(sessao.BancaId, sessao.AgendadaEm);
        IReadOnlyDictionary<SessaoMarcada, int?> valores = await tolerancias.LerAsync(sessao.ProcessoSeletivoId, [marcada], ct).ConfigureAwait(false);
        return valores[marcada];
    }

    private static bool VaiConfigurar(SalaDaSessao sala) =>
        sala.Situacao is SituacaoDaSala.PorCriar or SituacaoDaSala.AguardandoConferencia or SituacaoDaSala.Configurando;

    private async Task<bool> GravarDiscussaoAsync(SessaoAgendada sessao, DateTimeOffset agora, CancellationToken ct)
    {
        Result<ConfiguracaoVigente> lida = await configuracoes.LerAsync(sessao.ProcessoSeletivoId, agora, ct).ConfigureAwait(false);
        if (lida.IsFailure) throw ConfiguracaoVigenteDoProcesso.FalhaDeLeitura(lida.Error!);
        ConfiguracaoPublicada configuracao = lida.Value!.Configuracao;
        AnaliseComBancas analise = configuracao.Cronograma.CronogramaFases.SelectMany(fase => AnaliseComBancas.Da(fase, configuracao))
            .First(analise => analise.TemABanca(sessao.BancaId));
        DefinicaoDosParametrosDaEntrevista? definicao = await parametros.ObterUltimaAsync(sessao.ProcessoSeletivoId, analise.PrimeiraBancaId, ct).ConfigureAwait(false);
        return definicao?.Parametros.GravaADiscussao ?? true;
    }

    private static TrabalhoDaSala? PrepararSala(SessaoAgendada sessao, SalaDaSessao sala, string nome, bool gravar, DateTimeOffset agora, DateTimeOffset ate)
    {
        if (!sala.TemTrabalhoPendente || sala.ProximaTentativaEm > agora) return null;
        if (sala.Situacao == SituacaoDaSala.PorCriar && sala.EventoId is null) sala.ReservarEvento(NovoIdentificador());
        return new(sala.Situacao, sala.EventoId!, $"{sessao.Id:N}-{nome}", sala.SalaId,
            new(sessao.IniciaEm, sessao.TerminaEm), gravar, ate.AddSeconds(-30));
    }

    private static string NovoIdentificador()
    {
        const string alfabeto = "0123456789abcdefghijklmnopqrstuv";
        byte[] bytes = RandomNumberGenerator.GetBytes(16);
        Span<char> resultado = stackalloc char[26];
        for (int i = 0; i < resultado.Length; i++)
        {
            int bit = i * 5, indice = bit / 8, deslocamento = bit % 8;
            int valor = bytes[indice] << 8 | (indice + 1 < bytes.Length ? bytes[indice + 1] : 0);
            resultado[i] = alfabeto[(valor >> (11 - deslocamento)) & 31];
        }
        return new string(resultado);
    }
}
