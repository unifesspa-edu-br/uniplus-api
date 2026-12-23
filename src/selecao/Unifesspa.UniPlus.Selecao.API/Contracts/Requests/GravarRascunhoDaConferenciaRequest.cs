namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

/// <param name="Marcacoes">Só os itens alterados; o item omitido fica como está.</param>
/// <param name="VersaoDasMarcacoes">A versão das marcações salvas que se leu; ausente quando não havia.</param>
public sealed record GravarRascunhoDaConferenciaRequest(
    IReadOnlyList<MarcacaoASalvarRequest>? Marcacoes = null,
    string? VersaoDasMarcacoes = null)
{
    private ParecerPreliminarRequest? _parecerPreliminar;

    [Description("Só na pré-análise. Cada um substitui o pedido inteiro do item.")]
    public IReadOnlyList<PedidoASalvarRequest>? Pedidos { get; init; }

    [Description("Só na pré-análise. Os itens cujo pedido se retira.")]
    public IReadOnlyList<ItemDoPedidoRequest>? PedidosRetirados { get; init; }

    [Description("Só na pré-análise. Ausente mantém o salvo; nulo o retira.")]
    public ParecerPreliminarRequest? ParecerPreliminar
    {
        get => _parecerPreliminar;
        set => (_parecerPreliminar, TrocaOParecerPreliminar) = (value, true);
    }

    // O leitor do corpo só chama o acesso de escrita quando o campo vem, mesmo nulo.
    internal bool TrocaOParecerPreliminar { get; private set; }

    // As marcações e os pedidos são dado protegido: a impressão padrão do registro as levaria aos logs.
    public override string ToString() => nameof(GravarRascunhoDaConferenciaRequest);

    internal AlteracoesDaPreAnalise ParaAPreAnalise() => new(
        [.. (Pedidos ?? []).Select(PedidoASalvarRequest.ParaPedido)],
        [.. (PedidosRetirados ?? []).Select(ItemDoPedidoRequest.ParaItem)],
        TrocaOParecerPreliminar,
        ParecerPreliminar?.ParaParecer())
    {
        ListasInformadas = Pedidos is not null || PedidosRetirados is not null,
    };

    // A lista ausente e o elemento nulo seguem vazios, para que o domínio os recuse.
    internal IReadOnlyList<MarcacaoInformada> ParaMarcacoes() =>
        [.. (Marcacoes ?? []).Select(static marcacao => new MarcacaoInformada(marcacao?.Chave, marcacao?.Resposta))];
}

/// <summary>Um item alterado. A resposta nula desmarca, e por isso o campo tem de vir sempre.</summary>
public sealed record MarcacaoASalvarRequest(
    [property: ObrigatorioNoContrato] string? Chave,
    [property: JsonRequired, AceitaCodigosDe<RespostaDaConferencia>] string? Resposta)
{
    public override string ToString() => nameof(MarcacaoASalvarRequest);
}

/// <summary>O pedido de reenvio de um documento (pela exigência) ou de um dado declarado (pelo código).</summary>
public sealed record PedidoASalvarRequest(
    Guid? ExigenciaId = null, string? DadoCodigo = null, string? OcorrenciaId = null, Guid? MotivoId = null, string? Explicacao = null)
{
    public override string ToString() => nameof(PedidoASalvarRequest);

    // O elemento nulo segue vazio, para que o domínio o recuse.
    internal static PedidoInformado ParaPedido(PedidoASalvarRequest? pedido)
    {
        PedidoASalvarRequest informado = pedido ?? new();
        return new(new(informado.ExigenciaId, informado.DadoCodigo, informado.OcorrenciaId), informado.MotivoId, informado.Explicacao);
    }
}

public sealed record ItemDoPedidoRequest(Guid? ExigenciaId = null, string? DadoCodigo = null, string? OcorrenciaId = null)
{
    public override string ToString() => nameof(ItemDoPedidoRequest);

    internal static ItemDoPedido ParaItem(ItemDoPedidoRequest? item)
    {
        ItemDoPedidoRequest informado = item ?? new();
        return new(informado.ExigenciaId, informado.DadoCodigo, informado.OcorrenciaId);
    }
}

public sealed record ParecerPreliminarRequest(Guid? MotivoId = null, string? Texto = null)
{
    public override string ToString() => nameof(ParecerPreliminarRequest);

    internal ParecerPreliminarInformado ParaParecer() => new(MotivoId, Texto);
}
