namespace Unifesspa.UniPlus.Selecao.Application.Services;

using AcessoPelaBanca;

using Commands.NotasDoEnem;

using Domain.Errors;
using Domain.Interfaces;

using DTOs;
using DTOs.NotasDoEnem;

using Kernel.Results;

using Permissoes;

using Queries.NotasDoEnem;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

public sealed class ConsultaDosConflitosDoInep(
    ResolvedorDoEscopoDeNotasDoEnem escopos, ILeitorDosConflitosDoRetornoDoInep leitor, IVerificadorDeAcesso verificador,
    ILoteDeNotasDoEnemRepository lotes, ContextoDaVersaoFixadaResolver contexto, TimeProvider relogio)
{
    public async Task<Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>> ConsultarAsync(
        ListarConflitosDoRetornoDoInepQuery query, Guid? ocorrencia, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(escopos);
        ArgumentNullException.ThrowIfNull(leitor);
        ArgumentNullException.ThrowIfNull(verificador);
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(query.ProcessoSeletivoId, query.EtapaProcessoId,
            query.Edicao, query.VersaoConfiguracaoAutorizadaId, false, cancellationToken).ConfigureAwait(false);
        if (escopo.IsFailure) return Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>.Failure(escopo.Error!);
        return await ConsultarNoEscopoAsync(query, ocorrencia, escopo.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>> ConsultarNoEscopoAsync(
        ListarConflitosDoRetornoDoInepQuery query, Guid? ocorrencia, EscopoDeNotasDoEnem escopo, CancellationToken cancellationToken)
    {
        AtoAutorizadoDaBanca? ato = AtoAutorizadoDaBanca.DaConsultaAoInep(escopo.VersaoConfiguracaoId, escopo.Configuracao, escopo.EtapaProcessoId);
        DateTimeOffset agora = relogio.GetUtcNow();
        bool periodoAberto = ato is not null && ResolvedorDoEscopoDeNotasDoEnem.ConferirPeriodoDaFase(escopo.Configuracao, ato.Fase.FaseId, agora) is null;
        DecisaoPermitida? decisao = await DecidirIdentificadorAsync(escopo, ato, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ConflitoDoRetornoDoInep>? conflitos = await LerAsync(query, ocorrencia, cancellationToken).ConfigureAwait(false);
        if (conflitos is null) return Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>.Failure(new DomainError(NotasDoEnemErrorCodes.ConflitoNaoEncontrado, "O conflito informado não pertence a esta edição do processo."));
        if (decisao is not null) await RegistrarAcessosAsync(decisao, conflitos, cancellationToken).ConfigureAwait(false);
        DadosDosCandidatosDoConflito dados = await ObterDadosAsync(conflitos, query.ProcessoSeletivoId, decisao is not null, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>.Success(ConflitoDoRetornoDoInepMontador.Montar(conflitos, escopo.Configuracao, decisao is not null, escopo.EtapaProcessoId, EdicaoDoEnemDaNota.De(escopo.EdicaoCodigo).Ano, dados, periodoAberto));
    }

    private async Task<DadosDosCandidatosDoConflito> ObterDadosAsync(IReadOnlyList<ConflitoDoRetornoDoInep> conflitos,
        Guid processoId, bool permitido, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, InscritoDoLote> inscritos = permitido
            ? await lotes.ObterInscritosAsync([.. conflitos.Select(c => c.Inscricao.Id).Distinct()], cancellationToken).ConfigureAwait(false)
            : new Dictionary<Guid, InscritoDoLote>();
        Dictionary<(Guid ProcessoSeletivoId, Guid VersaoFormularioId), IReadOnlyList<OfertaDeCursoCertameDto>> versoes = await contexto.OfertasDasVersoesAsync(conflitos.Select(c => (processoId, c.Inscricao.VersaoFormularioId)), cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> ofertas = [];
        foreach (InscricaoDoConflito inscricao in conflitos.Select(c => c.Inscricao))
        {
            Dictionary<Guid, string> nomes = OfertasEscolhidas.NomesDe(versoes.GetValueOrDefault((processoId, inscricao.VersaoFormularioId)) ?? []);
            ofertas[inscricao.Id] = OfertasEscolhidas.Montar(inscricao.PrimeiraOpcao, inscricao.SegundaOpcao, nomes);
        }
        return new(inscritos, ofertas);
    }

    private Task RegistrarAcessosAsync(DecisaoPermitida decisao, IReadOnlyList<ConflitoDoRetornoDoInep> conflitos, CancellationToken cancellationToken) =>
        verificador.RegistrarParaCadaAsync(decisao, ResourceTiposSelecao.Inscricao,
            [.. conflitos.Select(static conflito => conflito.Inscricao.Id).Distinct()], resourceEhInscricao: true, cancellationToken);

    private async Task<IReadOnlyList<ConflitoDoRetornoDoInep>?> LerAsync(ListarConflitosDoRetornoDoInepQuery query,
        Guid? ocorrencia, CancellationToken cancellationToken)
    {
        if (ocorrencia is null) return await leitor.ListarAsync(query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, cancellationToken).ConfigureAwait(false);
        ConflitoDoRetornoDoInep? conflito = await leitor.ObterAsync(query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, ocorrencia.Value, cancellationToken).ConfigureAwait(false);
        return conflito is null ? null : [conflito];
    }

    internal async Task<DecisaoPermitida?> DecidirIdentificadorAsync(EscopoDeNotasDoEnem escopo, CancellationToken cancellationToken)
        => await DecidirIdentificadorAsync(escopo, AtoAutorizadoDaBanca.DaConsultaAoInep(escopo.VersaoConfiguracaoId, escopo.Configuracao, escopo.EtapaProcessoId), cancellationToken).ConfigureAwait(false);

    private async Task<DecisaoPermitida?> DecidirIdentificadorAsync(EscopoDeNotasDoEnem escopo, AtoAutorizadoDaBanca? ato, CancellationToken cancellationToken)
    {
        if (ato is null) return null;
        Result<ResourceContext> recurso = ato.Recurso(escopo.ProcessoSeletivoId, PermissaoSelecao.DadosIdentificadoresConsultar.Requisito.Sensibilidade);
        if (recurso.IsFailure) return null;
        return await verificador.AvaliarAsync(PermissaoSelecao.DadosIdentificadoresConsultar.Requisito,
            recurso.Value!, cancellationToken).ConfigureAwait(false) as DecisaoPermitida;
    }
}
