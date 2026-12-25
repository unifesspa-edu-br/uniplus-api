namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

/// <summary>Os passos do acesso ao Google, pelo nome com que a falha de cada um é registrada.</summary>
internal enum PassoDoAcessoAoGoogle
{
    TrocaDoTokenDoPod,
    AssinaturaPelaContaDeServico,
    TrocaDaAssinaturaPeloTokenDeAcesso,
}
