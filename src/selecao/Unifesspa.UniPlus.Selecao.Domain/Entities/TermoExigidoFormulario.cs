namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um termo de consentimento ou declaração que o formulário exige (UNI-REQ-0086): escolhido no
/// catálogo por termo e versão, nunca digitado no processo, com exibição e obrigatoriedade que
/// podem depender das respostas do candidato (UNI-REQ-0145).
/// </summary>
/// <remarks>
/// O conteúdo da versão — código do termo, número da versão, nome, texto, base legal e hash — é copiado quando o
/// termo é escolhido. A versão promovida é imutável no catálogo, então a cópia é o que o edital
/// congela, e mudar o catálogo depois não altera o processo (ADR-0061).
/// </remarks>
public sealed class TermoExigidoFormulario : EntityBase, IParteDoProcesso
{
    public const int NomeMaxLength = 200;

    /// <summary>Tamanho máximo do código do termo no catálogo.</summary>
    public const int TermoCodigoMaxLength = 80;

    public Guid ProcessoSeletivoId { get; private set; }

    /// <summary>O formulário que exige o termo; atribuído pelo processo.</summary>
    public Guid? FormularioId { get; private set; }

    /// <summary>Identificador próprio da exigência no formulário, estável mesmo entre termos de nome igual.</summary>
    public string Codigo { get; private set; } = string.Empty;

    /// <summary>Posição do termo no formulário, única no formulário.</summary>
    public int Ordem { get; private set; }

    public Guid TermoId { get; private set; }

    public Guid VersaoId { get; private set; }

    /// <summary>Código estável do termo no catálogo, congelado com a versão: é o que o documento de configuração cita.</summary>
    public string TermoCodigo { get; private set; } = string.Empty;

    /// <summary>Número da versão dentro do termo, congelado com ela, a partir de 1.</summary>
    public int VersaoNumero { get; private set; }

    public string Nome { get; private set; } = string.Empty;

    public string Texto { get; private set; } = string.Empty;

    public string BaseLegal { get; private set; } = string.Empty;

    public string HashVersao { get; private set; } = string.Empty;

    /// <summary>Quando o termo aparece; <see langword="null"/> é sempre.</summary>
    public PredicadoDnf? Exibicao { get; private set; }

    public Obrigatoriedade Obrigatoriedade { get; private set; } = Obrigatoriedade.Sempre;

    public TermoDeclarado Declarado => new(Codigo, Ordem, Exibicao, Obrigatoriedade);

    internal static TermoExigidoFormulario Proposto(TermoDeclarado declarado) => new()
    {
        Codigo = declarado.Codigo,
        Ordem = declarado.Ordem,
        Exibicao = declarado.Exibicao,
        Obrigatoriedade = declarado.Obrigatoriedade,
    };

    private TermoExigidoFormulario() { }

    private TermoExigidoFormulario(
        string codigo,
        int ordem,
        VersaoTermoEscolhida versao,
        PredicadoDnf? exibicao,
        Obrigatoriedade obrigatoriedade,
        FormularioProcesso? formulario)
    {
        Codigo = codigo ?? string.Empty;
        Ordem = ordem;
        FormularioId = formulario?.Id;
        CongelarVersao(versao);
        Exibicao = exibicao;
        Obrigatoriedade = obrigatoriedade;
    }

    private void CongelarVersao(VersaoTermoEscolhida versao)
    {
        TermoId = versao.TermoId;
        VersaoId = versao.VersaoId;
        TermoCodigo = versao.TermoCodigo;
        VersaoNumero = versao.VersaoNumero;
        Nome = versao.Conteudo.Nome;
        Texto = versao.Conteudo.Texto;
        BaseLegal = versao.Conteudo.BaseLegal;
        HashVersao = versao.Conteudo.HashVersao;
    }

    /// <summary>Os dados que as condições do termo citam, sem repetição.</summary>
    public IReadOnlyCollection<string> DadosCitados =>
        [.. (Exibicao?.DadosCitados ?? []).Concat(Obrigatoriedade.DadosCitados).Distinct(StringComparer.Ordinal)];

    /// <summary>O termo utilizado na conferência das dependências do formulário.</summary>
    public TermoDoGrafo ParaGrafo() => new(Codigo, DadosCitados);

    /// <summary>A versão e o conteúdo fixados para conferir o aceite.</summary>
    public TermoAdmitido ParaAceite() => new(VersaoId, HashVersao, Nome);

    /// <summary>As condições do termo, para os vínculos e as referências a valor do processo.</summary>
    public IEnumerable<CondicaoDnf> Condicoes =>
        (Exibicao?.Clausulas ?? []).Concat(Obrigatoriedade.Predicado?.Clausulas ?? []).SelectMany(static c => c.Condicoes);

    /// <summary>
    /// Acumula as violações de forma (ADR-0125). A versão chega já resolvida no catálogo; a
    /// unicidade de código e de ordem é do formulário.
    /// </summary>
    /// <param name="formulario">O formulário que exige o termo, quando já existe; o processo liga o termo ao formulário que define.</param>
    public static Result<TermoExigidoFormulario> Criar(
        string codigo,
        int? ordem,
        VersaoTermoEscolhida versao,
        PredicadoDnf? exibicao,
        Obrigatoriedade obrigatoriedade,
        FormularioProcesso? formulario = null)
    {
        ArgumentNullException.ThrowIfNull(versao);
        ArgumentNullException.ThrowIfNull(obrigatoriedade);

        List<FieldError> erros = FormaDoTermo.ValidarFormaBasica(codigo, ordem);
        if (erros.Count > 0)
        {
            return Result<TermoExigidoFormulario>.ValidationFailure(erros);
        }

        return Result<TermoExigidoFormulario>.Success(new TermoExigidoFormulario(codigo, ordem.GetValueOrDefault(), versao, exibicao, obrigatoriedade, formulario));
    }

    void IParteDoProcesso.VincularProcesso(Guid processoSeletivoId) => ProcessoSeletivoId = processoSeletivoId;

    internal void VincularFormulario(FormularioProcesso formulario) => FormularioId = formulario.Id;

    internal TermoExigidoFormulario NoFormulario(FormularioProcesso formulario)
    {
        TermoExigidoFormulario copia = (TermoExigidoFormulario)MemberwiseClone();
        copia.VincularFormulario(formulario);
        return copia;
    }
}

/// <summary>A versão do catálogo escolhida para o termo, com o conteúdo que o processo congela.</summary>
public sealed record VersaoTermoEscolhida(
    Guid TermoId, Guid VersaoId, string TermoCodigo, int VersaoNumero, ConteudoDaVersaoDoTermo Conteudo);

public static class TermoExigidoFormularioErrorCodes
{
    public const string ObrigatoriedadeInvalida = "TermoExigidoFormulario.ObrigatoriedadeInvalida";
    public const string VersaoNaoEncontrada = "TermoExigidoFormulario.VersaoNaoEncontrada";
    public const string EntradaMalformada = "TermoExigidoFormulario.EntradaMalformada";
}
