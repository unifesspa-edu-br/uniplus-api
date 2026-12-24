namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um registro que a votação manda acrescentar.</summary>
/// <param name="Lugar">O lugar do registro.</param>
/// <param name="NumeroNoLugar">A posição dele entre os do mesmo lugar, a partir de 1.</param>
/// <param name="Sentido">O sentido do voto; nulo quando a pessoa deixa o lugar.</param>
/// <param name="Pessoa">Quem registra.</param>
/// <param name="Instante">O instante do ato.</param>
public sealed record RegistroDeVotoNovo(
    LugarDeVoto Lugar, int NumeroNoLugar, SentidoDoMotivo? Sentido, PessoaDaBanca Pessoa, DateTimeOffset Instante)
{
    public override string ToString() => nameof(RegistroDeVotoNovo);
}
