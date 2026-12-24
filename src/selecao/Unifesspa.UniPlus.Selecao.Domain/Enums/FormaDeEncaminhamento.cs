namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Como as pessoas de uma análise são distribuídas entre as bancas que a fazem.</summary>
public enum FormaDeEncaminhamento
{
    [CodigoDeContrato("AUTOMATICA", "Automático", Descricao = "O sistema distribui as pessoas entre as bancas.")]
    Automatica = 1,

    [CodigoDeContrato("MANUAL", "Manual", Descricao = "A unidade indica a banca de cada pessoa.")]
    Manual = 2,
}
