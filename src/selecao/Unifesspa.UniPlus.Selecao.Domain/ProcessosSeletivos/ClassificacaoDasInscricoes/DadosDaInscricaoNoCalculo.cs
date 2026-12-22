namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Tudo o que a classificação lê de uma inscrição, fora as notas do ENEM.</summary>
/// <param name="ModalidadesPorOferta">As modalidades em que a pessoa concorre, em cada oferta de curso que escolheu.</param>
/// <param name="Edicoes">As edições do ENEM que a pessoa indicou.</param>
/// <param name="Dados">
/// Pelo código, o dado que decide o direito ao Fator de Atenuação das Desigualdades de Acesso e os dados citados pelos critérios de desempate.
/// O primeiro vem sempre, mesmo sem resposta, quando o processo aplica o Fator.
/// </param>
public sealed record DadosDaInscricaoNoCalculo(
    Guid InscricaoId,
    string NumeroInscricao,
    OpcoesDeCursoDaInscricao Opcoes,
    IReadOnlyDictionary<Guid, IReadOnlySet<string>> ModalidadesPorOferta,
    IReadOnlyList<EdicaoDoEnemDaNota> Edicoes,
    DateOnly? DataDeNascimento,
    IReadOnlyDictionary<string, DadoResolvido> Dados)
{
    /// <summary>A 1ª opção e, se houver, a 2ª, nesta ordem.</summary>
    internal IEnumerable<Guid> OfertasEscolhidas() => new[] { Opcoes.Primeira, Opcoes.Segunda }.OfType<Guid>();

    /// <summary>Só a identidade da inscrição: a data de nascimento, as modalidades e os demais dados não podem sair em registro nem em mensagem.</summary>
    public override string ToString() => $"Inscrição {InscricaoId}";
}
