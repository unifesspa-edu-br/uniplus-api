namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Em que ponto está a votação de uma avaliação.</summary>
public enum SituacaoDaVotacao
{
    [CodigoDeContrato("ABERTA", "Aberta", Descricao = "A votação que decide o cadastro ainda não terminou.")]
    Aberta = 1,
    [CodigoDeContrato("AGUARDA_PARECER", "Aguarda parecer", Descricao = "Os votos foram contados e falta registrar o parecer.")]
    AguardaParecer = 2,
    [CodigoDeContrato("CONCLUIDA", "Concluída", Descricao = "O parecer da votação está registrado.")]
    Concluida = 3,
}
