namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Regras.Enums;

/// <summary>A participação na decisão da banca de heteroidentificação.</summary>
public sealed class DecisoesDaPessoaNaHeteroidentificacao(LeituraDaPessoaNasBancas leitura) : DecisoesDaPessoaNasBancas(leitura)
{
    public override TipoMotivoDeDecisao TipoDeDecisao => TipoMotivoDeDecisao.Heteroidentificacao;
}
