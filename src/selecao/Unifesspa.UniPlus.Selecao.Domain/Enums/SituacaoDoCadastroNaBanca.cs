namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Em que ponto está o cadastro que a banca recebeu para avaliar.</summary>
public enum SituacaoDoCadastroNaBanca
{
    [CodigoDeContrato("DISPONIVEL", "Disponível", Descricao = "Nenhuma pessoa avaliadora está com o cadastro.")]
    Disponivel = 1,

    [CodigoDeContrato("EM_ANALISE", "Em análise", Descricao = "Uma pessoa avaliadora está com o cadastro.")]
    EmAnalise = 2,

    [CodigoDeContrato("CONCLUIDA", "Concluída", Descricao = "A pessoa avaliadora registrou o parecer sobre o cadastro.")]
    Concluida = 3,
}
