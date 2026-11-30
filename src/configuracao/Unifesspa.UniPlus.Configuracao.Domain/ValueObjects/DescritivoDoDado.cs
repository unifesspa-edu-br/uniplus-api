namespace Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Como o dado novo se identifica e se apresenta: o código, o nome, a descrição e o componente de exibição
/// (ADR-0136). Entra no cadastro junto com a <see cref="DefinicaoDoDado"/>, que traz os eixos de valor, o escopo e a
/// proteção de dados.
/// </summary>
/// <param name="Codigo">Código único do dado, em maiúsculas.</param>
/// <param name="Nome">Rótulo legível do dado.</param>
/// <param name="Descricao">O que o dado significa, para quem analisa a inscrição.</param>
/// <param name="ComponenteExibicao">Como a tela exibe o valor quando o modo não se deduz do tipo; ausente quando o dado não declara.</param>
public sealed record DescritivoDoDado(
    string Codigo,
    string Nome,
    string? Descricao,
    CodigoInformado<ComponenteDeExibicao> ComponenteExibicao = default);
