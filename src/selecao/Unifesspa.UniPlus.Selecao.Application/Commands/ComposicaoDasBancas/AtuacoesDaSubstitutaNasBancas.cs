namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using BancaResolvida = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;
using Contexto = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.Contexto;

/// <summary>
/// Reúne o que a pessoa substituta faz nas outras bancas do processo, com o lugar, o tipo e as modalidades de cada banca lidos
/// da configuração publicada vigente, para a conferência das bancas paralelas.
/// </summary>
public sealed class AtuacoesDaSubstitutaNasBancas(IProcessoSeletivoRepository processos,
    IRegistroCodecsEnvelope codecs, IAtuacoesDaPessoaNasBancas atuacoes)
{
    /// <summary>O contexto a conferir, ou nulo quando não há o que conferir: substituta ou período inválidos, ou nenhuma atuação em outra banca.</summary>
    internal async Task<Result<Contexto?>> LerAsync(RegistrarSubstituicaoNaBancaCommand comando, ComposicaoDaBanca composicao,
        CancellationToken cancellationToken)
    {
        DesignacaoNaBanca? substituta = composicao.Designacoes.FirstOrDefault(d => d.Id == comando.SubstitutaId);
        if (substituta is null || !PeriodoDaSubstituicao.EhValido(comando.Inicio, comando.Fim)) { return Result<Contexto?>.Success(null); }
        IReadOnlyList<AtuacaoDaPessoaEmBanca> lidas = await atuacoes.ObterEmOutrasBancasAsync(comando.ProcessoId, comando.BancaId,
            substituta.Pessoa, PeriodoDaSubstituicao.Criar(comando.Inicio, comando.Fim), cancellationToken).ConfigureAwait(false);
        return lidas.Count == 0 ? Result<Contexto?>.Success(null) :
            await ResolverAsync(comando, lidas, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<Contexto?>> ResolverAsync(RegistrarSubstituicaoNaBancaCommand comando,
        IReadOnlyList<AtuacaoDaPessoaEmBanca> lidas, CancellationToken cancellationToken)
    {
        VersaoConfiguracao? versao = await processos.ObterVersaoAtualAsync(comando.ProcessoId, cancellationToken).ConfigureAwait(false);
        if (versao is null) { return Result<Contexto?>.Success(null); }
        Result<EnvelopeReidratado> envelope = codecs.Reidratar(versao);
        if (envelope.IsFailure) { return Result<Contexto?>.Failure(envelope.Error!); }
        IReadOnlyDictionary<Guid, BancaResolvida> bancas = BancasResolvidasDaConfiguracao.Das(envelope.Value!.Configuracao);
        return Result<Contexto?>.Success(bancas.TryGetValue(comando.BancaId, out BancaResolvida? atual) ? new Contexto(atual, Atuacoes(lidas, bancas)) : null);
    }

    private static List<AtuacaoEmBancaParalela.Atuacao> Atuacoes(IReadOnlyList<AtuacaoDaPessoaEmBanca> lidas,
        IReadOnlyDictionary<Guid, BancaResolvida> bancas) =>
        [.. lidas.Where(atuacao => bancas.ContainsKey(atuacao.BancaId))
            .Select(atuacao => new AtuacaoEmBancaParalela.Atuacao(bancas[atuacao.BancaId], atuacao.Inicio, atuacao.Fim))];
}
