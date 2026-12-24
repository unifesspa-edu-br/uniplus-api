namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Subclassificações que um motivo da análise documental pode declarar.</summary>
public enum SubclassificacaoDaAnaliseDocumental
{
    [CodigoDeContrato("SEM_ENVIO", "Falta de envio dos documentos", Descricao = "Motivo de quem não envia os documentos no prazo.")]
    SemEnvio = 1,
}
