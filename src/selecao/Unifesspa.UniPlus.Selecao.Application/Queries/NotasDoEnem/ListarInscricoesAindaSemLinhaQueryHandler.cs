namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Microsoft.Extensions.Logging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static partial class ListarInscricoesAindaSemLinhaQueryHandler
{
    public static async Task<Result<ListarInscricoesAindaSemLinhaResult>> Handle(
        ListarInscricoesAindaSemLinhaQuery query, ResolvedorDoEscopoDeNotasDoEnem escopos,
        IInscricoesAindaSemLinhaDoEnemReader reader, ILoteDeNotasDoEnemRepository lotes,
        ContextoDaVersaoFixadaResolver contexto, ILogger<ListarInscricoesAindaSemLinhaLog> logger,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(escopos);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(lotes);
        ArgumentNullException.ThrowIfNull(contexto);
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(
            query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, exigeNotaDoEnem: false,
            cancellationToken).ConfigureAwait(false);
        if (escopo.IsFailure)
        {
            return Result<ListarInscricoesAindaSemLinhaResult>.Failure(escopo.Error!);
        }
        return await ConsultarAsync(query, reader, lotes, contexto, logger, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<ListarInscricoesAindaSemLinhaResult>> ConsultarAsync(
        ListarInscricoesAindaSemLinhaQuery query, IInscricoesAindaSemLinhaDoEnemReader reader,
        ILoteDeNotasDoEnemRepository lotes, ContextoDaVersaoFixadaResolver contexto,
        ILogger logger, CancellationToken cancellationToken)
    {
        PaginaDeInscricoesAindaSemLinha pagina = await reader.ListarAsync(new PedidoDeInscricoesAindaSemLinha(
            query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, query.DepoisDoId,
            query.Limite, query.Direcao, query.IncluirTotal), cancellationToken).ConfigureAwait(false);
        InscricaoAindaSemLinhaDoEnemDto[] itens = await MontarItensAsync(query, pagina, lotes, contexto, cancellationToken).ConfigureAwait(false);
        RegistrarListagem(logger, itens.Length);
        return Result<ListarInscricoesAindaSemLinhaResult>.Success(new ListarInscricoesAindaSemLinhaResult(
            itens, pagina.HaAnterior && itens.Length > 0 ? ("id", itens[0].InscricaoId) : null,
            pagina.HaProxima && itens.Length > 0 ? ("id", itens[^1].InscricaoId) : null, pagina.Total));
    }

    private static async Task<InscricaoAindaSemLinhaDoEnemDto[]> MontarItensAsync(
        ListarInscricoesAindaSemLinhaQuery query, PaginaDeInscricoesAindaSemLinha pagina,
        ILoteDeNotasDoEnemRepository lotes, ContextoDaVersaoFixadaResolver contexto, CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<Guid, InscritoDoLote> inscritos = await lotes.ObterInscritosAsync(pagina.InscricaoIds, cancellationToken).ConfigureAwait(false);
        Dictionary<(Guid ProcessoSeletivoId, Guid VersaoFormularioId), IReadOnlyList<OfertaDeCursoCertameDto>> versoes = await contexto
            .OfertasDasVersoesAsync(inscritos.Values.Select(i => (query.ProcessoSeletivoId, i.VersaoFormularioId)), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> ofertas = OfertasEscolhidas.DosInscritos(
            inscritos, versoes.ToDictionary(static v => v.Key.VersaoFormularioId, static v => v.Value));
        return [.. pagina.InscricaoIds.Select(id => CriarItem(id, inscritos, ofertas))];
    }

    private static InscricaoAindaSemLinhaDoEnemDto CriarItem(Guid id,
        IReadOnlyDictionary<Guid, InscritoDoLote> inscritos, IReadOnlyDictionary<Guid, IReadOnlyList<OfertaEscolhidaDto>> ofertas)
    {
        InscritoDoLote? inscrito = inscritos.GetValueOrDefault(id);
        return new(id, inscrito?.NumeroDeInscricao, inscrito?.Nome, inscrito?.CpfMascarado, ofertas.GetValueOrDefault(id));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Listadas {Quantidade} inscrições ainda sem linha do ENEM.")]
    private static partial void RegistrarListagem(ILogger logger, int quantidade);
}

public sealed class ListarInscricoesAindaSemLinhaLog;
