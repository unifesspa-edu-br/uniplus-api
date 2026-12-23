namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.PreAnalise;

/// <param name="VersaoDasMarcacoes">A versão do que está salvo e se leu; ausente quando nada foi salvo.</param>
public sealed record ConcluirPreAnaliseRequest(
    [property: ObrigatorioNoContrato, Description("Obrigatório; envie [] quando a banca não tem lista de conferência.")]
    IReadOnlyList<MarcacaoDaConferenciaRequest>? Marcacoes,
    [property: ObrigatorioNoContrato, Description("Obrigatório; todos os pedidos de reenvio, ou [] quando não há. "
        + "Ausente ou nulo é recusado, e o que está só no rascunho não é entregue.")]
    IReadOnlyList<PedidoASalvarRequest>? Pedidos,
    [property: Description("Opcional; ausente ou nulo conclui sem parecer preliminar, mesmo que haja um salvo no rascunho.")]
    ParecerPreliminarRequest? ParecerPreliminar = null,
    string? VersaoDasMarcacoes = null)
{
    // As marcações e os pedidos são dado protegido: a impressão padrão do registro os levaria aos logs.
    public override string ToString() => nameof(ConcluirPreAnaliseRequest);

    // As marcações ausentes seguem vazias e os pedidos ausentes seguem nulos, para que o domínio os recuse junto das demais causas.
    internal ConclusaoInformada ParaConclusao() => new(
        [.. (Marcacoes ?? []).Select(static marcacao => new MarcacaoInformada(marcacao?.Chave, marcacao?.Resposta))],
        Pedidos?.Select(PedidoASalvarRequest.ParaPedido).ToArray(),
        ParecerPreliminar?.ParaParecer());
}
