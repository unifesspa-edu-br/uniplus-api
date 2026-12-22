namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;

using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O que a ordem de uma oferta lê de cada pessoa candidata: a nota final já na precisão do edital e os dados que os critérios de
/// desempate comparam. O dado ausente é a falta da chave ou o valor nulo.
/// </summary>
/// <param name="NumeroInscricao">Só mantém a ordem sempre igual entre pessoas que nenhum critério separa; não é critério de desempate.</param>
/// <param name="NotaPorArea">As notas por área da edição do ENEM usada nesta oferta.</param>
/// <param name="NotaPorEtapa">As notas pela identidade da etapa.</param>
/// <param name="Dados">Os dados da inscrição citados pelos critérios, pelo código.</param>
public sealed record CandidatoNaOferta(
    Guid InscricaoId,
    string NumeroInscricao,
    decimal NotaFinal,
    IReadOnlyDictionary<string, decimal> NotaPorArea,
    IReadOnlyDictionary<Guid, decimal> NotaPorEtapa,
    DateOnly? DataDeNascimento,
    IReadOnlyDictionary<string, DadoResolvido> Dados)
{
    /// <summary>Só a identidade da inscrição: a data de nascimento e os demais dados não podem sair em registro nem em mensagem.</summary>
    public override string ToString() => $"Inscrição {InscricaoId}";
}
