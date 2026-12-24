namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As origens do dado lidas de uma versão publicada, e nunca do cadastro atual: o formulário que coleta o campo, as dependências do dado
/// calculado e a fase em que o catálogo, copiado para a versão, situa o dado.
/// </summary>
/// <param name="Configuracao">A configuração publicada na versão.</param>
/// <param name="FaseDoCatalogoPorDado">Por código do dado, o código da fase em que ele fica conhecido; o dado que falta não tem fase conhecida.</param>
/// <param name="Agregados">Os dados que resumem as respostas de um grupo do formulário.</param>
internal sealed record OrigensDoDadoNaConfiguracaoPublicada(
    ConfiguracaoPublicada Configuracao,
    IReadOnlyDictionary<string, string> FaseDoCatalogoPorDado,
    IReadOnlyList<DefinicaoAgregado> Agregados) : IOrigensDoDado
{
    private readonly ILookup<string, string> _dadosCitadosPelasDerivacoes = Configuracao.DerivacoesEfetivas()
        .SelectMany(static regra => regra.DadosCitados.Select(citado => (regra.CodigoDado, Citado: citado)))
        .ToLookup(static par => par.CodigoDado, static par => par.Citado, StringComparer.Ordinal);

    public IReadOnlyCollection<FaseCronograma> Cronograma => Configuracao.Cronograma.CronogramaFases;

    public string? CodigoDaFaseDoCatalogo(string dado) => FaseDoCatalogoPorDado.GetValueOrDefault(dado);

    public IEnumerable<FaseCronograma> FasesDosFormulariosQueColetam(string dado) => Configuracao.Coleta.Campos
        .Where(campo => string.Equals(campo.DadoCodigo, dado, StringComparison.Ordinal))
        .Select(campo => FaseDoFormulario(campo.FormularioId)).OfType<FaseCronograma>();

    public IEnumerable<string> Dependencias(string dado) => FaseEfetivaDoDado.DependenciasDoDado(
        dado,
        _dadosCitadosPelasDerivacoes[dado],
        Agregados.Where(agregado => string.Equals(agregado.Codigo, dado, StringComparison.Ordinal)).Select(static agregado => agregado.DadoDeMembro));

    /// <summary>A fase do formulário que pergunta o grupo; nula quando nenhum formulário do cronograma o pergunta.</summary>
    internal FaseCronograma? FaseDoGrupo(string grupo) => FaseDoFormulario(Configuracao.Coleta.GruposColetados
        .FirstOrDefault(coletado => string.Equals(coletado.Codigo, grupo, StringComparison.Ordinal))?.FormularioId);

    private FaseCronograma? FaseDoFormulario(Guid? formularioId) =>
        Configuracao.Coleta.Formularios.FirstOrDefault(formulario => formulario.Id == formularioId)?.FaseId is { } faseId
            ? Cronograma.FirstOrDefault(fase => fase.Id == faseId)
            : null;
}
