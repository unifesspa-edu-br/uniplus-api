namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

public sealed class CadastrosDaBancaReader(UniPlusDbContext contexto) : ICadastrosDaBancaReader
{
    private static readonly FiltroDeCadastros SemFiltro = new(null, null, null);

    public async Task<PaginaDeCadastros> ListarAsync(PedidoDeCadastros pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        IQueryable<AvaliacaoDaConvocacao> avaliacoes = Avaliacoes(pedido.Visiveis, pedido.Filtro);
        PaginaPedida pagina = pedido.Pagina;
        int? total = pagina.IncluirTotal ? await avaliacoes.CountAsync(cancellationToken).ConfigureAwait(false) : null;
        OrderedKeysetPage<AvaliacaoDaConvocacao> lida = await CursorKeyset.ApplyAsync(avaliacoes, CondicoesDe(pedido.Filtro),
            pagina.AfterSortKey, pagina.AfterId, pagina.Limit, pagina.Direction, cancellationToken).ConfigureAwait(false);
        return new(await ComEncaminhamentoAsync(lida.Items, cancellationToken).ConfigureAwait(false), lida.Previous, lida.Next, total);
    }

    public async Task<IReadOnlyList<CadastroRecebido>> ListarTodosAsync(
        CadastrosVisiveis visiveis, FiltroDeCadastros filtro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(visiveis);
        ArgumentNullException.ThrowIfNull(filtro);
        List<AvaliacaoDaConvocacao> lidas = await Avaliacoes(visiveis, filtro).OrderBy(static avaliacao => avaliacao.Id)
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        return await ComEncaminhamentoAsync(lidas, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CadastroRecebido>> ListarPorNumeroAsync(CadastrosVisiveis visiveis, FiltroDeCadastros filtro,
        string trechoDoNumero, int quantidade, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(visiveis);
        ArgumentNullException.ThrowIfNull(filtro);
        ArgumentException.ThrowIfNullOrEmpty(trechoDoNumero);
        List<AvaliacaoDaConvocacao> lidas = await ComONumero(Avaliacoes(visiveis, filtro), trechoDoNumero)
            .OrderBy(static avaliacao => avaliacao.Id).Take(quantidade).ToListAsync(cancellationToken).ConfigureAwait(false);
        return await ComEncaminhamentoAsync(lidas, cancellationToken).ConfigureAwait(false);
    }

    public async Task<CadastroRecebido?> ObterAsync(CadastrosVisiveis visiveis, Guid avaliacaoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(visiveis);
        var encontrada = await Avaliacoes(visiveis, SemFiltro)
            .Where(avaliacao => avaliacao.Id == avaliacaoId)
            .Select(avaliacao => new { Avaliacao = avaliacao, Versao = EF.Property<uint>(avaliacao, "Version") })
            .SingleOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (encontrada is null)
        {
            return null;
        }

        CadastroRecebido recebido = (await ComEncaminhamentoAsync([encontrada.Avaliacao], cancellationToken).ConfigureAwait(false)).Single();
        return recebido with { VersaoDaAvaliacao = encontrada.Versao };
    }

    public async Task<IReadOnlyList<CadastroRecebido>> ListarDaConvocacaoAsync(
        Guid convocacaoId, IReadOnlyCollection<Guid> bancaIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(bancaIds);
        var encontradas = await DaConvocacao(convocacaoId, bancaIds).OrderBy(static avaliacao => avaliacao.Id)
            .Select(static avaliacao => new { Avaliacao = avaliacao, Versao = EF.Property<uint>(avaliacao, "Version") })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<CadastroRecebido> recebidos = await ComEncaminhamentoAsync(
            [.. encontradas.Select(static encontrada => encontrada.Avaliacao)], cancellationToken).ConfigureAwait(false);
        return [.. recebidos.Zip(encontradas, static (recebido, encontrada) => recebido with { VersaoDaAvaliacao = encontrada.Versao })];
    }

    public async Task<IReadOnlyList<OrigemDosCadastros>> ListarOrigensAsync(CadastrosVisiveis visiveis, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(visiveis);
        IQueryable<AvaliacaoDaConvocacao> avaliacoes = Avaliacoes(visiveis, SemFiltro);
        IQueryable<EncaminhamentoDaConvocacao> visiveisNaBanca = contexto.EncaminhamentosDaConvocacao
            .Where(encaminhamento => avaliacoes.Any(avaliacao => avaliacao.EncaminhamentoId == encaminhamento.Id));
        return await OrigensSemRepeticao(visiveisNaBanca).ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<QuemConcluiuAPreAnalise>> ListarQuemConcluiuAPreAnaliseAsync(
        IReadOnlyCollection<Guid> convocacaoIds, IReadOnlyCollection<Guid> bancaIds, CancellationToken cancellationToken)
    {
        IQueryable<ConclusaoDaPreAnalise> conclusoes = contexto.ConclusoesDaPreAnalise;
        return await (from encaminhamento in contexto.EncaminhamentosDaConvocacao
                      join avaliacao in contexto.AvaliacoesDaConvocacao on encaminhamento.Id equals avaliacao.EncaminhamentoId
                      join conclusao in conclusoes on avaliacao.Id equals conclusao.AvaliacaoId
                      where convocacaoIds.Contains(encaminhamento.ConvocacaoId) && bancaIds.Contains(encaminhamento.BancaId)
                          && !conclusoes.Any(outra => outra.AvaliacaoId == avaliacao.Id && outra.Numero > conclusao.Numero)
                      select new QuemConcluiuAPreAnalise(encaminhamento.ConvocacaoId, encaminhamento.BancaId,
                          conclusao.RegistradaPorEmissor, conclusao.RegistradaPorContaId))
            .ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    private IQueryable<AvaliacaoDaConvocacao> DaConvocacao(Guid convocacaoId, IReadOnlyCollection<Guid> bancaIds)
    {
        IQueryable<EncaminhamentoDaConvocacao> encaminhamentos = contexto.EncaminhamentosDaConvocacao
            .Where(encaminhamento => encaminhamento.ConvocacaoId == convocacaoId && bancaIds.Contains(encaminhamento.BancaId));
        return contexto.AvaliacoesDaConvocacao.AsNoTracking()
            .Where(avaliacao => encaminhamentos.Any(encaminhamento => encaminhamento.Id == avaliacao.EncaminhamentoId));
    }

    private static IQueryable<OrigemDosCadastros> OrigensSemRepeticao(IQueryable<EncaminhamentoDaConvocacao> encaminhamentos) =>
        encaminhamentos
            .Select(encaminhamento => new
            {
                encaminhamento.ChamadaId,
                encaminhamento.NumeroDaChamada,
                encaminhamento.VersaoConfiguracaoId,
                encaminhamento.ModalidadeDeOrigemCodigo,
            })
            .Distinct()
            .Select(origem => new OrigemDosCadastros(
                origem.ChamadaId, origem.NumeroDaChamada, origem.VersaoConfiguracaoId, origem.ModalidadeDeOrigemCodigo));

    public async Task<IReadOnlyList<Guid>> ListarVersoesDasChamadasAsync(Guid bancaId, CancellationToken cancellationToken) =>
        await contexto.EncaminhamentosDaConvocacao.Where(encaminhamento => encaminhamento.BancaId == bancaId)
            .Select(encaminhamento => encaminhamento.VersaoConfiguracaoId).Distinct().ToListAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IReadOnlyDictionary<Guid, int>> ContarEmAnaliseAsync(
        IReadOnlyCollection<Guid> designacaoIds, CancellationToken cancellationToken) =>
        await contexto.AvaliacoesDaConvocacao
            .Where(AvaliacaoDaConvocacao.NaSituacao(SituacaoDoCadastroNaBanca.EmAnalise))
            .Where(avaliacao => avaliacao.DesignacaoId != null && designacaoIds.Contains(avaliacao.DesignacaoId.Value))
            .GroupBy(avaliacao => avaliacao.DesignacaoId!.Value)
            .Select(daDesignacao => new { daDesignacao.Key, Quantidade = daDesignacao.Count() })
            .ToDictionaryAsync(daDesignacao => daDesignacao.Key, daDesignacao => daDesignacao.Quantidade, cancellationToken).ConfigureAwait(false);

    private static CondicoesDoFiltro CondicoesDe(FiltroDeCadastros filtro) => CondicoesDoFiltro.De(
        ParteDoFiltro.De(filtro.Situacao), ParteDoFiltro.De(filtro.Modalidade), ParteDoFiltro.De(filtro.ChamadaId),
        ParteDoFiltro.De(filtro.DesignacaoId));

    private IQueryable<AvaliacaoDaConvocacao> Avaliacoes(CadastrosVisiveis visiveis, FiltroDeCadastros filtro)
    {
        IQueryable<EncaminhamentoDaConvocacao> encaminhamentos = Encaminhamentos(visiveis.BancaId, filtro);
        IQueryable<AvaliacaoDaConvocacao> avaliacoes = DosEncaminhamentos(encaminhamentos, filtro.DesignacaoId);
        return (filtro.Situacao, visiveis.VersoesComVotacao.Count) switch
        {
            (null, _) => avaliacoes,
            ({ } situacao, 0) => avaliacoes.Where(AvaliacaoDaConvocacao.NaSituacao(situacao)),
            ({ } situacao, _) => NaSituacao(avaliacoes,
                encaminhamentos.Where(encaminhamento => visiveis.VersoesComVotacao.Contains(encaminhamento.VersaoConfiguracaoId)), situacao),
        };
    }

    private IQueryable<AvaliacaoDaConvocacao> DosEncaminhamentos(IQueryable<EncaminhamentoDaConvocacao> encaminhamentos, Guid? designacaoId)
    {
        IQueryable<AvaliacaoDaConvocacao> avaliacoes = contexto.AvaliacoesDaConvocacao.AsNoTracking()
            .Where(avaliacao => encaminhamentos.Any(encaminhamento => encaminhamento.Id == avaliacao.EncaminhamentoId));
        return designacaoId is { } designacao ? avaliacoes.Where(avaliacao => avaliacao.DesignacaoId == designacao) : avaliacoes;
    }

    // A situação é calculada de um modo no cadastro que uma pessoa assume e de outro no que a banca decide por votação.
    private static IQueryable<AvaliacaoDaConvocacao> NaSituacao(IQueryable<AvaliacaoDaConvocacao> avaliacoes,
        IQueryable<EncaminhamentoDaConvocacao> comVotacao, SituacaoDoCadastroNaBanca situacao)
    {
        IQueryable<AvaliacaoDaConvocacao> individuais = avaliacoes.Where(AvaliacaoDaConvocacao.NaSituacao(situacao));
        IQueryable<AvaliacaoDaConvocacao> votadas = avaliacoes.Where(AvaliacaoDaConvocacao.NaSituacaoDaVotacao(situacao));
        return avaliacoes.Where(avaliacao => comVotacao.Any(encaminhamento => encaminhamento.Id == avaliacao.EncaminhamentoId)
            ? votadas.Any(votada => votada.Id == avaliacao.Id)
            : individuais.Any(individual => individual.Id == avaliacao.Id));
    }

    private IQueryable<AvaliacaoDaConvocacao> ComONumero(IQueryable<AvaliacaoDaConvocacao> avaliacoes, string trechoDoNumero)
    {
        IQueryable<Guid> inscricoes = contexto.Set<InscricaoRecord>()
            .Where(inscricao => inscricao.NumeroInscricao != null && inscricao.NumeroInscricao.Contains(trechoDoNumero))
            .Select(static inscricao => inscricao.Id);
        IQueryable<EncaminhamentoDaConvocacao> encaminhamentos = contexto.EncaminhamentosDaConvocacao
            .Where(encaminhamento => inscricoes.Contains(encaminhamento.InscricaoId));
        return avaliacoes.Where(avaliacao => encaminhamentos.Any(encaminhamento => encaminhamento.Id == avaliacao.EncaminhamentoId));
    }

    private IQueryable<EncaminhamentoDaConvocacao> Encaminhamentos(Guid bancaId, FiltroDeCadastros filtro)
    {
        IQueryable<EncaminhamentoDaConvocacao> daBanca = contexto.EncaminhamentosDaConvocacao.Where(encaminhamento => encaminhamento.BancaId == bancaId);
        if (filtro.Modalidade is { } modalidade)
        {
            daBanca = daBanca.Where(encaminhamento => encaminhamento.ModalidadeDeOrigemCodigo == modalidade);
        }

        return filtro.ChamadaId is { } chamada ? daBanca.Where(encaminhamento => encaminhamento.ChamadaId == chamada) : daBanca;
    }

    private async Task<IReadOnlyList<CadastroRecebido>> ComEncaminhamentoAsync(
        IReadOnlyList<AvaliacaoDaConvocacao> avaliacoes, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. avaliacoes.Select(static avaliacao => avaliacao.EncaminhamentoId)];
        Dictionary<Guid, EncaminhamentoDaConvocacao> porId = await contexto.EncaminhamentosDaConvocacao.AsNoTracking()
            .Where(encaminhamento => ids.Contains(encaminhamento.Id))
            .ToDictionaryAsync(static encaminhamento => encaminhamento.Id, cancellationToken).ConfigureAwait(false);
        return [.. avaliacoes.Select(avaliacao => new CadastroRecebido(avaliacao, porId[avaliacao.EncaminhamentoId]))];
    }
}
