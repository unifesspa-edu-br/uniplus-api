namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using System.Collections.Frozen;

using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>
/// O que a camada de aplicação leu dos cadastros vivos, uma vez e como valor, para julgar a configuração: o domínio não
/// conhece os cadastros (ADR-0042). É classe, e não registro, porque igualdade de valor não faz sentido para uma leitura de
/// cadastros feita uma única vez.
/// </summary>
public sealed class CadastrosDaConfiguracao
{
    private readonly FrozenDictionary<string, DadoDoCandidatoCitado> _dadosDoCandidato = FrozenDictionary<string, DadoDoCandidatoCitado>.Empty;
    private readonly FrozenDictionary<Guid, string> _nomesDasFases = FrozenDictionary<Guid, string>.Empty;
    private readonly FrozenDictionary<(string Codigo, string Versao), RegraDoCatalogoCitada> _regras = FrozenDictionary<(string Codigo, string Versao), RegraDoCatalogoCitada>.Empty;

    public CadastrosDaConfiguracao(
        ContextoDeContagemDePrazos contagemDePrazos,
        DadosDeModalidade dadosDeModalidade,
        TiposDeAtoUnicosPorObjeto tiposDeAtoUnicos,
        CorretoresDasEtapas corretores,
        ProtecaoVigenteDasExigencias protecao,
        MotivosEscolhidos motivosEscolhidos,
        HistoricoDasVersoesPublicadas? historico = null)
    {
        ArgumentNullException.ThrowIfNull(contagemDePrazos);
        ArgumentNullException.ThrowIfNull(dadosDeModalidade);
        ArgumentNullException.ThrowIfNull(tiposDeAtoUnicos);
        ArgumentNullException.ThrowIfNull(corretores);
        ArgumentNullException.ThrowIfNull(protecao);
        ArgumentNullException.ThrowIfNull(motivosEscolhidos);

        ContagemDePrazos = contagemDePrazos;
        DadosDeModalidade = dadosDeModalidade;
        TiposDeAtoUnicos = tiposDeAtoUnicos;
        Corretores = corretores;
        Protecao = protecao;
        MotivosEscolhidos = motivosEscolhidos;
        Historico = historico ?? HistoricoDasVersoesPublicadas.AntesDaPrimeiraPublicacao;
    }

    /// <summary>O calendário vigente e o fuso institucional.</summary>
    public ContextoDeContagemDePrazos ContagemDePrazos { get; }

    public DadosDeModalidade DadosDeModalidade { get; }

    public TiposDeAtoUnicosPorObjeto TiposDeAtoUnicos { get; }

    public CorretoresDasEtapas Corretores { get; }

    /// <summary>A proteção efetiva das exigências, a mesma em todo caminho que julga a configuração.</summary>
    public ProtecaoVigenteDasExigencias Protecao { get; }

    /// <summary>Os motivos de decisão que o processo escolheu, com a situação de cada um no cadastro, para a versão que nasce.</summary>
    public MotivosEscolhidos MotivosEscolhidos { get; }

    /// <summary>As regras encontradas no catálogo vivo, pelo código e pela versão.</summary>
    public IReadOnlyDictionary<(string Codigo, string Versao), RegraDoCatalogoCitada> Regras
    {
        get => _regras;
        init => _regras = (value ?? throw new ArgumentNullException(nameof(value))).ToFrozenDictionary();
    }

    /// <summary>Os dados do candidato lidos do catálogo, pelo código.</summary>
    public IReadOnlyDictionary<string, DadoDoCandidatoCitado> DadosDoCandidato
    {
        get => _dadosDoCandidato;
        init => _dadosDoCandidato = (value ?? throw new ArgumentNullException(nameof(value))).ToFrozenDictionary(StringComparer.Ordinal);
    }

    /// <summary>Os nomes atuais das fases, pelo identificador de origem.</summary>
    public IReadOnlyDictionary<Guid, string> NomesDasFases
    {
        get => _nomesDasFases;
        init => _nomesDasFases = (value ?? throw new ArgumentNullException(nameof(value))).ToFrozenDictionary();
    }

    /// <summary>
    /// A precedência entre fases que o cadastro tinha no momento da leitura, ou o registro de que a operação não a pediu. É
    /// obrigatória para que nenhum caminho que julga a configuração esqueça de informá-la.
    /// </summary>
    public required PrecedenciasDosCadastros Precedencias { get; init; }

    public required MunicipiosConferidosNoGeo MunicipiosDoGeo { get; init; }

    /// <summary>
    /// O catálogo de dados lido uma vez, na visão que as conferências das regras de formulário e de exigência usam: em que
    /// fase cada dado fica conhecido e de que dados depende cada derivado. Obrigatório para que nenhum caminho que julga a
    /// configuração a julgue sem ele.
    /// </summary>
    public required CatalogoDosDadosCitados CatalogoDosDados { get; init; }

    public IReadOnlyDictionary<string, DadoDoCatalogoParaOpcoes> DadosParaOpcoes { get; init; } = new Dictionary<string, DadoDoCatalogoParaOpcoes>(StringComparer.Ordinal);

    /// <summary>Cadastro de assinantes lido para a conferência das fases.</summary>
    public CadastroDosAssinantes Assinantes { get; init; } = CadastroDosAssinantes.NaoLido;

    public int LimiteDeMunicipiosDeProva { get; init; } = 100;

    /// <summary>Declarações ausentes na versão vigente em fases protegidas pela execução.</summary>
    public DeclaracoesAusentesEmFasesProtegidas DeclaracoesAusentesEmFasesProtegidas { get; init; } = DeclaracoesAusentesEmFasesProtegidas.Nenhuma();

    /// <summary>A leitura do que os formulários coletaram nas versões publicadas.</summary>
    public HistoricoDasVersoesPublicadas Historico { get; }
}
