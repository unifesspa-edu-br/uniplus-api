namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A fase da chamada, na versão do edital que ela fixou.</summary>
internal static class FaseDaChamada
{
    internal static FaseCronograma Na(ConfiguracaoPublicada configuracao, string faseChave) =>
        configuracao.Cronograma.CronogramaFases.FirstOrDefault(fase => fase.Chave.Valor == faseChave)
            ?? throw new InvalidOperationException($"A fase '{faseChave}' da chamada não está na versão que ela fixou.");
}
