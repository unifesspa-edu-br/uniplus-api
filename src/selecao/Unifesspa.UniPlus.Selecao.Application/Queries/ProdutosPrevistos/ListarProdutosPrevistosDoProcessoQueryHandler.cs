namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.AtosDoProcesso;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lista os itens que a versão vigente do edital declara publicar, e diz de cada um se está aberto ou publicado.
/// </summary>
/// <remarks>
/// As declarações vêm da versão congelada; a situação vem do registro do ato do processo, que
/// reconhece o item pela identidade estável dele, e não pelo <c>Id</c> do produto na versão. A configuração em rascunho não entra: uma
/// retificação em curso só passa a valer quando publicada.
/// </remarks>
public sealed class ListarProdutosPrevistosDoProcessoQueryHandler(
    ConfiguracaoVigenteDoProcesso grafos,
    LeituraDosCiclosDosItens leituraDosCiclos,
    IDocumentoAPublicarRepository documentos,
    ICertameDivulgadoRepository certames,
    ITipoAtoPublicadoReader tiposDeAto,
    RecursoContraOsItensPrevistos recursos,
    LeituraDoInstanteDoComando instantes)
{
    public async Task<Result<ProdutosPrevistosDoProcessoDto>> Handle(
        ListarProdutosPrevistosDoProcessoQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        Result<InstanteDoComando> instante = instantes.Ler();
        if (instante.IsFailure)
        {
            return Result<ProdutosPrevistosDoProcessoDto>.Failure(instante.Error!);
        }

        Result<ConfiguracaoVigente> vigente = await grafos.LerAsync(query.ProcessoSeletivoId, instante.Value.Instante, cancellationToken).ConfigureAwait(false);
        return vigente.IsFailure
            ? Result<ProdutosPrevistosDoProcessoDto>.Failure(vigente.Error!)
            : await ProjetarAsync(query.ProcessoSeletivoId, vigente.Value!, instante.Value.Dia, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ProdutosPrevistosDoProcessoDto>> ProjetarAsync(
        Guid processoId, ConfiguracaoVigente vigente, DateOnly hoje, CancellationToken cancellationToken)
    {
        Result<CiclosDosItensDoEdital> ciclos = await leituraDosCiclos.LerAsync(processoId, vigente.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (ciclos.IsFailure)
        {
            return Result<ProdutosPrevistosDoProcessoDto>.Failure(ciclos.Error!);
        }

        Dictionary<Guid, DocumentoAPublicar> documentosPorId = await LerDocumentosAsync(processoId, vigente.Configuracao, ciclos.Value!.Cadeias, cancellationToken).ConfigureAwait(false);
        IReadOnlySet<string> tipos = await LerTiposVigentesAsync(vigente, hoje, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, AtoDivulgado> divulgados = await LerDivulgadosAsync(processoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, PrazoDeRecurso> prazos = await recursos.PrazosPorAtoAsync(processoId, cancellationToken).ConfigureAwait(false);
        return Result<ProdutosPrevistosDoProcessoDto>.Success(ProjecaoDosProdutosPrevistos.Projetar(new(
            vigente, ciclos.Value!, tipos,
            ato => ProjecaoDosAtosDoProcesso.Projetar(ato, documentosPorId, divulgados),
            prazos, itemId => recursos.AvisoAntesDePublicar(vigente.Configuracao, itemId))));
    }

    private async Task<Dictionary<Guid, AtoDivulgado>> LerDivulgadosAsync(Guid processoId, CancellationToken cancellationToken) =>
        ProjecaoDosAtosDoProcesso.IndexarDivulgados(await certames.ObterParaLeituraAsync(processoId, cancellationToken).ConfigureAwait(false));

    private async Task<IReadOnlySet<string>> LerTiposVigentesAsync(ConfiguracaoVigente vigente, DateOnly hoje, CancellationToken cancellationToken)
    {
        IReadOnlyList<TipoAtoPublicadoView> tipos = await tiposDeAto.ListarVigentesAsync(
            ProjecaoDosProdutosPrevistos.TiposDeAtoDeclarados(vigente.Configuracao),
            hoje, cancellationToken).ConfigureAwait(false);
        return tipos.Select(static t => t.Codigo).ToHashSet(StringComparer.Ordinal);
    }

    private async Task<Dictionary<Guid, DocumentoAPublicar>> LerDocumentosAsync(
        Guid processoId, Domain.ValueObjects.ConfiguracaoPublicada grafo, CadeiasDosProdutosPrevistos cadeias, CancellationToken cancellationToken)
    {
        AtoDoProcesso[] atosDosProdutos = [.. cadeias.AtosDe(ProjecaoDosProdutosPrevistos.ItensDeclarados(grafo))];
        Guid[] ids = [.. atosDosProdutos
            .SelectMany(static a => a.Anexos.Select(static x => x.DocumentoAPublicarId).Append(a.DocumentoPrincipalId)).Distinct()];
        IReadOnlyList<DocumentoAPublicar> encontrados = ids.Length == 0
            ? []
            : await documentos.ListarDoProcessoAsync(processoId, ids, cancellationToken).ConfigureAwait(false);
        return encontrados.ToDictionary(static d => d.Id);
    }
}
