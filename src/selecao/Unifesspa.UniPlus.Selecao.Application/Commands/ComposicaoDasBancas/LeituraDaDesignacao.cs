namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Portarias;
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
/// Lê o que as designações precisam saber fora da composição: a configuração publicada vigente, as inscrições enviadas, o
/// que cada pessoa faz nas outras bancas do processo e os horários delas. Cada leitura serve só à conferência que depende dela.
/// </summary>
public sealed class LeituraDaDesignacao(IProcessoSeletivoRepository processos, IRegistroCodecsEnvelope codecs,
    IInscricaoDoSujeitoNoProcesso inscricoes, IAtuacoesDaPessoaNasBancas atuacoes, ICadastroDaBancaRepository cadastros)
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

    /// <summary>O que as pessoas das linhas dadas fazem nas outras bancas do processo e os horários das que são paralelas.</summary>
    internal Task<ContextoDosTitulares> TitularesEmOutrasBancasAsync(Guid processoId, BancasPublicadas publicadas,
        BancaResolvida banca, IReadOnlyCollection<PessoaDaBanca> pessoas, CancellationToken cancellationToken) =>
        EmOutrasBancasAsync(processoId, publicadas, banca, pessoas, cancellationToken);

    /// <summary>
    /// Quem atua na banca e o que essas pessoas fazem nas outras, para conferir a mudança dos períodos dela; nulo quando ninguém atua na
    /// banca. A configuração é lida aqui, depois do bloqueio de quem chama, e já traz a banca cadastrada durante a espera.
    /// </summary>
    internal async Task<Result<IntegrantesDaBanca?>> IntegrantesAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken)
    {
        IReadOnlyList<AtuacaoDeTitularEmBanca> naBanca = await atuacoes.ObterNaBancaAsync(processoId, bancaId, cancellationToken).ConfigureAwait(false);
        if (naBanca.Count == 0) { return Result<IntegrantesDaBanca?>.Success(null); }
        Result<BancasPublicadas?> lida = await BancasPublicadasAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure) { return Result<IntegrantesDaBanca?>.Failure(lida.Error!); }
        return Result<IntegrantesDaBanca?>.Success(lida.Value is { } publicadas && publicadas.Bancas.Buscar(bancaId) is { } banca
            ? new([.. publicadas.Resolver(naBanca)], await EmOutrasBancasAsync(
                processoId, publicadas, banca, [.. naBanca.Select(static integrante => integrante.Pessoa)], cancellationToken).ConfigureAwait(false))
            : null);
    }

    /// <summary>O que a pessoa substituta faz em outras bancas no período; nulo quando não atua em nenhuma.</summary>
    internal async Task<Contexto?> AtuacoesDaSubstitutaAsync(Guid processoId, BancasPublicadas publicadas, BancaResolvida banca,
        (PessoaDaBanca Pessoa, PeriodoDaSubstituicao Periodo) substituta, CancellationToken cancellationToken)
    {
        IReadOnlyList<AtuacaoDaPessoaEmBanca> lidas = await atuacoes.ObterEmOutrasBancasAsync(processoId, banca.BancaId,
            substituta.Pessoa, substituta.Periodo, cancellationToken).ConfigureAwait(false);
        return lidas.Count == 0 ? null :
            await ContextoDaSubstitutaAsync(processoId, publicadas, banca, lidas, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>As atuações lidas da pessoa substituta, com as bancas resolvidas e os horários das que são paralelas.</summary>
    internal async Task<Contexto> ContextoDaSubstitutaAsync(Guid processoId, BancasPublicadas publicadas, BancaResolvida banca,
        IReadOnlyList<AtuacaoDaPessoaEmBanca> lidas, CancellationToken cancellationToken)
    {
        Atuacao[] emOutras = [.. lidas.Select(publicadas.Bancas.AtuacaoNaBanca).OfType<Atuacao>()];
        return new(banca, emOutras) { Horarios = await HorariosAsync(processoId, banca, emOutras, cancellationToken).ConfigureAwait(false) };
    }

    private async Task<ContextoDosTitulares> EmOutrasBancasAsync(Guid processoId, BancasPublicadas publicadas, BancaResolvida banca,
        IReadOnlyCollection<PessoaDaBanca> pessoas, CancellationToken cancellationToken)
    {
        IReadOnlyList<AtuacaoDeTitularEmBanca> lidas = pessoas.Count == 0 ? [] :
            await atuacoes.ObterTitularesEmOutrasBancasAsync(processoId, banca.BancaId, pessoas, cancellationToken).ConfigureAwait(false);
        AtuacaoDeTitular[] emOutras = [.. publicadas.Resolver(lidas)];
        BancaResolvida[] outras = [.. emOutras.Select(static titular => titular.Atuacao.Banca)];
        IReadOnlyDictionary<Guid, CadastroNaRevisao> lidos = await CadastrosAsync(processoId, banca, outras, cancellationToken).ConfigureAwait(false);
        return new(banca, emOutras)
        {
            Horarios = HorariosDeTrabalhoDasBancas.Dos(lidos.Values.Select(l => l.Cadastro)),
            Nomes = outras.Where(outra => AtuacaoEmBancaParalela.EhParalela(banca, outra)).Select(static outra => outra.BancaId)
                .Distinct().ToDictionary(id => id, id => lidos.GetValueOrDefault(id)?.Cadastro.Nome ??
                    publicadas.Analises.First(analise => analise.TemABanca(id)).NomeSemCadastro(id)),
        };
    }

    private async Task<HorariosDeTrabalhoDasBancas> HorariosAsync(Guid processoId, BancaResolvida banca, IEnumerable<Atuacao> emOutras,
        CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, CadastroNaRevisao> lidos = await CadastrosAsync(processoId, banca,
            emOutras.Select(static atuacao => atuacao.Banca), cancellationToken).ConfigureAwait(false);
        return HorariosDeTrabalhoDasBancas.Dos(lidos.Values.Select(static lido => lido.Cadastro));
    }

    private async Task<IReadOnlyDictionary<Guid, CadastroNaRevisao>> CadastrosAsync(Guid processoId, BancaResolvida banca,
        IEnumerable<BancaResolvida> outras, CancellationToken cancellationToken)
    {
        Guid[] paralelas = [.. outras.Where(outra => AtuacaoEmBancaParalela.EhParalela(banca, outra))
            .Select(static outra => outra.BancaId).Distinct()];
        return paralelas.Length == 0 ? new Dictionary<Guid, CadastroNaRevisao>() :
            await cadastros.ListarParaLeituraAsync(processoId, [banca.BancaId, .. paralelas], cancellationToken).ConfigureAwait(false);
    }
}
