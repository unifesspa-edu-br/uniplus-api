namespace Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>O que um voto aceito acrescenta à avaliação.</summary>
/// <param name="Registros">Os registros a gravar, na ordem; o do voto é o último.</param>
/// <param name="Encerrada">A votação que este voto encerrou; nula quando ela continua aberta.</param>
public sealed record VotoRegistrado(IReadOnlyList<VotoDaAvaliacao> Registros, VotacaoDaAvaliacao? Encerrada)
{
    public VotoDaAvaliacao Voto => Registros[^1];

    public override string ToString() => nameof(VotoRegistrado);
}
