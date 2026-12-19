namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ConferenciaDaConfiguracao;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ReferenciasDoPreenchimentoTests
{
    private const string Prefixo = "preenchimentoDasVagas.";
    private static readonly string[] Campos = [Prefixo + "regraDeOcupacao", Prefixo + "regraDoQuadroDeRemanejamento", Prefixo + "regraDoMomentoDoRemanejamento"];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void De_PreenchimentoDeclarado_PreservaOrdemEReferencias(bool comMomento)
    {
        PreenchimentoDasVagas preenchimento = Preenchimento(comMomento);
        (string Campo, ReferenciaRegra Regra)[] referencias = Referencias(Configuracao(preenchimento));
        referencias.Select(static item => item.Campo).Should().Equal(Campos.Take(comMomento ? 3 : 2));
        referencias.Select(static item => item.Regra).Should().Equal(comMomento
            ? [preenchimento.RegraDeOcupacao, preenchimento.RegraDoQuadro, preenchimento.RegraDoMomento!]
            : [preenchimento.RegraDeOcupacao, preenchimento.RegraDoQuadro]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Converter_CampoDoPreenchimento_ApontaBlocoEDimensao(int indice)
    {
        string ponteiro = PonteiroNoDocumento.Converter(Campos[indice], OrigemNoDocumento.Identidade)!;
        ponteiro.Should().Be("/" + Campos[indice].Replace('.', '/'));
        DimensaoConformidade.DoBlocoDoDocumento(ponteiro).Should().Be(DimensaoConformidade.PreenchimentoDasVagas);
        DimensaoConformidade.BlocoDoDocumento(DimensaoConformidade.PreenchimentoDasVagas).Should().Be("preenchimentoDasVagas");
        DimensaoConformidade.Nome(DimensaoConformidade.PreenchimentoDasVagas).Should().Be("Preenchimento das vagas");
    }

    [Fact]
    public void De_SemPreenchimento_NaoIncluiReferencias()
    {
        Referencias(Configuracao(null)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, "na ordem de ocupação das modalidades")]
    [InlineData(1, "no quadro de remanejamento")]
    [InlineData(2, "no momento do remanejamento")]
    public void Conferir_HashDivergenteOuRegraAusente_RecusaNaDimensaoCorreta(int indice, string localizacao)
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Preenchimento(true));
        (string Campo, ReferenciaRegra Regra)[] referencias = Referencias(configuracao);
        CadastrosDaConfiguracao cadastros = Cadastros(referencias, indice);
        FieldError erro = ConferenciaDasReferenciasDeRegra.Conferir(configuracao, cadastros).Single(item => item.Field == Campos[indice]);
        ItemConformidade item = ItensDasReferenciasDeRegra.Avaliar(configuracao, cadastros).Single(item => item.Codigo == $"regra_citada_{Campos[indice]}");
        erro.Error.Message.Should().Contain(localizacao);
        item.Dimensao.Should().Be(DimensaoConformidade.PreenchimentoDasVagas);
        ConferenciaDasReferenciasDeRegra.Conferir([referencias[indice]], new Dictionary<(string, string), RegraDoCatalogoCitada>()).Should().ContainSingle();
    }

    [Fact]
    public void Causas_SemPreenchimento_RetornaVazia() =>
        CausasDoPreenchimentoDasVagas.Causas(Configuracao(null), CadastrosDeTeste.Padrao).Should().BeEmpty();

    [Fact]
    public void Causas_ComOfertaESemPreenchimento_ExigeDeclaracao()
    {
        ConfiguracaoDeclarada original = Configuracao(null);
        VagasDeclaradas vagas = new([ApoioDoPreenchimentoDasVagas.Oferta()], new(null, false), null, null, null, null, null);
        ConfiguracaoDeclarada configuracao = new(original.Identidade, original.Cronograma, original.Avaliacao, vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);
        CausasDoPreenchimentoDasVagas.Causas(configuracao, CadastrosDeTeste.Padrao)
            .Select(erro => (erro.Error.Code, erro.Field)).Should().Equal((PreenchimentoDasVagasErrorCodes.PreenchimentoNaoDeclarado, "preenchimentoDasVagas"));
    }

    [Fact]
    public void Causas_SemRegrasResolvidas_PreservaCausasDasOfertasComPrefixo()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Preenchimento(false));
        IReadOnlyList<FieldError> esperado = RegrasDoPreenchimentoDasVagas.ConferirCoerencia(
            configuracao.Vagas.Preenchimento!.ItensAceitos(), configuracao.Vagas.DistribuicaoVagas, null, null);
        CausasDoPreenchimentoDasVagas.Causas(configuracao, CadastrosDeTeste.Padrao)
            .Should().Equal(esperado.Select(erro => erro with { Field = Prefixo + erro.Field }));
    }

    [Fact]
    public void Causas_OfertaSemItens_IdentificaAusenciasComPrefixo()
    {
        ConfiguracaoDeclarada original = Configuracao(Preenchimento(false));
        VagasDeclaradas vagas = new([ApoioDoPreenchimentoDasVagas.Oferta()], new(null, false), null, null, null, null, original.Vagas.Preenchimento);
        ConfiguracaoDeclarada configuracao = new(original.Identidade, original.Cronograma, original.Avaliacao, vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);
        IReadOnlyList<FieldError> erros = CausasDoPreenchimentoDasVagas.Causas(configuracao, CadastrosDeTeste.Padrao);
        erros.Select(erro => (erro.Error.Code, erro.Field)).Should().Equal(
            (PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemPosicao, Prefixo + "ordemDeOcupacao"),
            (PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemLinha, Prefixo + "quadroDeRemanejamento"),
            (PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemPosicao, Prefixo + "ordemDeOcupacao"),
            (PreenchimentoDasVagasErrorCodes.ModalidadeOfertadaSemLinha, Prefixo + "quadroDeRemanejamento"));
    }

    [Fact]
    public void Causas_HashDivergente_IgnoraDeclaracaoDaRegra()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Preenchimento(false));
        (string Campo, ReferenciaRegra Regra)[] referencias = Referencias(configuracao);
        IReadOnlyList<FieldError> resolvida = CausasDoPreenchimentoDasVagas.Causas(configuracao, Cadastros(referencias, -1));
        IReadOnlyList<FieldError> divergente = CausasDoPreenchimentoDasVagas.Causas(configuracao, Cadastros(referencias, 0));
        resolvida.Should().Contain(erro => erro.Error.Code == PreenchimentoDasVagasErrorCodes.RegraDeConjuntoAbertoSemOfertaAberta);
        divergente.Should().NotContain(erro => erro.Error.Code == PreenchimentoDasVagasErrorCodes.RegraDeConjuntoAbertoSemOfertaAberta);
    }

    private static CadastrosDaConfiguracao Cadastros((string Campo, ReferenciaRegra Regra)[] referencias, int divergente)
    {
        CadastrosDaConfiguracao original = CadastrosDeTeste.Padrao;
        Dictionary<(string, string), RegraDoCatalogoCitada> regras = new(original.Regras);
        for (int indice = 0; indice < referencias.Length; indice++)
        {
            ReferenciaRegra regra = referencias[indice].Regra;
            ReferenciaRegra catalogo = indice == divergente ? ReferenciaRegra.De(regra.Codigo, regra.Versao, new string('b', 64)) : regra;
            regras[(regra.Codigo, regra.Versao)] = new(TipoRegra.RegraOcupacaoVagas, catalogo, JsonSerializer.Deserialize<JsonElement>("{}"));
        }
        return new(original.ContagemDePrazos, original.DadosDeModalidade, original.TiposDeAtoUnicos, original.Corretores, original.Protecao, original.MotivosEscolhidos) { Regras = regras, Precedencias = original.Precedencias, MunicipiosDoGeo = original.MunicipiosDoGeo, CatalogoDosDados = original.CatalogoDosDados };
    }

    private static (string Campo, ReferenciaRegra Regra)[] Referencias(ConfiguracaoDeclarada configuracao) =>
        [.. ReferenciasDeRegraDaConfiguracao.De(configuracao).Where(static item => item.Campo.StartsWith(Prefixo, StringComparison.Ordinal))];

    private static PreenchimentoDasVagas Preenchimento(bool comMomento) => PreenchimentoDasVagas.Criar(
        Regra("OCUPACAO"), Regra("QUADRO"), comMomento ? Regra("MOMENTO") : null, new ItensAceitosDoPreenchimento([], true, [], true));

    private static ReferenciaRegra Regra(string codigo) => ReferenciaRegra.De(codigo, "v1", new string('a', 64));

    private static ConfiguracaoDeclarada Configuracao(PreenchimentoDasVagas? preenchimento)
    {
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        VagasDeclaradas vagas = new([], new(null, false), null, null, null, null, preenchimento);
        return new(original.Identidade, original.Cronograma, original.Avaliacao, vagas, original.Exigencias, original.Coleta, original.DivulgacaoETaxa);
    }
}
