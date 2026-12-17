namespace Unifesspa.UniPlus.Selecao.API.Http;

/// <summary>A rota que os atos da consulta ao INEP compartilham: o processo, a etapa da nota e a edição do exame.</summary>
internal static class RotasDaEdicaoDoEnem
{
    internal const string Base = "processos-seletivos/{processoSeletivoId:guid}/etapas/{etapaId:guid}/edicoes-do-enem/{edicao}";
}
