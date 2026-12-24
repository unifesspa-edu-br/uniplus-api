namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Como os votos de uma votação encerrada chegaram ao resultado.</summary>
public enum FormaDoResultado
{
    [CodigoDeContrato("UNANIMIDADE", "Unanimidade", Descricao = "Todos os votos foram no mesmo sentido.")]
    Unanimidade = 1,
    [CodigoDeContrato("MAIORIA", "Maioria", Descricao = "O sentido vencedor teve a maioria que o edital exige.")]
    Maioria = 2,
    [CodigoDeContrato("VOTO_DE_DESEMPATE", "Voto de desempate", Descricao = "Sem a maioria exigida, decidiu o voto da presidência.")]
    VotoDeDesempate = 3,
    [CodigoDeContrato("REGRA_SEM_UNANIMIDADE", "Regra do edital sem unanimidade",
        Descricao = "Os votos se dividiram, e valeu o resultado que o edital declara para quando não há unanimidade.")]
    RegraSemUnanimidade = 4,
}
