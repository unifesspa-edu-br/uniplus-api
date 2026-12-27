namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>O motivo cadastrado e os itens descumpridos do parecer de quem foi eliminado em todos os cursos que escolheu.</summary>
public sealed record EliminacaoPorParecer(string Motivo, IReadOnlyList<string> ItensDescumpridos) : ExplicacaoDaEliminacao
{
    /// <summary>Sem o motivo nem os itens, que não podem sair em registro nem em mensagem.</summary>
    public override string ToString() => "Motivo do parecer";
}
