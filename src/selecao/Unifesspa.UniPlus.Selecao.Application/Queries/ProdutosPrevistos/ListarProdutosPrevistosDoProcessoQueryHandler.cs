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
/// retificação em curso só passa a valer quando publicada. O acesso se decide antes de qualquer leitura da configuração, dos
/// atos e dos documentos.
/// </remarks>
public sealed class ListarProdutosPrevistosDoProcessoQueryHandler(
    ConfiguracaoVigenteDoProcesso configuracoes,
    LeituraDosCiclosDosItens leituraDosCiclos,
    IDocumentoAPublicarRepository documentos,
    ICertameDivulgadoRepository certames,
    ITipoAtoPublicadoReader tiposDeAto,
    RecursoContraOsItensPrevistos recursos,
    LeituraDoInstanteDoComando instantes)
{
    public async Task<Result<ProdutosPrevistosDoProcessoDto>> Handle(
        ListarProdutosPrevistosDoProcessoQuery query, AcessoALeituraDasPublicacoes acesso, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(acesso);

        Result<AlcanceDasPublicacoes> alcance = await acesso.DoProcessoAsync(query.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);

        return alcance.IsFailure
            ? Result<ProdutosPrevistosDoProcessoDto>.Failure(alcance.Error!)
            : await ListarAsync(query.ProcessoSeletivoId, alcance.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ProdutosPrevistosDoProcessoDto>> ListarAsync(
        Guid processoId, AlcanceDasPublicacoes alcance, CancellationToken cancellationToken)
    {
        Result<InstanteDoComando> instante = instantes.Ler();
        if (instante.IsFailure)
        {
            return Result<ProdutosPrevistosDoProcessoDto>.Failure(instante.Error!);
        }

        Result<ConfiguracaoVigente> vigente = await configuracoes.LerAsync(processoId, instante.Value.Instante, cancellationToken).ConfigureAwait(false);
        return vigente.IsFailure
            ? Result<ProdutosPrevistosDoProcessoDto>.Failure(vigente.Error!)
            : await ProjetarAsync(processoId, vigente.Value!, instante.Value, alcance, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ProdutosPrevistosDoProcessoDto>> ProjetarAsync(
        Guid processoId, ConfiguracaoVigente vigente, InstanteDoComando instante, AlcanceDasPublicacoes alcance, CancellationToken cancellationToken)
    {
        Result<CiclosDosItensDoEdital> ciclos = await leituraDosCiclos.LerAsync(processoId, vigente.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (ciclos.IsFailure)
        {
            return Result<ProdutosPrevistosDoProcessoDto>.Failure(ciclos.Error!);
        }

        Result<RecursosContraOsPreliminares> doRecurso = await recursos
            .LerAsync(processoId, instante.Instante, vigente.Configuracao, ciclos.Value!, cancellationToken).ConfigureAwait(false);
        return doRecurso.IsFailure
            ? Result<ProdutosPrevistosDoProcessoDto>.Failure(doRecurso.Error!)
            : Result<ProdutosPrevistosDoProcessoDto>.Success(ProjecaoDosProdutosPrevistos.Projetar(
                await LerOQueSeProjetaAsync(processoId, vigente, ciclos.Value!, doRecurso.Value!, instante.Dia, alcance, cancellationToken).ConfigureAwait(false),
                alcance));
    }

    private async Task<LeituraDosProdutosPrevistos> LerOQueSeProjetaAsync(
        Guid processoId, ConfiguracaoVigente vigente, CiclosDosItensDoEdital ciclos,
        RecursosContraOsPreliminares doRecurso, DateOnly hoje, AlcanceDasPublicacoes alcance, CancellationToken cancellationToken)
    {
        Dictionary<Guid, DocumentoAPublicar> documentosPorId = await LerDocumentosAsync(processoId, vigente.Configuracao, ciclos.Cadeias, alcance, cancellationToken).ConfigureAwait(false);
        IReadOnlySet<string> tipos = await LerTiposVigentesAsync(vigente, hoje, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, AtoDivulgado> divulgados = await LerDivulgadosAsync(processoId, cancellationToken).ConfigureAwait(false);
        return new(vigente, ciclos, tipos, ato => ProjecaoDosAtosDoProcesso.Projetar(ato, documentosPorId, divulgados), doRecurso);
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
        Guid processoId, ConfiguracaoPublicada configuracao, CadeiasDosProdutosPrevistos cadeias, AlcanceDasPublicacoes alcance,
        CancellationToken cancellationToken)
    {
        AtoDoProcesso[] atosDosProdutos = [.. cadeias.AtosDe(ProjecaoDosProdutosPrevistos.ItensDeclarados(configuracao).Where(item => alcance.AlcancaOItem(item.Chave)))];
        Guid[] ids = [.. atosDosProdutos
            .SelectMany(static a => a.Anexos.Select(static x => x.DocumentoAPublicarId).Append(a.DocumentoPrincipalId)).Distinct()];
        IReadOnlyList<DocumentoAPublicar> encontrados = ids.Length == 0
            ? []
            : await documentos.ListarDoProcessoAsync(processoId, ids, cancellationToken).ConfigureAwait(false);
        return encontrados.ToDictionary(static d => d.Id);
    }
}
