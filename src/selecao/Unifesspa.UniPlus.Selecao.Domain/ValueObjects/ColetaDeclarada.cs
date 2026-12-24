namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>O que o processo coleta do candidato: os campos, os grupos repetíveis, os formulários, os termos, as opções, as regras de derivação e a âncora de FAIXA_ETARIA.</summary>
public sealed class ColetaDeclarada
{
    public ColetaDeclarada(
        IReadOnlyList<DadoColetado> campos,
        IReadOnlyList<GrupoColetado> gruposColetados,
        IReadOnlyList<FormularioProcesso> formularios,
        IReadOnlyList<TermoExigidoFormulario> termosExigidos,
        IReadOnlyList<OpcaoDoDado> opcoesDeclaradas,
        IReadOnlyList<ConfiguracaoDerivacaoDado> regrasDerivacao,
        ReferenciaTemporalDados? referenciaTemporalDados)
    {
        ArgumentNullException.ThrowIfNull(campos);
        ArgumentNullException.ThrowIfNull(gruposColetados);
        ArgumentNullException.ThrowIfNull(formularios);
        ArgumentNullException.ThrowIfNull(termosExigidos);
        ArgumentNullException.ThrowIfNull(opcoesDeclaradas);
        ArgumentNullException.ThrowIfNull(regrasDerivacao);
        Campos = [.. campos];
        GruposColetados = [.. gruposColetados];
        Formularios = [.. formularios];
        TermosExigidos = [.. termosExigidos];
        OpcoesDeclaradas = [.. opcoesDeclaradas];
        OpcoesDosDados = Agrupar(opcoesDeclaradas);
        RegrasDerivacao = [.. regrasDerivacao];
        ReferenciaTemporalDados = referenciaTemporalDados;
    }

    private ColetaDeclarada(
        IReadOnlyList<OpcoesDoDado> opcoesDosDados,
        IReadOnlyList<DadoColetado> campos,
        IReadOnlyList<GrupoColetado> gruposColetados,
        IReadOnlyList<FormularioProcesso> formularios,
        IReadOnlyList<TermoExigidoFormulario> termosExigidos,
        IReadOnlyList<ConfiguracaoDerivacaoDado> regrasDerivacao,
        ReferenciaTemporalDados? referenciaTemporalDados)
        : this(campos, gruposColetados, formularios, termosExigidos,
            [.. opcoesDosDados.SelectMany(static dado => dado.Opcoes)], regrasDerivacao, referenciaTemporalDados)
    {
        ArgumentNullException.ThrowIfNull(opcoesDosDados);
        OpcoesDosDados = [.. opcoesDosDados.Select(static dado => dado with { Opcoes = [.. dado.Opcoes] })];
    }

    public static ColetaDeclarada ComOpcoesDosDados(
        IReadOnlyList<OpcoesDoDado> opcoesDosDados, IReadOnlyList<DadoColetado> campos,
        IReadOnlyList<GrupoColetado> gruposColetados, IReadOnlyList<FormularioProcesso> formularios,
        IReadOnlyList<TermoExigidoFormulario> termosExigidos, IReadOnlyList<ConfiguracaoDerivacaoDado> regrasDerivacao,
        ReferenciaTemporalDados? referenciaTemporalDados) =>
        new(opcoesDosDados, campos, gruposColetados, formularios, termosExigidos, regrasDerivacao, referenciaTemporalDados);

    private static OpcoesDoDado[] Agrupar(IReadOnlyList<OpcaoDoDado> opcoes) =>
        [.. opcoes.GroupBy(static opcao => opcao.DadoCodigo, StringComparer.Ordinal)
            .Select(static grupo => new OpcoesDoDado(grupo.Key, [.. grupo.OrderBy(static opcao => opcao.Ordem)], null, null))];

    public IReadOnlyList<OpcoesDoDado> OpcoesDosDados { get; }

    public IReadOnlyList<DadoColetado> Campos { get; }

    public IReadOnlyList<GrupoColetado> GruposColetados { get; }

    public IReadOnlyList<FormularioProcesso> Formularios { get; }

    public IReadOnlyList<TermoExigidoFormulario> TermosExigidos { get; }

    public IReadOnlyList<OpcaoDoDado> OpcoesDeclaradas { get; }

    /// <summary>Os códigos das edições do ENEM que o processo aceita, na ordem declarada.</summary>
    public IReadOnlyList<string> EdicoesDoEnemDeclaradas => [.. EdicoesDoEnemEm(OpcoesDeclaradas)];

    /// <summary>Os códigos das edições do ENEM entre as opções declaradas.</summary>
    public static IEnumerable<string> EdicoesDoEnemEm(IEnumerable<OpcaoDoDado> opcoesDeclaradas) =>
        opcoesDeclaradas
            .Where(static opcao => string.Equals(opcao.DadoCodigo, EdicaoDoEnem.Dado, StringComparison.Ordinal))
            .Select(static opcao => opcao.Codigo);

    public IReadOnlyList<ConfiguracaoDerivacaoDado> RegrasDerivacao { get; }

    public ReferenciaTemporalDados? ReferenciaTemporalDados { get; }

    /// <summary>Os itens dos formulários: os campos fora de grupo repetível.</summary>
    public IEnumerable<DadoColetado> Itens => Campos.Where(static f => f.GrupoColetadoId is null);

    /// <summary>O formulário do código, quando o processo o tem.</summary>
    public FormularioProcesso? FormularioDe(CodigoDoFormulario codigo)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        return Formularios.FirstOrDefault(f => f.Codigo == codigo);
    }

    /// <summary>Os formulários que a pessoa é obrigada a enviar na fase.</summary>
    public IReadOnlyList<FormularioProcesso> ObrigatoriosDaFase(Guid faseId) => [.. Formularios.Where(f => f.FaseId == faseId && f.Obrigatorio)];

    /// <summary>
    /// Se quem foi convocado para a fase concluiu o envio: todos os formulários obrigatórios dela foram enviados.
    /// </summary>
    /// <param name="faseId">A fase da chamada.</param>
    /// <param name="enviados">Os formulários enviados que se consideram; o rascunho não conta.</param>
    public bool EnvioDaConvocacaoConcluido(Guid faseId, IReadOnlySet<CodigoDoFormulario> enviados) =>
        ConclusaoDaFase.Cumprida(ObrigatoriosDaFase(faseId).Select(static formulario => formulario.Codigo), enviados);

    /// <summary>Os formulários no que as regras de alcance e de código conferem.</summary>
    public IReadOnlyList<FormularioDeclarado> FormulariosDeclarados => [.. Formularios.Select(static f => f.Declarado)];
}
