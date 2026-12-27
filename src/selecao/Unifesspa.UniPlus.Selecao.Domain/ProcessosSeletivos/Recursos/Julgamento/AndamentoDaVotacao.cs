namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

/// <summary>Quantos votos a votação de uma proposta pede e já tem, sem dizer de quem são nem o sentido deles.</summary>
/// <param name="VotosNecessarios">O quórum da regra que rege o julgamento.</param>
/// <param name="VotosRegistrados">Quantos votos contam.</param>
/// <param name="EncerraSozinha">Se o voto de todos os titulares encerra a votação.</param>
/// <param name="Encerrada">A votação encerrada; nula enquanto ela está aberta.</param>
public sealed record AndamentoDaVotacao(int VotosNecessarios, int VotosRegistrados, bool EncerraSozinha, VotacaoDoJulgamento? Encerrada)
{
    /// <summary>Quantos votos faltam para o quórum; zero quando ele já foi atingido.</summary>
    public int Faltam => VotosDaVotacao.Faltam(VotosNecessarios, VotosRegistrados);
}
