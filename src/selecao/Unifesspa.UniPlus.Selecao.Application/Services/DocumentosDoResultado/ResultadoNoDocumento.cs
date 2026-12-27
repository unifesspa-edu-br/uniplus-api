namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>De que processo e de que resultado é o documento, conforme a versão publicada que o cálculo usou.</summary>
/// <param name="NomeDoItem">O nome do item do edital, que pode ser o mesmo no resultado preliminar e no definitivo.</param>
/// <param name="Municipio">O município do processo, que aparece junto da data do documento.</param>
public sealed record ResultadoNoDocumento(
    string NomeDoProcesso, IdentificadorLegivel IdentificadorDoProcesso, string NomeDoItem, PapelDaPublicacaoPrevista Papel,
    LocalidadeRegente Municipio);
