namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As origens do dado lidas da configuração declarada: o ponto de resolução que o catálogo dá a cada dado, o formulário que coleta o
/// campo e as dependências declaradas pelo derivado, pela regra de derivação ou pelo agregado de grupo repetível.
/// </summary>
internal sealed record OrigensDoDadoNaConfiguracaoDeclarada(
    ConfiguracaoDeclarada Configuracao,
    IReadOnlyDictionary<string, string> PontoResolucaoPorDado,
    IReadOnlyDictionary<string, string> MembroPorAgregado) : IOrigensDoDado
{
    public IReadOnlyCollection<FaseCronograma> Cronograma => Configuracao.Cronograma.CronogramaFases;

    public string? CodigoDaFaseDoCatalogo(string dado) => PontoResolucaoPorDado.GetValueOrDefault(dado);

    public IEnumerable<FaseCronograma> FasesDosFormulariosQueColetam(string dado) =>
        Configuracao.Coleta.Campos.FirstOrDefault(campo => string.Equals(campo.DadoCodigo, dado, StringComparison.Ordinal)) is { } coletado
        && Configuracao.Coleta.Formularios.FirstOrDefault(formulario => formulario.Id == coletado.FormularioId)?.FaseId is { } faseDoFormulario
        && Cronograma.FirstOrDefault(fase => fase.Id == faseDoFormulario) is { } fase
            ? [fase]
            : [];

    public IEnumerable<string> Dependencias(string dado) =>
        FaseEfetivaDoDado.DependenciasDoDado(Configuracao, dado, MembroPorAgregado);
}
