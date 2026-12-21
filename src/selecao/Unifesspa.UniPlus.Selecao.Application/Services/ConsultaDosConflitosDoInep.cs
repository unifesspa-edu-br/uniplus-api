namespace Unifesspa.UniPlus.Selecao.Application.Services;

using AcessoPelaBanca;

using Commands.NotasDoEnem;

using Domain.Errors;
using Domain.Interfaces;

using DTOs;
using DTOs.NotasDoEnem;

using Kernel.Results;

using Queries.NotasDoEnem;

using Unifesspa.UniPlus.Authorization.Contracts;

public sealed class ConsultaDosConflitosDoInep(
    ResolvedorDoEscopoDeNotasDoEnem escopos, ILeitorDosConflitosDoRetornoDoInep leitor, AcessoAosIdentificadoresDoInscritoPeloInep acesso,
    ILoteDeNotasDoEnemRepository lotes, ContextoDaVersaoFixadaResolver contexto, TimeProvider relogio)
{
    public async Task<Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>> ConsultarAsync(
        ListarConflitosDoRetornoDoInepQuery query, Guid? ocorrencia, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(escopos);
        ArgumentNullException.ThrowIfNull(leitor);
        ArgumentNullException.ThrowIfNull(acesso);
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
        DecisaoPermitida? decisao = await acesso.DecidirIdentificadorAsync(escopo, ato, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ConflitoDoRetornoDoInep>? conflitos = await LerAsync(query, ocorrencia, cancellationToken).ConfigureAwait(false);
        if (conflitos is null) return Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>.Failure(new DomainError(NotasDoEnemErrorCodes.ConflitoNaoEncontrado, "O conflito informado não pertence a esta edição do processo."));
        if (decisao is not null) await acesso.RegistrarAcessosAsync(decisao, [.. conflitos.Select(static conflito => conflito.Inscricao.Id)], cancellationToken).ConfigureAwait(false);
        DadosDosCandidatosDoConflito dados = await ObterDadosAsync(conflitos, query.ProcessoSeletivoId, decisao is not null, cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>.Success(ConflitoDoRetornoDoInepMontador.Montar(conflitos, escopo.Configuracao, decisao is not null, escopo.EtapaProcessoId, EdicaoDoEnemDaNota.De(escopo.EdicaoCodigo).Ano, dados, periodoAberto));
    }

    private async Task<DadosDosCandidatosDoConflito> ObterDadosAsync(IReadOnlyList<ConflitoDoRetornoDoInep> conflitos,
        Guid processoId, bool permitido, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, IdentificacaoDoInscrito> identificacoes = permitido
            ? await lotes.ObterIdentificacoesAsync([.. conflitos.Select(c => c.Inscricao.Id).Distinct()], cancellationToken).ConfigureAwait(false)
            : new Dictionary<Guid, IdentificacaoDoInscrito>();
        Dictionary<(Guid ProcessoSeletivoId, Guid VersaoFormularioId), IReadOnlyList<OfertaDeCursoCertameDto>> versoes = await contexto.OfertasDasVersoesAsync(conflitos.Select(c => (processoId, c.Inscricao.VersaoFormularioId)), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> ofertas = OfertasEscolhidas.DosInscritos(
            conflitos.Select(static c => (c.Inscricao.Id, c.Inscricao.VersaoFormularioId, c.Inscricao.PrimeiraOpcao, c.Inscricao.SegundaOpcao)),
            versoes.ToDictionary(static v => v.Key.VersaoFormularioId, static v => v.Value));
        return new(identificacoes, ofertas);
    }

    private async Task<IReadOnlyList<ConflitoDoRetornoDoInep>?> LerAsync(ListarConflitosDoRetornoDoInepQuery query,
        Guid? ocorrencia, CancellationToken cancellationToken)
    {
        if (ocorrencia is null) return await leitor.ListarAsync(query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, cancellationToken).ConfigureAwait(false);
        ConflitoDoRetornoDoInep? conflito = await leitor.ObterAsync(query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, ocorrencia.Value, cancellationToken).ConfigureAwait(false);
        return conflito is null ? null : [conflito];
    }
}
