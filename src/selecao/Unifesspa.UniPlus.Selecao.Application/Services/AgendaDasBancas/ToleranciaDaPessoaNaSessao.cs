namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que de uma sessão decide a tolerância de atraso dela.</summary>
/// <param name="BancaId">A banca que marcou a sessão.</param>
/// <param name="AgendadaEm">Quando a sessão foi marcada.</param>
internal sealed record SessaoMarcada(Guid BancaId, DateTimeOffset AgendadaEm);

/// <summary>
/// Lê a tolerância de atraso da pessoa candidata que valia quando cada sessão foi marcada: a da análise que a banca fazia na versão do edital
/// vigente naquele instante, identificada pela primeira banca que essa versão declara.
/// </summary>
public sealed class ToleranciaDaPessoaNaSessao(
    IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope registroCodecs, IParametrosDaEntrevistaRepository parametros)
{
    /// <returns>Os minutos de cada sessão informada; nulo quando a unidade não os tinha informado.</returns>
    /// <exception cref="InvalidOperationException">A versão vigente quando uma das sessões foi marcada não existe ou não pôde ser lida.</exception>
    internal async Task<IReadOnlyDictionary<SessaoMarcada, int?>> LerAsync(
        Guid processoId, IReadOnlyCollection<SessaoMarcada> sessoes, CancellationToken cancellationToken)
    {
        if (sessoes.Count == 0) return new Dictionary<SessaoMarcada, int?>();
        Dictionary<SessaoMarcada, Guid?> primeirasBancas = await PrimeirasBancasAsync(processoId, sessoes, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DefinicaoDosParametrosDaEntrevista> historico = await parametros
            .ListarHistoricoAsync(processoId, [.. primeirasBancas.Values.OfType<Guid>().Distinct()], cancellationToken).ConfigureAwait(false);
        return primeirasBancas.ToDictionary(
            static par => par.Key, par => Tolerancia(historico, par.Value, par.Key.AgendadaEm));
    }

    private async Task<Dictionary<SessaoMarcada, Guid?>> PrimeirasBancasAsync(
        Guid processoId, IReadOnlyCollection<SessaoMarcada> sessoes, CancellationToken cancellationToken)
    {
        VersoesDoProcessoLidas versoes = await VersoesDoProcessoLidas
            .DoProcessoAsync(processos, registroCodecs, processoId, cancellationToken).ConfigureAwait(false);
        return sessoes.Distinct().ToDictionary(
            static sessao => sessao, sessao => PrimeiraBancaDaAnalise(ConfiguracaoEm(versoes, sessao.AgendadaEm), sessao.BancaId));
    }

    private static ConfiguracaoPublicada ConfiguracaoEm(VersoesDoProcessoLidas versoes, DateTimeOffset instante)
    {
        VersaoConfiguracao vigente = versoes.VigenteEm(instante)
            ?? throw new InvalidOperationException("Nenhuma versão do edital vigorava quando a sessão foi marcada.");
        Result<EnvelopeReidratado> lida = versoes.Ler(vigente);
        return lida.IsSuccess ? lida.Value!.Configuracao : throw ConfiguracaoVigenteDoProcesso.FalhaDeLeitura(lida.Error!);
    }

    private static Guid? PrimeiraBancaDaAnalise(ConfiguracaoPublicada configuracao, Guid bancaId) =>
        configuracao.Cronograma.CronogramaFases.SelectMany(fase => AnaliseComBancas.Da(fase, configuracao))
            .FirstOrDefault(analise => analise.TemABanca(bancaId))?.PrimeiraBancaId;

    private static int? Tolerancia(IReadOnlyList<DefinicaoDosParametrosDaEntrevista> historico, Guid? primeiraBancaId, DateTimeOffset instante) =>
        historico.Where(definicao => definicao.BancaId == primeiraBancaId && definicao.DefinidaEm <= instante)
            .MaxBy(static definicao => definicao.Numero)?.ToleranciaDeAtrasoDaPessoaCandidataEmMinutos;
}
