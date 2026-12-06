namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Ciclo de vida do documento a publicar e do modelo de documento de uma exigência.
/// O documento pode passar pela verificação antes da confirmação; o modelo mantém a confirmação atual.
/// </summary>
public enum StatusArquivoEnviado
{
    [CodigoDeContrato("PENDENTE", "Pendente", Descricao = "O envio ainda não foi confirmado.")]
    Pendente = 0,
    [CodigoDeContrato("CONFIRMADO", "Confirmado", Descricao = "O conteúdo do envio foi confirmado.")]
    Confirmado = 1,
    [CodigoDeContrato("EM_VERIFICACAO", "Em verificação", Descricao = "O arquivo está em verificação.")]
    EmVerificacao = 2,
    [CodigoDeContrato("RECUSADO", "Recusado", Descricao = "O arquivo foi recusado.")]
    Recusado = 3,
    [CodigoDeContrato("REENVIO_NECESSARIO", "Reenvio necessário", Descricao = "É necessário enviar outro arquivo.")]
    ReenvioNecessario = 4,
}
