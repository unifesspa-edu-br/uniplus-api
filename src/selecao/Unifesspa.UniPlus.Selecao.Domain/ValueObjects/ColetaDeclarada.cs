namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>O que o processo coleta do candidato: os campos, os grupos repetíveis, os formulários, os termos, as opções, as regras de derivação e a âncora de FAIXA_ETARIA.</summary>
public sealed class ColetaDeclarada
{
    public ColetaDeclarada(
        IReadOnlyList<FatoColetado> campos,
        IReadOnlyList<GrupoColetado> gruposColetados,
        IReadOnlyList<FormularioProcesso> formularios,
        IReadOnlyList<TermoExigidoFormulario> termosExigidos,
        IReadOnlyList<OpcaoDeclaradaFato> opcoesDeclaradas,
        IReadOnlyList<ConfiguracaoDerivacaoFato> regrasDerivacao,
        ReferenciaTemporalFatos? referenciaTemporalFatos)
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
        ReferenciaTemporalFatos = referenciaTemporalFatos;
    }

    private ColetaDeclarada(
        IReadOnlyList<OpcoesDoDado> opcoesDosDados,
        IReadOnlyList<FatoColetado> campos,
        IReadOnlyList<GrupoColetado> gruposColetados,
        IReadOnlyList<FormularioProcesso> formularios,
        IReadOnlyList<TermoExigidoFormulario> termosExigidos,
        IReadOnlyList<ConfiguracaoDerivacaoFato> regrasDerivacao,
        ReferenciaTemporalFatos? referenciaTemporalFatos)
        : this(campos, gruposColetados, formularios, termosExigidos,
            [.. opcoesDosDados.SelectMany(static dado => dado.Opcoes)], regrasDerivacao, referenciaTemporalFatos)
    {
        ArgumentNullException.ThrowIfNull(opcoesDosDados);
        OpcoesDosDados = [.. opcoesDosDados.Select(static dado => dado with { Opcoes = [.. dado.Opcoes] })];
    }

    public static ColetaDeclarada ComOpcoesDosDados(
        IReadOnlyList<OpcoesDoDado> opcoesDosDados, IReadOnlyList<FatoColetado> campos,
        IReadOnlyList<GrupoColetado> gruposColetados, IReadOnlyList<FormularioProcesso> formularios,
        IReadOnlyList<TermoExigidoFormulario> termosExigidos, IReadOnlyList<ConfiguracaoDerivacaoFato> regrasDerivacao,
        ReferenciaTemporalFatos? referenciaTemporalFatos) =>
        new(opcoesDosDados, campos, gruposColetados, formularios, termosExigidos, regrasDerivacao, referenciaTemporalFatos);

    private static OpcoesDoDado[] Agrupar(IReadOnlyList<OpcaoDeclaradaFato> opcoes) =>
        [.. opcoes.GroupBy(static opcao => opcao.FatoCodigo, StringComparer.Ordinal)
            .Select(static grupo => new OpcoesDoDado(grupo.Key, [.. grupo.OrderBy(static opcao => opcao.Ordem)], null, null))];

    public IReadOnlyList<OpcoesDoDado> OpcoesDosDados { get; }

    public IReadOnlyList<FatoColetado> Campos { get; }

    public IReadOnlyList<GrupoColetado> GruposColetados { get; }

    public IReadOnlyList<FormularioProcesso> Formularios { get; }

    public IReadOnlyList<TermoExigidoFormulario> TermosExigidos { get; }

    public IReadOnlyList<OpcaoDeclaradaFato> OpcoesDeclaradas { get; }

    public IReadOnlyList<ConfiguracaoDerivacaoFato> RegrasDerivacao { get; }

    public ReferenciaTemporalFatos? ReferenciaTemporalFatos { get; }

    /// <summary>Os itens dos formulários: os campos fora de grupo repetível.</summary>
    public IEnumerable<FatoColetado> Itens => Campos.Where(static f => f.GrupoColetadoId is null);

    /// <summary>O formulário do código, quando o processo o tem.</summary>
    public FormularioProcesso? FormularioDe(CodigoDoFormulario codigo)
    {
        ArgumentNullException.ThrowIfNull(codigo);
        return Formularios.FirstOrDefault(f => f.Codigo == codigo);
    }

    /// <summary>Os formulários no que as regras de alcance e de código conferem.</summary>
    public IReadOnlyList<FormularioDeclarado> FormulariosDeclarados => [.. Formularios.Select(static f => f.Declarado)];
}
