namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>A decisão de quem avalia sobre um documento do cadastro.</summary>
public enum ResultadoDoItemDoParecer
{
    [CodigoDeContrato("ACEITO", "Aceito", Descricao = "O documento atende à exigência.")]
    Aceito = 1,
    [CodigoDeContrato("NAO_ACEITO", "Não aceito", Descricao = "O documento não atende à exigência ou não foi apresentado.")]
    NaoAceito = 2,
}
