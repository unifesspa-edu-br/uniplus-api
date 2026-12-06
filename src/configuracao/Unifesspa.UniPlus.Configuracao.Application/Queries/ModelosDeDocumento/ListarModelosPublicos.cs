namespace Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Extensions;

public sealed record ListarModelosPublicos : IQuery<IReadOnlyList<ModeloPublicoDto>>;
public sealed record ModeloPublicoDto(string Nome, string? Descricao, string TipoDeDocumento, string CodigoDoTipoDeDocumento, IReadOnlyList<ArquivoPublicoDto> Arquivos);
public sealed record ArquivoPublicoDto(string Formato, long TamanhoEmBytes, Uri Endereco);

public static class ListarModelosPublicosHandler
{
    public static async Task<IReadOnlyList<ModeloPublicoDto>> Handle(ListarModelosPublicos query,
        IModeloDeDocumentoRepository modelos, IAcervoDosModelos acervo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(modelos);
        ArgumentNullException.ThrowIfNull(acervo);
        IReadOnlyList<ModeloDeDocumento> ativos = await modelos.ListarAtivosComArquivoCopiadoAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, TipoDocumento> tipos = await modelos.ObterTiposAsync([.. ativos.Select(m => m.TipoDeDocumentoId).Distinct()], cancellationToken).ConfigureAwait(false);
        return [.. ativos.Select(m => Montar(m, tipos[m.TipoDeDocumentoId], acervo))
            .OrderBy(m => OrdemAlfabetica.Chave(m.TipoDeDocumento), StringComparer.Ordinal)
            .ThenBy(m => OrdemAlfabetica.Chave(m.Nome), StringComparer.Ordinal)
            .ThenBy(m => m.TipoDeDocumento, StringComparer.Ordinal)
            .ThenBy(m => m.Nome, StringComparer.Ordinal)
            .ThenBy(m => m.CodigoDoTipoDeDocumento, StringComparer.Ordinal)];
    }

    private static ModeloPublicoDto Montar(ModeloDeDocumento modelo, TipoDocumento tipo, IAcervoDosModelos acervo) =>
        new(modelo.Nome, modelo.Descricao, tipo.Nome, tipo.Codigo.Valor, [.. modelo.Arquivos.OrderBy(a => a.Formato)
            .Select(a => new ArquivoPublicoDto(a.Formato.Codigo(), a.TamanhoBytes!.Value, acervo.EnderecoDe(a.ChaveNoAcervoPublico)))]);
}
