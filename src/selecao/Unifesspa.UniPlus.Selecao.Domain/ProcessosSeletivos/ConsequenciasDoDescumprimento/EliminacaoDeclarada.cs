namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConsequenciasDoDescumprimento;

/// <summary>Uma parte do processo que declara a eliminação, com o que o aviso precisa saber dela.</summary>
/// <param name="Declaracao">A oração que identifica a parte e diz que ela elimina do processo.</param>
/// <param name="Pedido">A oração que diz o que só é pedido a parte dos candidatos, completada pelo aviso.</param>
/// <param name="Alcanca">Se o que a parte pede pode ser pedido a quem concorre na modalidade.</param>
internal sealed record EliminacaoDeclarada(string Declaracao, string Pedido, Func<string, bool> Alcanca)
{
    /// <summary>Só a exigência e o grupo têm condição sobre o dado que decide quem recebe o acréscimo.</summary>
    internal Func<string, bool>? SoSeAplicaComDadoVerdadeiro { get; init; }
}
