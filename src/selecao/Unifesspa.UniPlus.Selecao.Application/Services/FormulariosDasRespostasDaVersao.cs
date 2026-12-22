namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class FormulariosDasRespostasDaVersao
{
    /// <remarks>
    /// O dado calculado entra com o formulário dono dele mesmo quando esse formulário não está entre os
    /// <paramref name="formularios"/>: quem quer só o que eles perguntam usa as definições das respostas admitidas.
    /// </remarks>
    public static FormulariosDasRespostas Montar(ConfiguracaoPublicada configuracao, IReadOnlyList<FormularioProcesso> formularios)
    {
        Dictionary<Guid, string> codigos = formularios.ToDictionary(static f => f.Id, static f => f.Codigo.Valor);
        Dictionary<string, string> dados = DadosDosFormularios(configuracao, codigos);
        Dictionary<string, string> grupos = new(StringComparer.Ordinal);
        foreach (GrupoColetado grupo in configuracao.Coleta.GruposColetados)
            if (grupo.FormularioId is { } id && codigos.TryGetValue(id, out string? codigo))
                grupos.TryAdd(grupo.Codigo, codigo);
        Dictionary<string, string> fases = formularios.ToDictionary(static f => f.Codigo.Valor,
            f => configuracao.Cronograma.CronogramaFases.Single(fase => fase.Id == f.FaseId).Chave.Valor, StringComparer.Ordinal);
        foreach (FormulariosDonosDosDadosCalculados.DonoDoDado dono in configuracao.DonosDosDadosCalculados)
            dados.TryAdd(dono.Dado, dono.FormularioCodigo);
        return new(dados, grupos, fases);
    }

    private static Dictionary<string, string> DadosDosFormularios(ConfiguracaoPublicada configuracao, Dictionary<Guid, string> codigos)
    {
        Dictionary<string, string> dados = new(StringComparer.Ordinal);
        foreach (DadoColetado campo in configuracao.Coleta.Itens)
            if (campo.FormularioId is { } id && codigos.TryGetValue(id, out string? codigo))
                dados.TryAdd(campo.DadoCodigo, codigo);
        return dados;
    }
}
