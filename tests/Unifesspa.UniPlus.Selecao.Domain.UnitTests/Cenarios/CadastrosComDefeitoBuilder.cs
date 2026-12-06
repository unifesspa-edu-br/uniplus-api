namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConceitoDaAvaliacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Os cadastros que a conferência lê a cada transição, tal como ficam para um processo conforme, com um defeito por vez. O
/// defeito de cadastro vale tanto ao publicar quanto ao retificar, porque o cadastro é lido de novo em cada uma.
/// </summary>
internal sealed class CadastrosComDefeitoBuilder
{
    private readonly ProcessoSeletivo _processo;
    private readonly Dictionary<string, string> _tiposUnicos = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ClassificacaoDoTipoDeAto> _classificacoes = new(StringComparer.Ordinal);
    private ContextoDeContagemDePrazos _contagem = ContagemDePrazosDeTeste.ComCalendarioVigente;
    private CorretoresDasEtapas _corretores;
    private MotivosEscolhidos _motivos;
    private string? _regraAusente;

    private CadastrosComDefeitoBuilder(ProcessoSeletivo processo)
    {
        _processo = processo;
        TiposDeAtoUnicosPorObjeto tipos = TiposDeAtoUnicosDeTeste.Do(processo);
        foreach (DeclaracaoDeAto declaracao in Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma.TiposDeAtoDoCronograma.DeclaracoesDeAtos(processo.Declaracao()))
        {
            _classificacoes[declaracao.AtoCodigo] = tipos.ClassificacaoDe(declaracao.AtoCodigo)!;
        }
        _corretores = CorretoresDeTeste.DoProcesso(processo);
        _motivos = MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo);
    }

    internal static CadastrosComDefeitoBuilder Para(ProcessoSeletivo processo)
    {
        ArgumentNullException.ThrowIfNull(processo);

        return new(processo);
    }

    internal CadastrosComDefeitoBuilder SemCalendarioVigente()
    {
        _contagem = ContextoDeContagemDePrazos.SemCalendario;

        return this;
    }

    internal CadastrosComDefeitoBuilder SemARegra(string codigoDaRegra)
    {
        _regraAusente = codigoDaRegra;

        return this;
    }

    internal CadastrosComDefeitoBuilder ComTipoDeAtoUnico(string codigoDoAto)
    {
        _tiposUnicos[codigoDoAto] = $"Nome de {codigoDoAto}";

        return this;
    }

    internal CadastrosComDefeitoBuilder ComAtoSemClassificacaoDeResultado(string codigoDoAto) =>
        Classificar(codigoDoAto, new ClassificacaoDoTipoDeAto(EhResultado: false, CongelaConfiguracao: false));

    internal CadastrosComDefeitoBuilder ComAtoDeResultadoSemPapel(string codigoDoAto) =>
        Classificar(codigoDoAto, new ClassificacaoDoTipoDeAto(EhResultado: true, CongelaConfiguracao: false));

    internal CadastrosComDefeitoBuilder ComTipoQueCongelaDeclaradoComoResultado(string codigoDoAto) =>
        Classificar(codigoDoAto, new ClassificacaoDoTipoDeAto(EhResultado: false, CongelaConfiguracao: true));

    /// <summary>Cada etapa que exige correção independente passa a ter um corretor só, e a regra pede dois distintos.</summary>
    internal CadastrosComDefeitoBuilder ComUmCorretor()
    {
        _corretores = new CorretoresDasEtapas(_processo.Etapas
            .Where(static etapa => etapa.TipoEtapa.ExigeCorrecaoIndependente && etapa.RegraConsolidacao is not null)
            .Select(static etapa => etapa.RegraConsolidacao!)
            .Distinct()
            .ToDictionary(static regra => regra, static _ => CorretoresDaRegra.SemNovoCorretor(1)));

        return this;
    }

    internal CadastrosComDefeitoBuilder ComMotivoInativo(int versaoQueNasce)
    {
        MotivoDeDecisao origem = ProcessoParaMotivos.DaIsencao("CADASTRO_UNICO", SentidoDoMotivo.Favoravel);
        LugarDaDecisao lugar = ProcessoParaMotivos.LugarDaFase(_processo, "INSCRICAO");
        MotivoDeDecisaoDoProcesso escolhido = ProcessoParaMotivos.Escolha(_processo, lugar, origem, versaoQueNasce);
        origem.Desativar();
        _motivos = new MotivosEscolhidos(
            [.. MotivosDeDecisaoDoProcessoDeTeste.Escolha(_processo), new(escolhido, origem)], versaoQueNasce);

        return this;
    }

    internal CadastrosDaConfiguracao Montar() => CadastrosDeTeste
        .Com(contagemDePrazos: _contagem, tiposDeAtoUnicos: TiposDeAto(), corretores: _corretores, motivosEscolhidos: _motivos)
        .ComRegrasDo(_processo, _regraAusente);

    private CadastrosComDefeitoBuilder Classificar(string codigoDoAto, ClassificacaoDoTipoDeAto classificacao)
    {
        _classificacoes[codigoDoAto] = classificacao;

        return this;
    }

    private TiposDeAtoUnicosPorObjeto TiposDeAto()
    {
        Dictionary<string, string> nomes = _classificacoes.Keys.ToDictionary(static codigo => codigo, static codigo => $"Nome de {codigo}", StringComparer.Ordinal);
        foreach ((string codigo, string nome) in _tiposUnicos)
        {
            nomes[codigo] = nome;
        }

        return TiposDeAtoUnicosPorObjeto.ParaChecklist(_tiposUnicos, [], _classificacoes, nomes);
    }
}
