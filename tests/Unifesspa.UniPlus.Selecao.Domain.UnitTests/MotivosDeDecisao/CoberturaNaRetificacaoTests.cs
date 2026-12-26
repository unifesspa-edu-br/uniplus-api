namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.MotivosDeDecisao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;

public sealed class CoberturaNaRetificacaoTests
{
    private const string CodigoDaCobertura = "motivos_cobrem_as_decisoes_do_processo";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Homologacao_AvaliacaoIniciada_DispensaMotivosETipo(bool declaraTipo)
    {
        ConfiguracaoDeclarada configuracao = Homologacao(declaraTipo);
        DeclaracoesMantidasAusentes ausentes = Ausencias(configuracao, true, false);
        LugaresDaDecisao lugares = LugaresDaDecisao.Da(configuracao).ComAvaliacoesIniciadas(ausentes);

        CoberturaDosMotivos.Faltas(configuracao, lugares, []).Should().BeEmpty();
        ItensDosMotivosDeDecisao.Avaliar(configuracao, new MotivosEscolhidos([], 1), ausentes)
            .Single(static item => item.Codigo == CodigoDaCobertura).Ok.Should().BeTrue();
    }

    [Theory]
    [InlineData(true, MotivoDeDecisaoErrorCodes.CoberturaInsuficiente)]
    [InlineData(false, MotivoDeDecisaoErrorCodes.TipoDeDecisaoNaoDeclarado)]
    public void Homologacao_AvaliacaoNaoIniciada_ExigeMotivoETipo(bool declaraTipo, string codigo)
    {
        ConfiguracaoDeclarada configuracao = Homologacao(declaraTipo);
        DeclaracoesMantidasAusentes ausentes = Ausencias(configuracao, false, false);
        LugaresDaDecisao lugares = LugaresDaDecisao.Da(configuracao).ComAvaliacoesIniciadas(ausentes);

        CoberturaDosMotivos.Faltas(configuracao, lugares, []).Select(static falta => falta.Error.Code).Should().Contain(codigo);
        ItensDosMotivosDeDecisao.Avaliar(configuracao, new MotivosEscolhidos([], 1), ausentes)
            .Single(static item => item.Codigo == CodigoDaCobertura).Ok.Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AvaliarConformidade_HomologacaoSemTipo_ConsideraAvaliacaoIniciada(bool iniciada)
    {
        ConfiguracaoDeclarada configuracao = Homologacao(false);
        DeclaracoesMantidasAusentes ausentes = iniciada
            ? Ausencias(configuracao, true, false) : DeclaracoesMantidasAusentes.Nenhuma();
        CadastrosDaConfiguracao cadastros = CadastrosCom(ausentes);

        ChecklistDeConformidade.AvaliarConformidade(configuracao, cadastros)
            .Single(static item => item.Codigo == CodigoDaCobertura).Ok.Should().Be(iniciada);
    }

    private static CadastrosDaConfiguracao CadastrosCom(DeclaracoesMantidasAusentes ausentes)
    {
        CadastrosDaConfiguracao c = CadastrosDeTeste.Padrao;
        return new(c.ContagemDePrazos, c.DadosDeModalidade, c.TiposDeAtoUnicos, c.Corretores, c.Protecao, c.MotivosEscolhidos)
        {
            MunicipiosDoGeo = c.MunicipiosDoGeo,
            Precedencias = c.Precedencias,
            CatalogoDosDados = c.CatalogoDosDados,
            DeclaracoesMantidasAusentes = ausentes,
        };
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnaliseDocumental_EtapaIniciada_DispensaMotivoETipo(bool declaraTipo)
    {
        ConfiguracaoDeclarada configuracao = AnaliseDocumental(declaraTipo);
        LugaresDaDecisao lugares = LugaresDaDecisao.Da(configuracao).ComAvaliacoesIniciadas(Ausencias(configuracao, false, true));

        CoberturaDosMotivos.Faltas(configuracao, lugares, []).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true, MotivoDeDecisaoErrorCodes.CoberturaInsuficiente)]
    [InlineData(false, MotivoDeDecisaoErrorCodes.TipoDeDecisaoNaoDeclarado)]
    public void AnaliseDocumental_EtapaNova_ExigeMotivoETipo(bool declaraTipo, string codigo)
    {
        ConfiguracaoDeclarada configuracao = AnaliseDocumental(declaraTipo);
        LugaresDaDecisao lugares = LugaresDaDecisao.Da(configuracao).ComAvaliacoesIniciadas(DeclaracoesMantidasAusentes.Nenhuma());

        CoberturaDosMotivos.Faltas(configuracao, lugares, []).Select(static falta => falta.Error.Code).Should().Contain(codigo);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 2)]
    public void AnaliseDocumental_FaseEmChamadas_CobraOsDoisMotivosSoOndeAAvaliacaoNaoComecou(bool iniciada, int esperadas)
    {
        ModeloDeFase fase = new("HABILITACAO", 1)
        {
            Bancas = [BancasDeTeste.DaFase(TipoDeBanca.AnaliseDocumental)],
            TiposDeDecisao = [TipoMotivoDeDecisao.AnaliseDocumental.Codigo()],
        };
        ConfiguracaoDeclarada configuracao = Lida([fase.Adotada()], [], OrigemNoDocumento.Identidade);
        LugaresDaDecisao lugares = LugaresDaDecisao.Da(configuracao).ComAvaliacoesIniciadas(Ausencias(configuracao, iniciada, false));

        CoberturaDosMotivos.Faltas(configuracao, lugares, []).Should().HaveCount(esperadas);
    }

