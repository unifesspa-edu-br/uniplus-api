namespace Unifesspa.UniPlus.Configuracao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>
/// Um dado do catálogo como a consulta pública o devolve: o dado e os operadores que uma condição de regra
/// pode usar sobre ele.
/// </summary>
/// <param name="Dado">O dado, com a mesma forma que a Seleção lê pelo leitor do catálogo.</param>
/// <param name="OperadoresAdmitidos">
/// Os operadores que uma condição pode usar sobre o dado, na ordem em que a tela os oferece; o primeiro é o
/// padrão da condição nova. Cada rótulo está no sentido da cardinalidade do dado. Vazia quando o dado não é
/// citável em regra (texto, data, endereço) ou quando não é categórico e tem mais de um valor.
/// </param>
public sealed record DadoDoCatalogoDto(
    DadoCandidatoView Dado,
    IReadOnlyList<CodigoComRotulo<Operador>> OperadoresAdmitidos);
