namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum RegraDoMomentoDoRemanejamento
{
    [CodigoDeContrato("REMANEJAMENTO_NA_HORA", "Na hora")]
    NaHora = 1,

    [CodigoDeContrato("REMANEJAMENTO_DEPOIS_DA_SEGUNDA_OPCAO", "Depois da 2ª opção")]
    DepoisDaSegundaOpcao = 2,
}
