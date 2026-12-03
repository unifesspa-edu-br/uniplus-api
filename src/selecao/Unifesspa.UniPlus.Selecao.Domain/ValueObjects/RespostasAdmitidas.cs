namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que a versão fixada do formulário admite como resposta da inscrição.</summary>
/// <param name="Definicoes">A definição da resposta de cada item, pelo código do dado.</param>
/// <param name="DoNivelSuperior">Os códigos de dado que a inscrição admite como resposta de nível superior, fora de qualquer grupo.</param>
/// <param name="SubitensPorGrupo">Os códigos de dado que cada ocorrência de um grupo repetível admite, pelo código do grupo.</param>
/// <param name="OfertasDeCurso">As ofertas de curso do processo, entre as quais o candidato escolhe.</param>
/// <param name="Termos">Os termos que os formulários da inscrição exigem, pelo formulário e o código do termo, cada um com a versão e o hash em que se aceita.</param>
/// <param name="Formularios">Os formulários produtores das respostas e suas fases.</param>
public sealed record RespostasAdmitidas(
    IReadOnlyDictionary<string, DefinicaoDaResposta> Definicoes,
    IReadOnlySet<string> DoNivelSuperior,
    IReadOnlyDictionary<string, IReadOnlySet<string>> SubitensPorGrupo,
    IReadOnlySet<Guid> OfertasDeCurso,
    IReadOnlyDictionary<TermoNoFormulario, TermoAdmitido> Termos,
    FormulariosDasRespostas Formularios)
{
    public string? NomeCivilDoLogin { get; init; }
    public string? NomeSocialDoLogin { get; init; }
    public OpcoesDeCursoDoProcesso OpcoesDeCurso { get; init; } = new(1, false);
}
