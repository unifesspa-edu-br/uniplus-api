namespace Unifesspa.UniPlus.Selecao.Application.Services;

using System.Collections.Concurrent;

using AcessoPelaBanca;

using Commands.NotasDoEnem;

using Domain.Errors;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;
using DTOs.NotasDoEnem;

using Kernel.Results;

using Queries.NotasDoEnem;

public sealed class ConsultaDosConflitosDoInep(
    ResolvedorDoEscopoDeNotasDoEnem escopos, ILeitorDosConflitosDoRetornoDoInep leitor, AcessoAosIdentificadoresDoInscritoPeloInep acesso,
    ILoteDeNotasDoEnemRepository lotes, ContextoDaVersaoFixadaResolver contexto, TimeProvider relogio, ICifradorDeTextoSensivel cifrador)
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
        Result<AcessoAosInscritosDoInep> consulta = await acesso.DecidirConsultaAsync(escopo, ato, cancellationToken).ConfigureAwait(false);
        if (consulta.IsFailure) return Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>.Failure(consulta.Error!);
        IReadOnlyList<ConflitoDoRetornoDoInep>? conflitos = await LerAsync(query, ocorrencia, cancellationToken).ConfigureAwait(false);
        if (conflitos is null) return Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>.Failure(new DomainError(NotasDoEnemErrorCodes.ConflitoNaoEncontrado, "O conflito informado não pertence a esta edição do processo."));
        await acesso.RegistrarAcessosAsync(consulta.Value!, conflitos.Select(static conflito => conflito.Inscricao.Id), cancellationToken).ConfigureAwait(false);
        return Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>.Success(
            await MontarAsync(query.ProcessoSeletivoId, conflitos, escopo, PeriodoAberto(escopo, ato!), consulta.Value!.VeIdentificadores, cancellationToken).ConfigureAwait(false));
    }

    private bool PeriodoAberto(EscopoDeNotasDoEnem escopo, AtoAutorizadoDaBanca ato) =>
        ResolvedorDoEscopoDeNotasDoEnem.ConferirPeriodoDaFase(escopo.Configuracao, ato.Fase.FaseId, relogio.GetUtcNow()) is null;

    private async Task<IReadOnlyList<ConflitoDoRetornoDoInepDto>> MontarAsync(Guid processoId, IReadOnlyList<ConflitoDoRetornoDoInep> conflitos,
        EscopoDeNotasDoEnem escopo, bool periodoAberto, bool veIdentificadores, CancellationToken cancellationToken)
    {
        DadosDosCandidatosDoConflito dados = await ObterDadosAsync(conflitos, processoId, veIdentificadores, cancellationToken).ConfigureAwait(false);
        return ConflitoDoRetornoDoInepMontador.Montar(conflitos, escopo.Configuracao, veIdentificadores, escopo.EtapaProcessoId,
            EdicaoDoEnemDaNota.De(escopo.EdicaoCodigo).Ano, dados, periodoAberto);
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
        IReadOnlyDictionary<Guid, string> justificativas = permitido
            ? await DecifrarJustificativasAsync(conflitos, cancellationToken).ConfigureAwait(false)
            : new Dictionary<Guid, string>();
        return new(identificacoes, ofertas, justificativas);
    }

    private async Task<IReadOnlyDictionary<Guid, string>> DecifrarJustificativasAsync(
        IReadOnlyList<ConflitoDoRetornoDoInep> conflitos, CancellationToken cancellationToken)
    {
        ConcurrentDictionary<Guid, string> justificativas = new();
        await Parallel.ForEachAsync(conflitos.SelectMany(static conflito => conflito.Decisoes),
            new ParallelOptions { MaxDegreeOfParallelism = 16, CancellationToken = cancellationToken },
            async (decisao, token) =>
            {
                TextoSensivel texto = await cifrador.DecifrarAsync(decisao.Justificativa, token).ConfigureAwait(false);
                justificativas[decisao.Id] = texto.ParaTexto();
            }).ConfigureAwait(false);
        return justificativas;
    }

    private async Task<IReadOnlyList<ConflitoDoRetornoDoInep>?> LerAsync(ListarConflitosDoRetornoDoInepQuery query,
        Guid? ocorrencia, CancellationToken cancellationToken)
    {
        if (ocorrencia is null) return await leitor.ListarAsync(query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, cancellationToken).ConfigureAwait(false);
        ConflitoDoRetornoDoInep? conflito = await leitor.ObterAsync(query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, ocorrencia.Value, cancellationToken).ConfigureAwait(false);
        return conflito is null ? null : [conflito];
    }
}