    [Fact]
    public void DaVersao_AvaliacaoIniciada_MarcaSomenteLugaresDaVersao()
    {
        ConfiguracaoDeclarada configuracao = AnaliseDocumental(true);
        DeclaracoesMantidasAusentes ausentes = Ausencias(configuracao, false, true);
        LugarDaDecisao etapa = LugarDaDecisao.DaEtapa(configuracao.Avaliacao.Etapas[0].Id);

        ausentes.AvaliacaoComecouEm(etapa).Should().BeTrue();
        ausentes.AvaliacaoComecouEm(LugarDaDecisao.DaEtapa(Guid.NewGuid())).Should().BeFalse();
        DeclaracoesMantidasAusentes.Nenhuma().AvaliacaoComecouEm(etapa).Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Isencao_CoberturaDaFase_DependeDoInicioDaAvaliacao(bool iniciada)
    {
        ConfiguracaoDeclarada raiz = ProcessoParaMotivos.Rascunho("CADASTRO_UNICO").Declaracao();
        ModeloDeFase fase = new("ISENCAO", 1) { TiposDeDecisao = [TipoMotivoDeDecisao.IsencaoDaTaxa.Codigo()] };
        ConfiguracaoDeclarada configuracao = Lida([fase.Adotada()], [], OrigemNoDocumento.Identidade, raiz);
        LugaresDaDecisao lugares = LugaresDaDecisao.Da(configuracao).ComAvaliacoesIniciadas(Ausencias(configuracao, iniciada, false));

        CoberturaDosMotivos.Faltas(configuracao, lugares, []).Count().Should().Be(iniciada ? 0 : 2);
    }

    [Fact]
    public void Homologacao_FaseNovaNaRetificacao_ExigeMotivoFavoravel()
    {
        ConfiguracaoDeclarada configuracao = Homologacao(true);
        ConfiguracaoDeclarada versaoPublicada = Lida([], [], OrigemNoDocumento.Identidade);
        DeclaracoesMantidasAusentes ausentes = Ausencias(versaoPublicada, true, false);
        LugaresDaDecisao lugares = LugaresDaDecisao.Da(configuracao).ComAvaliacoesIniciadas(ausentes);

        CoberturaDosMotivos.Faltas(configuracao, lugares, []).Select(static falta => falta.Error.Code)
            .Should().ContainSingle().Which.Should().Be(MotivoDeDecisaoErrorCodes.CoberturaInsuficiente);
    }

    [Fact]
    public void Cobertura_LugarProtegidoEOutrosNaoProtegidos_PreservaSequenciaDasRecusas()
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoComLugaresProtegidosENaoProtegidos();
        FaseCronograma primeira = configuracao.Cronograma.CronogramaFases[0];
        FasesIniciadas iniciadas = new([], fasesProdutoras: [primeira.TipoFaseOrigemId]);
        DadosDaExecucao dados = new() { FasesIniciadas = iniciadas, Instante = DateTimeOffset.UnixEpoch, ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>() };
        AndamentoDasFases andamento = new(configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas, dados);
        DeclaracoesMantidasAusentes ausentes = DeclaracoesMantidasAusentes.DaVersao(configuracao.Cronograma, configuracao.Avaliacao, andamento);
        LugaresDaDecisao lugares = LugaresDaDecisao.Da(configuracao).ComAvaliacoesIniciadas(ausentes);

        CoberturaDosMotivos.Faltas(configuracao, lugares, []).Select(static falta => (falta.Field, falta.Error.Code)).Should().Equal(
            ("fases[1].regraDeHomologacao", MotivoDeDecisaoErrorCodes.TipoDeDecisaoNaoDeclarado),
            ("fases[2].regraDeHomologacao", MotivoDeDecisaoErrorCodes.CoberturaInsuficiente),
            (MotivosEscolhidos.CampoDosMotivos, MotivoDeDecisaoErrorCodes.CoberturaInsuficiente));
    }

