namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As bancas que avaliam um tipo de decisão (<see cref="TipoDeBancaCopiado.AvaliaODecisao"/>).</summary>
public static class BancasQueAvaliamADecisao
{
    /// <summary>As bancas da fase e de suas etapas que avaliam o tipo de decisão.</summary>
    public static IEnumerable<BancaDeclarada> Da(FaseDeclarada fase, EtapasDoProcesso etapas, TipoMotivoDeDecisao tipo)
    {
        ArgumentNullException.ThrowIfNull(fase);
        ArgumentNullException.ThrowIfNull(etapas);
        return fase.Bancas.Declaradas.Concat(etapas.DaFase(fase).SelectMany(static etapa => etapa.Bancas.Declaradas))
            .Where(banca => banca.Tipo.AvaliaODecisao(tipo));
    }
}
