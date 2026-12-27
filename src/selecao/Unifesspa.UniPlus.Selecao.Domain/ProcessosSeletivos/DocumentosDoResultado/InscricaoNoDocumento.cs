namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>O que o documento precisa de uma inscrição e o cálculo não guarda.</summary>
/// <param name="NomeDeExibicao">O nome social, quando preferido, ou o nome civil; pode faltar quando o nome não é publicado.</param>
/// <param name="Motivo">O motivo do parecer válido; só para quem foi eliminado em todos os cursos que escolheu.</param>
public sealed record InscricaoNoDocumento(Guid InscricaoId, string NumeroInscricao, string? NomeDeExibicao, EliminacaoPorParecer? Motivo)
{
    /// <summary>Só a identidade da inscrição: o número, o nome e o motivo não podem sair em registro nem em mensagem.</summary>
    public override string ToString() => $"Inscrição {InscricaoId}";
}
