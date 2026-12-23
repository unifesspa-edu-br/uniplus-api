namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

/// <summary>O que rege um julgamento para a pessoa que atua nele, em um instante.</summary>
/// <param name="NumeroDaVersaoRegente">A versão do edital cujos motivos e regra de deliberação valem.</param>
/// <param name="FimDoPrazo">O fim do prazo de recurso; a partir dele a banca julga.</param>
/// <param name="Atuacao">
/// A pessoa com a banca e a regra; nula quando o sistema não sabe aplicar a regra de deliberação da banca.
/// </param>
internal sealed record CondicoesDoJulgamento(int NumeroDaVersaoRegente, DateTimeOffset FimDoPrazo, AtuacaoNoJulgamento? Atuacao);
