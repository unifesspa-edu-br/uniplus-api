namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A pessoa que atua em uma votação, com os lugares da banca como estão naquele instante.</summary>
/// <param name="Pessoa">Quem vota ou encerra a votação.</param>
/// <param name="Lugares">Os lugares da banca no instante.</param>
/// <param name="Regra">A regra de deliberação que rege a votação.</param>
/// <param name="Instante">O instante do ato.</param>
public sealed record AtuacaoNaVotacao(PessoaDaBanca Pessoa, LugaresDaBanca Lugares, RegraDeDeliberacao Regra, DateTimeOffset Instante)
{
    /// <summary>O lugar da pessoa pela composição da banca, sem considerar os votos já dados.</summary>
    internal LugarDeVoto? Lugar => Lugares.DaPessoa(Pessoa);
}