    private static ConfiguracaoDeclarada ConfiguracaoComLugaresProtegidosENaoProtegidos()
    {
        RegraDeHomologacaoDasInscricoes regra = RegraDeHomologacaoDasInscricoes.Declarar("RESULTADO", []);
        ModeloDeFase primeira = new ModeloDeFase("PRIMEIRA", 1).Homologando(regra);
        ModeloDeFase segunda = new ModeloDeFase("SEGUNDA", 2).Homologando(regra) with { TiposDeDecisao = null };
        ModeloDeFase terceira = new ModeloDeFase("TERCEIRA", 3).Homologando(regra);
        ModeloDeEtapa etapa = new("Documentos")
        {
            Bancas = [BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental)],
            TiposDeDecisao = [TipoMotivoDeDecisao.AnaliseDocumental.Codigo()]
        };
        return Lida([primeira.Adotada(), segunda.Adotada(), terceira.Adotada()], [etapa.Adotada()], OrigemNoDocumento.Identidade);
    }

    private static ConfiguracaoDeclarada Homologacao(bool declaraTipo)
    {
        RegraDeHomologacaoDasInscricoes regra = RegraDeHomologacaoDasInscricoes.Declarar("RESULTADO", []);
        ModeloDeFase fase = new ModeloDeFase("HOMOLOGACAO_INSCRICOES", 1).Homologando(regra);
        return Lida([(declaraTipo ? fase : fase with { TiposDeDecisao = null }).Adotada()], [], OrigemNoDocumento.Identidade);
    }

    private static ConfiguracaoDeclarada AnaliseDocumental(bool declaraTipo)
    {
        ModeloDeEtapa etapa = new("Documentos")
        {
            Bancas = [BancasDeTeste.DaEtapa(TipoDeBanca.AnaliseDocumental)],
            TiposDeDecisao = declaraTipo ? [TipoMotivoDeDecisao.AnaliseDocumental.Codigo()] : null,
        };
        return Lida([], [etapa.Adotada()], OrigemNoDocumento.Identidade);
    }

    private static DeclaracoesMantidasAusentes Ausencias(ConfiguracaoDeclarada configuracao, bool faseIniciada, bool etapaIniciada)
    {
        FaseCronograma[] fases = [.. configuracao.Cronograma.CronogramaFases];
        EtapaProcesso[] etapas = [.. configuracao.Avaliacao.Etapas];
        FasesIniciadas iniciadas = new([], etapas: etapaIniciada ? etapas.Select(static etapa => new EtapaIniciada(etapa.Id, etapa.Nome, true)) : [],
            fasesProdutoras: faseIniciada ? fases.Select(static fase => fase.TipoFaseOrigemId) : []);
        DadosDaExecucao dados = new() { FasesIniciadas = iniciadas, Instante = DateTimeOffset.UnixEpoch, ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>() };
        AndamentoDasFases andamento = new(fases, etapas, dados);
        return DeclaracoesMantidasAusentes.DaVersao(configuracao.Cronograma, configuracao.Avaliacao, andamento);
    }
}
