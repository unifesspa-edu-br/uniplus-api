namespace Unifesspa.UniPlus.Selecao.Application.Services.ConvocadosDaBiopsicossocial;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.ConvocadosDaBiopsicossocial;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Relaciona, por página, os convocados de uma chamada para a avaliação biopsicossocial, com os tipos de deficiência informados. O filtro
/// de deficiência e a busca por nome leem o dado de quem a página não mostra, e por isso o pedido é registrado antes; o acesso a cada
/// inscrição mostrada é registrado antes de ler quem é a pessoa. Nunca lê CID, laudo nem o que foi enviado.
/// </summary>
public sealed class ConsultaDosConvocadosDaBiopsicossocial(AcessoAosConvocadosDaBiopsicossocial acesso,
    ApuracaoDosConvocadosDaBiopsicossocial apuracao, DadosDasPessoasNaAnalise dados, AcessoAsInscricoesExibidas exibidas,
    IPaginadorEmMemoria paginador)
{
    internal async Task<Result<PaginaDeConvocadosDaBiopsicossocial>> ListarAsync(
        ListarConvocadosDaBiopsicossocialQuery query, CancellationToken cancellationToken)
    {
        PedidoDosConvocadosDaBiopsicossocial pedido = PedidoDosConvocadosDaBiopsicossocial.De(query.Filtros);
        if (pedido.Recusas.Count > 0) return Result<PaginaDeConvocadosDaBiopsicossocial>.ValidationFailure(pedido.Recusas);
        Guid processoId = query.Chamada.ProcessoSeletivoId;
        Result<DecisaoPermitida> decisao = pedido.LeDadoDeTodos
            ? await acesso.DecidirERegistrarAsync(processoId, cancellationToken).ConfigureAwait(false)
            : await acesso.DecidirAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (decisao.IsFailure) return Result<PaginaDeConvocadosDaBiopsicossocial>.Failure(decisao.Error!);
        IReadOnlyList<ConvocacaoNaAnalise> linhas = await ProcurarAsync(query.Chamada, pedido, cancellationToken).ConfigureAwait(false);
        PaginaEmMemoria<ConvocacaoNaAnalise> pagina = paginador.Paginar(linhas, query.Pagina, Forma(query.Chamada, pedido));
        IReadOnlyList<ConvocadoDaBiopsicossocialDto> itens = await EntregarAsync(
            decisao.Value!, processoId, pagina.Itens, cancellationToken).ConfigureAwait(false);
        return Result<PaginaDeConvocadosDaBiopsicossocial>.Success(
            new(itens, pagina.Anterior, pagina.Proximo, query.IncluirTotal ? pagina.Total : null));
    }

    private async Task<IReadOnlyList<ConvocacaoNaAnalise>> ProcurarAsync(
        ChamadaDaBiopsicossocial chamada, PedidoDosConvocadosDaBiopsicossocial pedido, CancellationToken cancellationToken) =>
        await ProcuraNasConvocacoes.ProcurarAsync(dados,
            await apuracao.ApurarAsync(chamada, pedido.Modalidade, cancellationToken).ConfigureAwait(false),
            pedido.TipoDeDeficiencia, pedido.Busca, cancellationToken).ConfigureAwait(false);

    // A continuação de uma página só vale para a mesma chamada e os mesmos filtros.
    private static string?[] Forma(ChamadaDaBiopsicossocial chamada, PedidoDosConvocadosDaBiopsicossocial pedido) =>
    [
        chamada.ProcessoSeletivoId.ToString("D"), chamada.Id.ToString("D"), pedido.TipoDeDeficiencia, pedido.Modalidade, pedido.TextoProcurado,
    ];

    private async Task<IReadOnlyList<ConvocadoDaBiopsicossocialDto>> EntregarAsync(DecisaoPermitida decisao, Guid processoId,
        IReadOnlyList<ConvocacaoNaAnalise> daPagina, CancellationToken cancellationToken)
    {
        if (daPagina.Count == 0) return [];
        Guid[] inscricoes = ProcuraNasConvocacoes.Inscricoes(daPagina);
        await exibidas.RegistrarAsync(decisao, inscricoes, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string> numeros = await dados.NumerosAsync(processoId, inscricoes, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string> nomes = await dados.NomesAsync(processoId, inscricoes, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>> deficiencias = await dados
            .DeficienciasAsync([.. daPagina.Select(static linha => linha.NaVersao)], cancellationToken).ConfigureAwait(false);
        return [.. daPagina.Select(linha => Linha(linha, numeros[linha.Convocado.Convocacao.InscricaoId],
            nomes.GetValueOrDefault(linha.Convocado.Convocacao.InscricaoId), deficiencias[linha.IdDaLinha]))];
    }

    private static ConvocadoDaBiopsicossocialDto Linha(ConvocacaoNaAnalise linha, string numeroDaInscricao, string? nome,
        IReadOnlyList<TipoDeDeficienciaNaAnaliseDto> deficiencias) => new()
        {
            ConvocacaoId = linha.IdDaLinha,
            NumeroInscricao = numeroDaInscricao,
            Nome = nome,
            Modalidade = new(linha.Convocado.Modalidade, linha.Convocado.Convocacao.GrupoDeVagasDeOrigem.ModalidadeNome),
            Deficiencias = deficiencias,
        };
}
