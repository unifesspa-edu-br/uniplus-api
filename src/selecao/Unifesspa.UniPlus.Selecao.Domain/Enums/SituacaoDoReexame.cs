namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Em que pé está o reexame que uma banca faz num recurso.</summary>
public enum SituacaoDoReexame
{
    [CodigoDeContrato("PENDENTE", "Pendente", Descricao = "Há documento à espera da conclusão da banca.")]
    Pendente = 1,

    [CodigoDeContrato("AGUARDANDO_VERIFICACAO", "Aguardando verificação", Descricao = "O que falta concluir ainda passa pela verificação de segurança.")]
    AguardandoVerificacao = 2,

    [CodigoDeContrato("CONCLUIDO", "Concluído", Descricao = "Não há documento por concluir.")]
    Concluido = 3,
}
