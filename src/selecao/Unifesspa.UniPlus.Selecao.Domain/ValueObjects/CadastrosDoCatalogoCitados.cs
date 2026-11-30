namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;

/// <summary>
/// O que o documento cita dos catálogos, lido uma vez no mesmo instante dos demais cadastros: as regras, o vocabulário de dados do
/// desempate, os dados do candidato da coleta, as versões de termo e os tipos de ato vigentes. Cada cadastro vazio recusa todo código.
/// </summary>
public sealed record CadastrosDoCatalogoCitados
{
    private readonly FrozenDictionary<(string Codigo, string Versao), RegraDoCatalogoCitada> _regras = FrozenDictionary<(string Codigo, string Versao), RegraDoCatalogoCitada>.Empty;
    private readonly FrozenDictionary<string, DescritorDadoCandidato> _dadosDoDesempate = FrozenDictionary<string, DescritorDadoCandidato>.Empty;
    private readonly FrozenDictionary<string, DadoDoCandidatoCitado> _dadosDoCandidato = FrozenDictionary<string, DadoDoCandidatoCitado>.Empty;
    private readonly FrozenDictionary<(string Codigo, int Numero), VersaoTermoEscolhida> _versoesDeTermo =
        FrozenDictionary<(string Codigo, int Numero), VersaoTermoEscolhida>.Empty;
    private readonly FrozenSet<string> _tiposDeAto = FrozenSet<string>.Empty;

    /// <summary>As regras do catálogo, pelo par de código e versão.</summary>
    public IReadOnlyDictionary<(string Codigo, string Versao), RegraDoCatalogoCitada> Regras
    {
        get => _regras;
        init => _regras = (value ?? throw new ArgumentNullException(nameof(value))).ToFrozenDictionary();
    }

    /// <summary>
    /// O vocabulário de dados do candidato que o desempate por condição pode citar (ADR-0111), pelo código. Só é lido quando o documento cita
    /// essa regra; vazio recusa todo dado, o que mantém fechada a leitura que o recebeu sem o vocabulário.
    /// </summary>
    public IReadOnlyDictionary<string, DescritorDadoCandidato> DadosDoDesempate
    {
        get => _dadosDoDesempate;
        init => _dadosDoDesempate = Congelado(value);
    }

    /// <summary>Os dados do candidato que a coleta cita, pelo código: a cópia do catálogo e o que as regras do formulário conferem; o dado que o catálogo não tem fica de fora.</summary>
    public IReadOnlyDictionary<string, DadoDoCandidatoCitado> DadosDoCandidato
    {
        get => _dadosDoCandidato;
        init => _dadosDoCandidato = Congelado(value);
    }

    /// <summary>Os dados do catálogo para conferir as opções do processo.</summary>
    public IReadOnlyDictionary<string, DadoDoCatalogoParaOpcoes> DadosParaOpcoes { get; init; } = new Dictionary<string, DadoDoCatalogoParaOpcoes>(StringComparer.Ordinal);

    /// <summary>As versões de termo que os formulários citam, pelo par de código do termo e número da versão; a versão que o cadastro não tem fica de fora.</summary>
    public IReadOnlyDictionary<(string Codigo, int Numero), VersaoTermoEscolhida> VersoesDeTermo
    {
        get => _versoesDeTermo;
        init => _versoesDeTermo = (value ?? throw new ArgumentNullException(nameof(value))).ToFrozenDictionary();
    }

    /// <summary>Os códigos dos tipos de ato com versão vigente no instante da leitura.</summary>
    public IReadOnlySet<string> TiposDeAto
    {
        get => _tiposDeAto;
        init => _tiposDeAto = (value ?? throw new ArgumentNullException(nameof(value))).ToFrozenSet(StringComparer.Ordinal);
    }

    private static FrozenDictionary<string, T> Congelado<T>(IReadOnlyDictionary<string, T>? cadastro) =>
        (cadastro ?? throw new ArgumentNullException(nameof(cadastro))).ToFrozenDictionary(StringComparer.Ordinal);
}
