namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>O que a consulta dos itens previstos leu do processo, antes de montar a resposta.</summary>
/// <param name="NomeDoProcesso">O nome atual do processo.</param>
/// <param name="Vigente">A versão vigente, que declara os itens.</param>
/// <param name="Ciclos">Em que ciclo cada item está.</param>
/// <param name="TiposVigentes">Os códigos dos tipos de ato que o catálogo tem vigentes hoje.</param>
/// <param name="ProjetarAto">Como mostrar um ato, com os documentos e a divulgação dele.</param>
/// <param name="Recursos">Os prazos de recurso gravados e o que os recursos contra os preliminares impedem.</param>
/// <param name="AtosComCalculo">Entre os atos vigentes dos itens alcançados que decidem a classificação, os que publicaram cálculo.</param>
/// <param name="AvisoAntesDePublicar">O aviso a quem vai publicar o item dado; nulo quando não há o que avisar.</param>
internal sealed record LeituraDosProdutosPrevistos(
    string NomeDoProcesso,
    ConfiguracaoVigente Vigente,
    CiclosDosItensDoEdital Ciclos,
    IReadOnlySet<string> TiposVigentes,
    Func<AtoDoProcesso, AtoDoProcessoDto> ProjetarAto,
    RecursosContraOsPreliminares Recursos,
    IReadOnlySet<Guid> AtosComCalculo,
    Func<Guid, string?> AvisoAntesDePublicar)
{
    public IReadOnlyDictionary<Guid, PrazoPrevistoDoRecursoDto> PrazosPrevistos { get; init; } = new Dictionary<Guid, PrazoPrevistoDoRecursoDto>();
}
