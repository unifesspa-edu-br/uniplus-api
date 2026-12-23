namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>O documento ou o dado de um cadastro a que um pedido de reenvio se refere.</summary>
/// <param name="ExigenciaId">A exigência documental; nula quando o pedido é de um dado declarado.</param>
/// <param name="DadoCodigo">O dado declarado; nulo quando o pedido é de um documento.</param>
/// <param name="OcorrenciaId">A pessoa do grupo, quando o documento ou o dado se repete por pessoa.</param>
public sealed record ItemDoPedido(Guid? ExigenciaId, string? DadoCodigo, string? OcorrenciaId)
{
    public override string ToString() => nameof(ItemDoPedido);
}

/// <summary>O pedido de reenvio como veio de quem avalia.</summary>
public sealed record PedidoInformado(ItemDoPedido Item, Guid? MotivoId, string? Explicacao)
{
    internal string? ExplicacaoGuardada =>
        TextoDoParecer.DaExplicacaoDoPedido(Explicacao) is { Informado: true } texto ? texto.Valor : null;

    /// <summary>O pedido como é guardado. Só vale para o pedido já conferido, que tem motivo.</summary>
    internal PedidoDoRascunho Guardado(string formularioCodigo) => new(Item, formularioCodigo, MotivoId!.Value, ExplicacaoGuardada);

    public override string ToString() => nameof(PedidoInformado);
}

/// <summary>O parecer preliminar como veio de quem avalia: uma orientação que não decide.</summary>
public sealed record ParecerPreliminarInformado(Guid? MotivoId, string? Texto)
{
    internal ParecerPreliminarDoRascunho Guardado() => new(MotivoId!.Value,
        TextoDoParecer.DaExplicacao(Texto) is { Informado: true } texto ? texto.Valor : null);

    public override string ToString() => nameof(ParecerPreliminarInformado);
}

/// <summary>Um documento ou dado do cadastro, com o que decide se ele aceita pedido de reenvio.</summary>
/// <param name="AguardandoCorrecao">Já foi pedido numa conclusão anterior e a pessoa ainda não o corrigiu.</param>
public sealed record ItemQueAceitaPedido(
    ItemDoPedido Item, string FormularioCodigo, bool PrazoEncerrado, bool AguardandoCorrecao);
