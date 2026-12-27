namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Regras.Enums;

/// <summary>A participação na decisão da avaliação biopsicossocial.</summary>
public sealed class DecisoesDaPessoaNaAvaliacaoBiopsicossocial(LeituraDaPessoaNasBancas leitura) : DecisoesDaPessoaNasBancas(leitura)
{
    public override TipoMotivoDeDecisao TipoDeDecisao => TipoMotivoDeDecisao.AvaliacaoBiopsicossocial;
}
