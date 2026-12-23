namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Atuacao = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.Atuacao;
using AtuacaoDeTitular = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.AtuacaoDeTitular;
using BancaResolvida = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.BancaResolvida;
using Contexto = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.Contexto;
using ContextoDosTitulares = Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas.AtuacaoEmBancaParalela.ContextoDosTitulares;

/// <summary>
/// Lê o que as designações precisam saber fora da composição: a configuração publicada vigente, as inscrições enviadas e o
/// que cada pessoa faz nas outras bancas do processo. Cada leitura serve só à conferência que depende dela.
/// </summary>
public sealed class LeituraDaDesignacao(IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs,
    IInscricaoDoSujeitoNoProcesso inscricoes, IAtuacoesDaPessoaNasBancas atuacoes)
{
    internal Task<Result<BancasPublicadas?>> BancasPublicadasAsync(Guid processoId, CancellationToken cancellationToken) =>
        BancasPublicadasDoProcesso.LerAsync(processos, codecs, processoId, cancellationToken);

    internal Task<bool> TemInscricaoEnviadaAsync(PessoaDaBanca pessoa, Guid processoId, CancellationToken cancellationToken) =>
        inscricoes.TemInscricaoEnviadaAsync(pessoa.Emissor, pessoa.ContaId, processoId, cancellationToken);

    /// <summary>As linhas, entre as dadas, cuja pessoa tem inscrição enviada no processo.</summary>
    internal async Task<HashSet<Guid>> ImpedidasPorInscricaoAsync(Guid processoId, IReadOnlyList<DesignacaoNaBanca> linhas,
        CancellationToken cancellationToken)
    {
        HashSet<Guid> impedidas = [];
        foreach (DesignacaoNaBanca linha in linhas)
        {
            bool impedida = await TemInscricaoEnviadaAsync(linha.Pessoa, processoId, cancellationToken).ConfigureAwait(false);
            if (impedida) { impedidas.Add(linha.Id); }
        }
        return impedidas;
    }

    /// <summary>As titularidades, nas outras bancas do processo, das pessoas das linhas dadas, numa só consulta.</summary>
    internal async Task<ContextoDosTitulares> TitularesEmOutrasBancasAsync(Guid processoId, BancasPublicadas publicadas,
        Guid bancaId, IReadOnlyList<DesignacaoNaBanca> linhas, CancellationToken cancellationToken)
    {
        IReadOnlyList<AtuacaoDeTitularEmBanca> lidas = linhas.Count == 0 ? [] : await atuacoes.ObterTitularesEmOutrasBancasAsync(
            processoId, bancaId, [.. linhas.Select(l => l.Pessoa)], cancellationToken).ConfigureAwait(false);
        return new(publicadas.Bancas.Buscar(bancaId)!, [.. lidas
            .Select(t => publicadas.Bancas.AtuacaoNaBanca(t.Atuacao) is { } atuacao ? new AtuacaoDeTitular(t.Pessoa, atuacao) : null)
            .OfType<AtuacaoDeTitular>()]);
    }

    /// <summary>O que a pessoa substituta faz em outras bancas no período; nulo quando não atua em nenhuma.</summary>
    internal async Task<Contexto?> AtuacoesDaSubstitutaAsync(Guid processoId, BancasPublicadas publicadas, Guid bancaId,
        (PessoaDaBanca Pessoa, PeriodoDaSubstituicao Periodo) substituta, CancellationToken cancellationToken)
    {
        IReadOnlyList<AtuacaoDaPessoaEmBanca> lidas = await atuacoes.ObterEmOutrasBancasAsync(processoId, bancaId,
            substituta.Pessoa, substituta.Periodo, cancellationToken).ConfigureAwait(false);
        return lidas.Count == 0 ? null :
            new Contexto(publicadas.Bancas.Buscar(bancaId)!, [.. lidas.Select(publicadas.Bancas.AtuacaoNaBanca).OfType<Atuacao>()]);
    }
}
