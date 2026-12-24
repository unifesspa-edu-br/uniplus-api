namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O modo de distribuição das pessoas entre as bancas de uma análise e o histórico das mudanças.</summary>
/// <param name="Forma">O modo que vale agora; manual enquanto a unidade não definir.</param>
/// <param name="Definida">Se a unidade já definiu o modo.</param>
/// <param name="Aviso">O que acontece enquanto a unidade não define o modo; nulo quando ela já definiu.</param>
/// <param name="Mudancas">As definições da unidade, da mais recente à mais antiga.</param>
public sealed record FormaDeEncaminhamentoDto(
    CodigoComRotulo<FormaDeEncaminhamento> Forma,
    bool Definida,
    string? Aviso,
    IReadOnlyList<MudancaDaFormaDeEncaminhamentoDto> Mudancas);

/// <summary>Uma definição do modo de distribuição das pessoas.</summary>
/// <param name="Numero">A ordem da definição entre as da mesma análise, a partir de 1.</param>
/// <param name="FormaAnterior">O modo que a definição anterior fixou; nulo na primeira.</param>
/// <param name="Forma">O modo definido.</param>
/// <param name="DefinidaEm">O instante da definição.</param>
/// <param name="DefinidaPorNome">O nome de quem definiu, no momento da definição; nulo quando a conta não o informou.</param>
public sealed record MudancaDaFormaDeEncaminhamentoDto(
    int Numero,
    CodigoComRotulo<FormaDeEncaminhamento>? FormaAnterior,
    CodigoComRotulo<FormaDeEncaminhamento> Forma,
    DateTimeOffset DefinidaEm,
    string? DefinidaPorNome);

/// <summary>O modo de distribuição de uma análise com o selo da revisão, que segue no cabeçalho da resposta.</summary>
/// <param name="Forma">O corpo da resposta.</param>
/// <param name="ETag">O selo da revisão em vigor.</param>
public sealed record FormaDeEncaminhamentoLidaDto(FormaDeEncaminhamentoDto Forma, string ETag);
