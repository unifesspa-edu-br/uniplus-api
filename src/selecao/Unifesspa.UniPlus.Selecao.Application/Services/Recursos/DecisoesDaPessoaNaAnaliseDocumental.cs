namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Regras.Enums;

/// <summary>A participação na decisão da análise documental.</summary>
public sealed class DecisoesDaPessoaNaAnaliseDocumental(LeituraDaPessoaNasBancas leitura) : DecisoesDaPessoaNasBancas(leitura)
{
    public override TipoMotivoDeDecisao TipoDeDecisao => TipoMotivoDeDecisao.AnaliseDocumental;
}
