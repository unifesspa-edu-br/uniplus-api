namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os formulários que a etapa de conferência confere: os da fase ou etapa produtora dela, cada um com a fase a que pertence.</summary>
internal static class FormulariosDaProdutora
{
    internal static IEnumerable<(FaseCronograma Fase, FormularioProcesso Formulario)> De(
        VinculosDaPreAnalise vinculos, ColetaDeclarada coleta, CronogramaDeclarado cronograma) =>
        coleta.Formularios.SelectMany(formulario => cronograma.CronogramaFases
            .Where(fase => fase.Id == formulario.FaseId && vinculos.LigamAoFormulario(fase.Chave.Valor, formulario.EtapaProdutoraChave))
            .Select(fase => (fase, formulario)));
}
