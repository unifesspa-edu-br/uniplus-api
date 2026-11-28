namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Controllers;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Corpo de <see cref="ProcessoSeletivoPrazosEExigenciasController.DefinirIdentificadorLegivel"/> — omite
/// <c>ProcessoSeletivoId</c> (vem da rota).
/// </summary>
/// <remarks>
/// Kebab-case de 3 a 64 caracteres, minúsculas sem acento, começando por letra e terminando por
/// letra ou dígito, e sem a forma de um Guid. Obrigatório: não há remoção. Aceito enquanto o
/// identificador não consta em versão publicada.
/// </remarks>
public sealed record DefinirIdentificadorLegivelRequest(
    [property: ObrigatorioNoContrato]
    [property: Description("Obrigatório; ausente ou nulo é recusado (422).")]
    string? IdentificadorLegivel);
