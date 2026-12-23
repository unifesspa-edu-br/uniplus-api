namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ConferenciaDaConfiguracao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDoPreenchimentoDasVagas;

public sealed class CausasDoPreenchimentoDasVagasTests
{
    private const string Prefixo = "preenchimentoDasVagas.";
    private static readonly RegraDoCatalogoCitada Ocupacao = RegraDoCatalogoCitada.De(RegrasDoPreenchimentoDeTeste.RegraDaSemente(TipoRegra.RegraOcupacaoVagas, 4));
    private static readonly RegraDoCatalogoCitada Quadro = RegraDoCatalogoCitada.De(RegrasDoPreenchimentoDeTeste.RegraDaSemente(TipoRegra.RegraQuadroRemanejamento, 4));

    [Fact]
    public void Causas_PlanejamentoCoerente_NaoRetornaCausas()
    {
        PreenchimentoDeclarado declarado = ApoioDoPreenchimentoDasVagas.DeclaradoAcEPcd();
        Result<PreenchimentoDasVagas> planejado = RegrasDoPreenchimentoDasVagas.Planejar([Oferta()], declarado);
        planejado.IsSuccess.Should().BeTrue();
        Causas(declarado, [Oferta()]).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Causas_SemRegraDoMomento_ApresentaPendenciaAntesDasIncoerencias(bool ordemIncoerente)
    {
        PreenchimentoDeclarado declarado = Declarado(ordemIncoerente ? ["AC"] : ["AC", "PCD"],
            [new("AC", null), new("PCD", ["AC"])]) with
        { Momento = null };
        IReadOnlyList<FieldError> erros = Causas(declarado, [Oferta()]);
        (string Code, string? Field)[] esperados = ordemIncoerente
            ? new (string, string?)[] { (PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria, Prefixo + "regraDoMomentoDoRemanejamento"),
                (PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemPosicao, Prefixo + "ordemDeOcupacao") }
            : new (string, string?)[] { (PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria, Prefixo + "regraDoMomentoDoRemanejamento") };
        erros.Select(erro => (erro.Error.Code, erro.Field)).Should().Equal(esperados);
    }

    [Fact(DisplayName = "A ordem de alocação que não combina com o momento é recusada junto das incoerências do preenchimento")]
    public void Causas_AlocacaoNaoCombinaComOMomento_RecusaNoMomento()
    {
        PreenchimentoDeclarado declarado = Declarado(["AC"], [new("AC", null), new("PCD", ["AC"])]);

        Causas(declarado, [Oferta()], alocacao: "v2").Select(static erro => (erro.Error.Code, erro.Field)).Should().Equal(
            (PreenchimentoDasVagasErrorCodes.AlocacaoNaoCombinaComOMomento, Prefixo + "regraDoMomentoDoRemanejamento"),
            (PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemPosicao, Prefixo + "ordemDeOcupacao"));
    }

    [Fact(DisplayName = "A ordem de alocação fora do catálogo não é julgada pela combinação")]
    public void Causas_AlocacaoForaDoCatalogo_NaoRecusaACombinacao() =>
        Causas(ApoioDoPreenchimentoDasVagas.DeclaradoAcEPcd(), [Oferta()], alocacao: "v2", alocacaoNoCatalogo: false).Should().BeEmpty();

    [Theory(DisplayName = "O bloco que a leitura recusou deixa a regra anterior no processo, e a combinação com ela não é julgada")]
    [InlineData("classificacao")]
    [InlineData("preenchimentoDasVagas")]
    public void Causas_BlocoRecusadoNaLeitura_NaoRecusaACombinacao(string bloco) =>
        Causas(ApoioDoPreenchimentoDasVagas.DeclaradoAcEPcd(), [Oferta()], alocacao: "v2", blocoRecusado: bloco).Should().BeEmpty();

    [Fact(DisplayName = "Sem a regra do momento, só a falta dela é recusada, e não a combinação")]
    public void Causas_SemMomentoComOutraAlocacao_RecusaSoAFalta()
    {
        PreenchimentoDeclarado declarado = ApoioDoPreenchimentoDasVagas.DeclaradoAcEPcd() with { Momento = null };

        Causas(declarado, [Oferta()], alocacao: "v2").Select(static erro => erro.Error.Code).Should().Equal(PreenchimentoDasVagasErrorCodes.RegraDoMomentoObrigatoria);
    }

    [Theory]
    [InlineData(0, "uniplus.selecao.preenchimento_das_vagas.modalidade_ofertada_sem_posicao", "ordemDeOcupacao")]
    [InlineData(1, "uniplus.selecao.preenchimento_das_vagas.modalidade_ofertada_sem_linha", "quadroDeRemanejamento")]
    [InlineData(2, "uniplus.selecao.preenchimento_das_vagas.modalidade_nao_ofertada", "ordemDeOcupacao[2]")]
    [InlineData(3, "uniplus.selecao.preenchimento_das_vagas.destino_fora_do_conjunto", "quadroDeRemanejamento[1].destinos[0]")]
    [InlineData(4, "uniplus.selecao.preenchimento_das_vagas.linha_diverge_do_cadastro_da_modalidade", "quadroDeRemanejamento[1].destinos")]
    [InlineData(5, "ProcessoSeletivo.CascataForaDoRegimeFederal", "quadroDeRemanejamento")]
    public void Causas_IncoerenciaEspecifica_PreservaCodigoECampo(int caso, string codigo, string campo)
    {
        (PreenchimentoDeclarado declarado, ConfiguracaoDistribuicaoVagas oferta) = Cenario(caso);
        IReadOnlyList<FieldError> erros = Causas(declarado, [oferta]);
        erros.Select(erro => (erro.Error.Code, erro.Field)).Should().Equal((codigo, Prefixo + campo));
    }

    [Fact]
    public void Causas_SemOfertaAberta_RetornaAmbasAsRegras()
    {
        PreenchimentoDeclarado declarado = Declarado([], []);
        Causas(declarado, []).Select(erro => (erro.Error.Code, erro.Field)).Should().Equal(
            ("uniplus.selecao.preenchimento_das_vagas.regra_de_conjunto_aberto_sem_oferta_aberta", Prefixo + "regraDeOcupacao"),
            ("uniplus.selecao.preenchimento_das_vagas.regra_de_conjunto_aberto_sem_oferta_aberta", Prefixo + "regraDoQuadroDeRemanejamento"));
    }

    [Theory]
    [InlineData(0, "regraDeOcupacao")]
    [InlineData(1, "regraDoQuadroDeRemanejamento")]
    public void Causas_HashDivergente_IgnoraSomenteRegraDivergente(int indice, string campo)
    {
        PreenchimentoDeclarado declarado = Declarado([], []);
        IReadOnlyList<FieldError> erros = Causas(declarado, [], indice);
        erros.Should().ContainSingle().Which.Field.Should().NotBe(Prefixo + campo);
        erros[0].Error.Code.Should().Be("uniplus.selecao.preenchimento_das_vagas.regra_de_conjunto_aberto_sem_oferta_aberta");
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Causas_HashDivergente_MantemOfertasERegimeECondicionaCadastro(int indice, bool cadastro)
    {
        PreenchimentoDeclarado declarado = Declarado(["AC", "PCD", "COTA", "OUTRA"], [new("AC", ["PCD"]), new("PCD", ["AC"]), new("COTA", null), new("OUTRA", null)]);
        IReadOnlyList<FieldError> erros = Causas(declarado, [OfertaComCotaEPcd()], indice);
        erros.Should().Contain(erro => erro.Error.Code == "uniplus.selecao.preenchimento_das_vagas.modalidade_nao_ofertada" && erro.Field == Prefixo + "ordemDeOcupacao[3]");
        erros.Should().Contain(erro => erro.Error.Code == "ProcessoSeletivo.CascataForaDoRegimeFederal" && erro.Field == Prefixo + "quadroDeRemanejamento");
        erros.Any(erro => erro.Error.Code == "uniplus.selecao.preenchimento_das_vagas.linha_diverge_do_cadastro_da_modalidade" && erro.Field == Prefixo + "quadroDeRemanejamento[0].destinos").Should().Be(cadastro);
    }

    [Fact]
    public void Causas_MultiplasIncoerencias_PreservaOrdemDoPlanejamento()
    {
        PreenchimentoDeclarado declarado = Declarado(["AC", "COTA", "OUTRA"], [new("AC", ["COTA"]), new("COTA", ["OUTRA"]), new("OUTRA", null)]);
        ConfiguracaoDistribuicaoVagas oferta = OfertaComCota();
        Result<PreenchimentoDasVagas> planejado = RegrasDoPreenchimentoDasVagas.Planejar([oferta], declarado);
        IReadOnlyList<FieldError> erros = Causas(declarado, [oferta]);
        erros.Should().Equal(planejado.Errors.Select(erro => erro with { Field = Prefixo + erro.Field }));
        erros.Select(erro => erro.Error.Code).Should().Equal("uniplus.selecao.preenchimento_das_vagas.modalidade_nao_ofertada", "uniplus.selecao.preenchimento_das_vagas.destino_fora_do_conjunto", "uniplus.selecao.preenchimento_das_vagas.modalidade_nao_ofertada", "uniplus.selecao.preenchimento_das_vagas.linha_diverge_do_cadastro_da_modalidade", "ProcessoSeletivo.CascataForaDoRegimeFederal");
    }

    private static (PreenchimentoDeclarado, ConfiguracaoDistribuicaoVagas) Cenario(int caso)
    {
        string?[] ordem = caso switch { 0 => ["AC"], 2 => ["AC", "PCD", "OUTRA"], 5 => ["AC", "COTA"], _ => ["AC", "PCD"] };
        LinhaDeclarada[] linhas = caso switch
        {
            1 => [new("AC", null)],
            3 => [new("AC", null), new("PCD", ["OUTRA"])],
            4 => [new("AC", null), new("PCD", null)],
            5 => [new("AC", null), new("COTA", null)],
            _ => ApoioDoPreenchimentoDasVagas.DeclaradoAcEPcd().Linhas!.Select(linha => linha!).ToArray(),
        };
        return (Declarado(ordem, linhas), caso == 5 ? OfertaComCota() : Oferta());
    }

    private static ConfiguracaoDistribuicaoVagas OfertaComCotaEPcd() => ApoioDasModalidadesOfertadas.Oferta(
        [ApoioDasModalidadesOfertadas.Ampla(), ApoioDasModalidadesOfertadas.AcaoAfirmativa("PCD", PredicadoDnf.SemClausula), ApoioDasModalidadesOfertadas.CotaDaLei("COTA", PredicadoDnf.SemClausula)], OfertaCursoDeTeste.Medicina);

    private static ConfiguracaoDistribuicaoVagas OfertaComCota() => ApoioDasModalidadesOfertadas.Oferta(
        [ApoioDasModalidadesOfertadas.Ampla(), ApoioDasModalidadesOfertadas.CotaDaLei("COTA", PredicadoDnf.SemClausula)], OfertaCursoDeTeste.Medicina);

    private static PreenchimentoDeclarado Declarado(string?[] ordem, LinhaDeclarada[] linhas) =>
        RegrasDoPreenchimentoDeTeste.DaSemente(4, ordem, linhas);

    private static IReadOnlyList<FieldError> Causas(PreenchimentoDeclarado declarado, ConfiguracaoDistribuicaoVagas[] ofertas, int divergente = -1, string alocacao = "v1", bool alocacaoNoCatalogo = true, string? blocoRecusado = null)
    {
        PreenchimentoDasVagas preenchimento = PreenchimentoDasVagas.Criar(Ocupacao.Referencia, Quadro.Referencia, declarado.Momento?.Encontrada?.Referencia, PreenchimentoDasVagas.ConferirForma(declarado).Itens);
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        VagasDeclaradas vagas = new(ofertas, new(null, false), null, null, null, null, preenchimento);
        ConfiguracaoDeclarada configuracao = new(original.Identidade, original.Cronograma, ComAlocacao(original.Avaliacao, alocacao), vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);
        CadastrosDaConfiguracao baseCadastro = CadastrosDeTeste.Padrao;
        Dictionary<(string, string), RegraDoCatalogoCitada> regras = Regras(baseCadastro, divergente);
        if (alocacaoNoCatalogo) Acrescentar(regras, TipoRegra.RegraOrdemAlocacao, configuracao.Avaliacao.Classificacao!.RegraOrdemAlocacao);
        if (preenchimento.RegraDoMomento is { } momento) Acrescentar(regras, TipoRegra.RegraMomentoRemanejamento, momento);
        CadastrosDaConfiguracao cadastros = new(baseCadastro.ContagemDePrazos, baseCadastro.DadosDeModalidade, baseCadastro.TiposDeAtoUnicos, baseCadastro.Corretores, baseCadastro.Protecao, baseCadastro.MotivosEscolhidos) { Regras = regras, Precedencias = baseCadastro.Precedencias, MunicipiosDoGeo = baseCadastro.MunicipiosDoGeo, CatalogoDosDados = baseCadastro.CatalogoDosDados };
        return CausasDoPreenchimentoDasVagas.Causas(blocoRecusado is null ? configuracao : configuracao.ComOrigemDoDocumento(OrigemNoDocumento.SoComPartesRecusadas(
            [ParteRecusada.DoBloco(blocoRecusado, new FieldError(blocoRecusado, new DomainError("Teste.Recusa", "Recusa de teste.")))])), cadastros);
    }

    private static void Acrescentar(Dictionary<(string, string), RegraDoCatalogoCitada> regras, TipoRegra tipo, ReferenciaRegra referencia) =>
        regras[(referencia.Codigo, referencia.Versao)] = new(tipo, referencia, Ocupacao.DeclaracaoDaRegra);

    private static AvaliacaoDeclarada ComAlocacao(AvaliacaoDeclarada avaliacao, string versao) => new(avaliacao.Etapas, avaliacao.CriteriosDesempate,
        ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = avaliacao.Classificacao!.RegraCalculo,
            RegraOrdemAlocacao = ReferenciaRegra.De("ALOCACAO_PRIMEIRA_OPCAO_PRIORITARIA", versao, new string('c', 64)),
        }).Value!, avaliacao.ConferenciasDasBancas);

    private static Dictionary<(string, string), RegraDoCatalogoCitada> Regras(CadastrosDaConfiguracao baseCadastro, int divergente)
    {
        Dictionary<(string, string), RegraDoCatalogoCitada> regras = new(baseCadastro.Regras);
        RegraDoCatalogoCitada[] citadas = [Ocupacao, Quadro];
        for (int indice = 0; indice < citadas.Length; indice++)
        {
            RegraDoCatalogoCitada regra = citadas[indice];
            ReferenciaRegra referencia = regra.Referencia;
            regras[(referencia.Codigo, referencia.Versao)] = indice == divergente ? new(regra.Tipo, ReferenciaRegra.De(referencia.Codigo, referencia.Versao, new string('b', 64)), regra.DeclaracaoDaRegra) : regra;
        }
        return regras;
    }
}
